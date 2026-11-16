using System.Collections.Generic;
using FactoryEscape.MapGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // SpiderCrab 전용 벽·천장 이동(S15P31E107-582).
    // 바닥에서는 기존대로 MonsterBrain이 NavMeshAgent로 움직인다. 벽에 오르는 순간부터 바닥에 내려올 때까지는 이 컴포넌트가
    // 루트(실제 거미 위치·회전)를 SpiderCrab 전용 표면 경로망(SpiderCrabSurfaceNav) 위로 직접 움직인다.
    // 권한 분리: 표면에서는 NavMeshAgent의 위치·회전 반영(updatePosition·updateRotation)을 끄고, MonsterBrain은 그대로 둔다
    // (상태·타이머·기억·학습 기록은 계속 돈다). 루트 기준 시야(MonsterVision)는 끄고 몸 위치에서 따로 보며, 공격은 AttackHold로 막는다.
    // 바닥 자리에 내려오면 에이전트를 그 자리로 옮기고(Warp, 몸이 이미 거기 있어 순간이동이 보이지 않는다) 권한을 돌려준다.
    // 경로는 칸 경계에서만 다시 찾아, 목표가 흔들려도 같은 자리에서 방향을 오락가락하지 않는다.
    // 서버만 판단·이동하고 위치·회전은 NetworkTransform(SpiderCrab만 전체 회전 동기화)이, 이동 상태는 NetworkVariable이 보낸다.
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(MonsterBrain), typeof(NavMeshAgent), typeof(MonsterVision))]
    public sealed class SpiderCrabSurfaceCrawl : NetworkBehaviour
    {
        public enum Mode : byte
        {
            Floor,
            Climb,
            Ceiling,
            Descend,
            Drop,
            Return,
            Wall,
        }

        private static readonly int _speedId = Animator.StringToHash("Speed");

        private const string RigName = "Monster_SpiderCrab_Rig";
        private const string MeshName = "Monster_SpiderCrab_Mesh";
        private const string BreathName = "Breath";

        // 회전을 이동 거리로 칠 때의 반지름(몸통 절반 길이 정도). 제자리에서 도는 데도 시간이 걸린다.
        private const float TurnRadius = 0.9f;

        // 목표를 바꾸는 최소 간격과, 목표 칸이 이만큼 이상 바뀌어야 경로를 다시 찾는다.
        private const float RetargetSeconds = 1f;
        private const float RetargetDistance = 1.5f;

        // 경로 끝(착지) 가까이에서 이 거리 동안 속도를 줄인다.
        private const float LandingEase = 0.8f;
        private const float EaseMinimum = 0.35f;
        private const float DropGravity = 14f;
        private const float DropTurnSeconds = 0.7f;

        // 바닥에서 벽을 오를 수 있는 자리를 찾는 반경.
        private const float ClimbSearchRadius = 1.3f;

        // 천장에서 이 수평 거리 안 아래에 노린 플레이어가 있으면 떨어져 덮친다.
        private const float AmbushRadius = 1.8f;

        // 낮은 표면(몸통 아래가 플레이어 키보다 낮음)에서 보이는 플레이어가 몸통 가운데에서 이 수평 거리 안에 오면 반응한다.
        // 몸통 절반 길이(약 1.5 m) + 플레이어가 한 걸음에 다가오는 여유.
        private const float LowSurfaceSenseRadius = 2.8f;

        // 바닥에서 통로 폭이 WideWidth보다 좁아지면 느려지기 시작해 TightWidth에서 TightSpeedScale배가 된다.
        // 다리를 다 펴면 약 3.6 m, 접으면 몸통 폭(1.63 m)에 가깝다.
        private const float WideWidth = 3f;
        private const float TightWidth = 2f;
        private const float TightSpeedScale = 0.5f;

        // 정면 벽 앞에서 몸을 뒤로 물리는 최대 거리와 속도(m/s).
        private const float MaxLean = 1.1f;

        // 바닥 이동 중 앞을 미리 보는 거리와, 장애물 옆으로 비킬 때 시험하는 간격·최대 거리.
        private const float DetourLookAhead = 3f;
        private const float DetourStep = 0.05f;
        private const float DetourMaxOffset = 1.5f;

        // 비킬 때 몸통 좌우에 먼저 두는 여유와, 같은 장애물에서 다시 막혔다고 보는 시간(우회가 끝난 뒤 초).
        private const float DetourMargin = 0.1f;
        private const float DetourRejoinSeconds = 1.5f;

        // 문틀 찾기: 주기, 경로를 살피는 간격, 폭을 재는 높이, 문틀로 볼 최대 폭·최대 두께, 두께를 재는 간격, 문틀 밖으로 볼 폭 증가.
        private const float DoorScanInterval = 0.1f;
        private const float DoorSampleStep = 0.25f;
        private const float DoorProbeHeight = 1f;
        private const float DoorMaxOpening = 2.6f;
        private const float DoorMaxDepth = 0.8f;
        private const float DoorDepthStep = 0.05f;
        private const float DoorWiden = 0.4f;

        // 통과선을 찾는 간격(옆·앞뒤), 문을 빠져나온 뒤 경로가 이 각도 안이면 바로 놓아준다.
        private const float DoorLineStep = 0.1f;
        private const float DoorStraightAngle = 35f;

        // 루트에서 몸 외곽 모서리까지 가장 먼 거리. 이만큼 문틀에서 떨어지면 어느 방향으로 돌아도 문틀 벽면에 닿지 않는다.
        private static readonly float _bodyReach = Mathf.Sqrt(
            Mathf.Max(
                SpiderCrabBody.BackZ * SpiderCrabBody.BackZ,
                SpiderCrabBody.FrontZ * SpiderCrabBody.FrontZ
            )
                + Mathf.Max(
                    SpiderCrabBody.MinX * SpiderCrabBody.MinX,
                    SpiderCrabBody.MaxX * SpiderCrabBody.MaxX
                )
        );

        // 목적지를 다시 잡을 때 살피는 간격·반경, 남은 거리가 이 안일 때만 목적지 자세를 검사한다.
        private const float BodyReplanStep = 0.25f;
        private const float BodyReplanRadius = 2.5f;
        private const float BodyReplanLookAhead = 4f;

        // 몸통이 구조물에 들어갔을 때 벽 법선 방향으로 빠지는 최대 속도(m/s).
        private const float BodyPushSpeed = 2f;

        // 바닥 몸통 보정에 쓰는 몸통 상자(가운데·뒤·위). 앞다리가 들어 있는 앞쪽 낮은 상자와 외곽선 점은 뺀다(다리 보정이 맡는다).
        private struct BodyBox
        {
            public float Back;
            public float Front;
            public float Bottom;
            public float Top;
        }

        private static readonly BodyBox[] _bodyBoxes =
        {
            new BodyBox
            {
                Back = -1.0f,
                Front = 0.6f,
                Bottom = 0.35f,
                Top = 1.6f,
            },
            new BodyBox
            {
                Back = -1.55f,
                Front = -1.0f,
                Bottom = 0.6f,
                Top = 1.1f,
            },
            new BodyBox
            {
                Back = -0.9f,
                Front = -0.1f,
                Bottom = 1.6f,
                Top = 1.95f,
            },
        };
        private const float LeanRate = 1.5f;
        private static readonly Vector3 _bodyCenter = new Vector3(0f, 1.1f, -0.16f);

        [Header("이동")]
        [SerializeField, Min(0.5f)]
        private float _climbSpeed = 2.4f;

        // 벽을 타고 내려오는 속도(m/s). 추격 속도와 비슷하게 빠르게 내려온다.
        [SerializeField, Min(0.5f)]
        private float _descendSpeed = 4.5f;

        [Header("오르기 판단")]
        [SerializeField, Range(0f, 1f)]
        private float _climbChancePerCheck = 0.35f;

        [SerializeField, Min(0.1f)]
        private float _climbCheckInterval = 0.5f;

        [SerializeField]
        private Vector2 _climbCooldown = new Vector2(8f, 20f);

        // 벽·천장에 머무는 시간. 지나면 가까운 바닥 자리로 내려온다.
        [SerializeField]
        private Vector2 _ceilingStay = new Vector2(20f, 45f);

        // 산 플레이어가 루트에서 이 거리 안에 있으면 오르지 않는다.
        [SerializeField, Min(0f)]
        private float _noClimbPlayerDistance = 6f;

        // 이 속도보다 빨리 걷는 중(달려서 순찰·추격)이면 오르지 않는다. 조사 걸음(3 m/s)에서는 오를 수 있어야 한다.
        [SerializeField, Min(0.5f)]
        private float _maxClimbRootSpeed = 3.2f;

        [Header("벽·천장 시야")]
        [SerializeField, Min(0f)]
        private float _surfaceEyeOffset = 1.1f;

        [SerializeField, Min(0f)]
        private float _surfaceEyeForward = 0.6f;

        private readonly NetworkVariable<Mode> _syncedMode = new NetworkVariable<Mode>();

        private readonly List<SpiderCrabSurfaceMotion.Key> _keys =
            new List<SpiderCrabSurfaceMotion.Key>();
        private readonly List<float> _keyDistance = new List<float>();
        private readonly List<int> _keyNode = new List<int>();
        private readonly List<int> _nodePath = new List<int>();
        private readonly Plane[] _planeBuffer = new Plane[6];

        private MonsterBrain _brain;
        private NavMeshAgent _agent;
        private MonsterVision _vision;
        private Animator _animator;
        private MonsterSettings _settings;
        private SpiderCrabLegGrounding _legs;
        private SpiderCrabSurfaceNav _nav;

        private Transform _rig;
        private Transform _mesh;
        private Transform _breath;
        private Vector3 _meshBasePosition;
        private Quaternion _meshBaseRotation;
        private Vector3 _breathBasePosition;
        private Quaternion _breathBaseRotation;
        private Vector3 _rigWrittenPosition;
        private Quaternion _rigWrittenRotation;
        private Vector3 _rigAnimatedPosition;
        private Quaternion _rigAnimatedRotation = Quaternion.identity;

        private Mode _mode;

        // 서버 표면 이동 상태.
        private float _planPosition;
        private float _planStartedAt;
        private float _planExpectedSeconds;
        private int _currentNode = -1;
        private int _goalNode = -1;
        private int _pendingGoal = -2;
        private bool _pendingExit;

        // 바닥으로 내려가는 경로를 이미 만들었다(그 뒤로는 칸을 지나도 다시 찾지 않는다).
        private bool _exitPlanned;

        // 벽에 오르기 시작한 바닥의 층. 표면에 있는 동안 "다른 층으로 가려 하는지"를 이 층과 비교한다.
        private int _surfaceFloor;
        private bool _urgent;
        private float _lastRetargetAt;
        private int _island = -1;
        private float _nextClimbCheck;
        private float _climbAllowedAt;
        private float _leaveSurfaceAt;
        private float _surfaceSpeed;
        private Vector3 _lastPosition;

        // 좁은 곳 감속: MonsterBrain이 정한 속도, 이 컴포넌트가 마지막으로 쓴 속도, 지금 배율.
        private float _speedBase;
        private float _speedWritten = -1f;
        private float _speedScale = 1f;
        private MonsterTarget _pendingTarget;
        private MonsterTarget _stalked;
        private float _awareness;

        // 떨어지는 중.
        private float _dropVelocity;
        private float _dropElapsed;
        private float _dropFloor;
        private Quaternion _dropStartRotation;

        // 몸통 흔들림(보이는 것만, 피어마다 계산).
        private float _swayPhase;
        private float _swayWeight;

        // 정면 벽·닫힌 문 앞에서 몸을 뒤로 물린 거리(보이는 것만, 피어마다 계산).
        private float _leanBack;
        private readonly RaycastHit[] _leanHits = new RaycastHit[8];

        // 앞 장애물을 피할 때 마지막으로 고른 쪽(+1 오른쪽, -1 왼쪽, 0 없음). 좌우로 흔들리지 않게 같은 쪽을 먼저 본다.
        private float _detourSide;

        // 비켜 지나가는 중: 시작 자리, 원래 진행 방향, 옆으로 옮긴 거리(부호 포함), 그 선을 따라 갈 길이.
        private bool _detourActive;
        private Vector3 _detourAnchor;
        private Vector3 _detourAxis;
        private float _detourOffset;
        private float _detourLength;
        private float _detourEndedAt = float.NegativeInfinity;
        private Vector3 _detourLastPosition;

        // 문틀 통과: 지나는 중인지, 다음 문틀 찾기 시각, 문틀 중심·정면(지나가는 방향)·벽 방향·반두께·폭, 고른 통과선(옆 오프셋).
        private bool _doorActive;
        private float _nextDoorScan;
        private Vector3 _doorCenter;
        private Vector3 _doorNormal;
        private Vector3 _doorAxis;
        private float _doorHalfDepth;
        private float _doorWidth;
        private float _doorOffset;

        // 몸 크기로 닿을 수 없는 목적지를 마지막으로 검사한 목적지.
        private Vector3 _replanChecked = Vector3.positiveInfinity;

        // 바닥 몸통 보정: 몸통이 구조물에 들어가지 않던 마지막 회전, 이어진 보정 프레임 수, 가장 깊이 들어간 충돌체 이름.
        private Quaternion _bodyClearRotation = Quaternion.identity;
        private int _bodyGuardStreak;
        private string _bodyGuardCollider = string.Empty;
        private readonly Collider[] _bodyOverlaps = new Collider[8];

        public Mode CurrentMode => _mode;

        // 몸이 바닥(MonsterBrain 이동)에 있지 않으면 true. 공격·루트 시야를 막는 기준이다.
        public bool IsOffFloor => _mode != Mode.Floor;

        public Vector3 BodyOrigin => transform.position;
        public Vector3 BodyUp => transform.up;
        public Quaternion BodyRotation => transform.rotation;

        // 표면에 붙어 있는 정도(0 바닥, 1 벽·천장·떨어지는 중). 다리 보정 가중치로 쓴다.
        public float SurfaceWeight => _mode is Mode.Floor or Mode.Return ? 0f : 1f;

        public float SurfaceSpeed => _surfaceSpeed;

        public SpiderCrabSurfaceNav Nav => _nav;

        // 확인용(서버): 벽 레인·천장에서 실제로 이동한 거리 누계와 지금 노리는 칸.
        public float WallTravel { get; private set; }
        public float CeilingTravel { get; private set; }
        public int GoalNode => _goalNode;
        public int CurrentNode => _currentNode;
        public int ReplanCount { get; private set; }

        // 확인용(서버): 바닥에서 앞 장애물을 피해 방향을 튼 프레임 수와, 막혔는데 피할 방향이 없던 프레임 수.
        public int DetourFrames { get; private set; }
        public int DetourBlockedFrames { get; private set; }
        public Vector3 LastDetourBlockedAt { get; private set; }

        // 확인용(서버): 문틀 정렬 통과 시작 횟수·안내한 프레임, 몸 크기로 못 지나간다고 본 문틀 수와 마지막 위치,
        // 몸 크기로 닿을 수 없는 목적지를 설 수 있는 자리로 바꾼 횟수와 마지막 내용.
        public int DoorPassages { get; private set; }
        public int DoorFrames { get; private set; }
        public int DoorImpassable { get; private set; }
        public string LastDoor { get; private set; } = string.Empty;
        public string LastDoorImpassable { get; private set; } = string.Empty;
        public int DestinationReplans { get; private set; }
        public string LastDestinationReplan { get; private set; } = string.Empty;

        // 확인용(서버): 바닥에서 몸통이 구조물에 들어가려 해 회전을 늦춘 프레임, 벽 법선으로 옮긴 프레임, 옮기지 못한 프레임,
        // 가장 길게 이어진 보정 프레임 수와 마지막 원인.
        public int BodyGuardTurnFrames { get; private set; }
        public int BodyGuardPushFrames { get; private set; }
        public int BodyGuardStuckFrames { get; private set; }
        public int MaxBodyGuardStreak { get; private set; }
        public string LastBodyGuardCause { get; private set; } = string.Empty;

        // 확인용: 마지막으로 표면을 떠나기로 한 이유.
        public string LastExitReason { get; private set; } = string.Empty;

        // 끄면 경로 끝에서 다음 목표를 스스로 고르지 않고 그 자리에서 기다린다(확인용 시나리오에서 목표를 하나씩 줄 때).
        public bool AutoWander { get; set; } = true;

        private bool IsAuthority
        {
            get
            {
                if (IsSpawned)
                {
                    return IsServer;
                }

                NetworkManager network = NetworkManager.Singleton;
                return network == null || !network.IsListening || network.IsServer;
            }
        }

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _agent = GetComponent<NavMeshAgent>();
            _vision = GetComponent<MonsterVision>();
            _animator = GetComponent<Animator>();
            _legs = GetComponent<SpiderCrabLegGrounding>();
            _settings = _brain.Settings;
            _rig = transform.Find(RigName);
            _mesh = transform.Find(MeshName);
            _breath = transform.Find(BreathName);
            if (_mesh != null)
            {
                _meshBasePosition = _mesh.localPosition;
                _meshBaseRotation = _mesh.localRotation;
            }

            if (_breath != null)
            {
                _breathBasePosition = _breath.localPosition;
                _breathBaseRotation = _breath.localRotation;
            }

            if (_rig != null)
            {
                _rigAnimatedPosition = _rig.localPosition;
                _rigAnimatedRotation = _rig.localRotation;
            }

            _climbAllowedAt = Time.time + 5f;
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            _brain.AttackHold = IsAttackHeld;
            _brain.ChaseStarted += OnChaseStarted;
        }

        private void OnDisable()
        {
            if (_brain.AttackHold == IsAttackHeld)
            {
                _brain.AttackHold = null;
            }

            _brain.ChaseStarted -= OnChaseStarted;
        }

        // 서버에서 표면 경로망을 만든다. 맵이 다 만들어진 뒤 괴물이 스폰되므로 그때 시작한다.
        private void Start()
        {
            if (IsAuthority && _brain.enabled && BackroomsMap.Current == null)
            {
                _nav = new SpiderCrabSurfaceNav();
                StartCoroutine(_nav.Build());
            }
        }

        private bool IsAttackHeld()
        {
            return _mode != Mode.Floor;
        }

        private void OnChaseStarted()
        {
            if (_mode != Mode.Floor)
            {
                LeaveSurface(true, "chase started");
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (!IsAuthority)
            {
                _mode = _syncedMode.Value;
                MeasureSpeed(dt);
                return;
            }

            if (_mode == Mode.Floor)
            {
                TryStartClimb();
                SteerAroundObstacles();
                GuideThroughDoor();
                if (!_doorActive)
                {
                    KeepBodyOffWalls(dt);
                }

                ReplanReachableDestination();
                KeepBodyOutOfWalls(dt);
            }
            else
            {
                UpdateSurface(dt);
            }

            SlowInTightSpace(dt);
            MeasureSpeed(dt);
            bool rootVision = _mode == Mode.Floor;
            if (_vision.enabled != rootVision && _brain.enabled)
            {
                _vision.enabled = rootVision;
            }

            if (_mode != Mode.Floor)
            {
                // 표면을 따라 움직인 만큼 걷기·달리기 동작을 재생한다(MonsterAnimator가 이번 프레임에 쓴 값 위에 덮는다).
                float speed = Mathf.Max(_animator.GetFloat(_speedId), Mathf.Min(_surfaceSpeed, 5f));
                _animator.SetFloat(_speedId, speed);
            }

            if (IsSpawned && _syncedMode.Value != _mode)
            {
                _syncedMode.Value = _mode;
            }
        }

        private void MeasureSpeed(float dt)
        {
            Vector3 position = transform.position;
            float step = Vector3.Distance(position, _lastPosition);
            _surfaceSpeed = step < 2f ? step / dt : 0f;
            _lastPosition = position;
        }

        // 바닥을 걷는 동안 몸통이 벽·장애물에 파묻히지 않게 에이전트를 조금씩 밀어낸다(서버).
        // 공용 NavMesh는 사람 크기(벽에서 0.5 m)로 구워져 있어 SpiderCrab 몸통(좌우 0.83 m, 앞뒤 1.3~1.6 m)이 벽에 들어간다.
        // 몸통 둘레 8방향·두 높이로 실제 충돌체까지 거리를 재고, 몸통 외곽선 + 간격보다 가까운 만큼 반대로 민다.
        // Move는 NavMesh 밖으로 나가지 않으므로 좁은 문틀에서는 양쪽 힘이 상쇄된다. 다리는 SpiderCrabLegGrounding이 맞춘다.
        private void KeepBodyOffWalls(float dt)
        {
            if (!_agent.enabled || !_agent.isOnNavMesh || _brain.IsInVent || !_brain.IsVisible)
            {
                return;
            }

            // 멈춰 있거나(공격·노려보기) 목적지 2 m 안이면 옆으로만 민다. 캐비닛·숨는 곳처럼 벽 바로 앞의 목적지에 닿아야 하는
            // MonsterBrain 동작(도착 판정·문 열기)은 앞뒤 거리에 달려 있어 그대로 둔다.
            bool arriving = _agent.isStopped || _agent.pathPending || _agent.remainingDistance < 2f;

            const float HalfWidth = (SpiderCrabBody.MaxX - SpiderCrabBody.MinX) * 0.5f;
            const float HalfLength = (SpiderCrabBody.FrontZ - SpiderCrabBody.BackZ) * 0.5f;
            // 걷는 속도(3 m/s)보다 한참 느리게 비킨다.
            const float PushSpeed = 1f;
            Vector3 centerLocal = new Vector3(
                (SpiderCrabBody.MinX + SpiderCrabBody.MaxX) * 0.5f,
                0f,
                (SpiderCrabBody.BackZ + SpiderCrabBody.FrontZ) * 0.5f
            );
            Vector3 push = Vector3.zero;
            for (int level = 0; level < 2; level++)
            {
                Vector3 center =
                    transform.position
                    + transform.rotation * (centerLocal + Vector3.up * (level == 0 ? 0.6f : 1.5f));
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f * Mathf.Deg2Rad;
                    float x = Mathf.Sin(angle);
                    float z = Mathf.Cos(angle);
                    float reach =
                        Mathf.Min(
                            Mathf.Abs(x) > 1e-3f ? HalfWidth / Mathf.Abs(x) : float.MaxValue,
                            Mathf.Abs(z) > 1e-3f ? HalfLength / Mathf.Abs(z) : float.MaxValue
                        ) + SpiderCrabBody.Clearance;
                    Vector3 direction = transform.rotation * new Vector3(x, 0f, z);
                    if (!Cast(center, direction, reach, out RaycastHit hit))
                    {
                        continue;
                    }

                    Vector3 away = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
                    if (away.sqrMagnitude < 0.01f)
                    {
                        continue;
                    }

                    push += away.normalized * (reach - hit.distance);
                }
            }

            push.y = 0f;

            // 가려는 방향을 거스르는 성분은 뺀다. 문 앞에서 몸통 앞이 문틀에 닿을 때 걷는 만큼 되밀어 멈춰 서던 것을 막는다.
            // 옆으로 비켜 벽에서 떨어지는 보정만 남는다.
            Vector3 travel = _agent.desiredVelocity;
            travel.y = 0f;
            if (travel.sqrMagnitude > 0.01f)
            {
                travel.Normalize();
                float against = Vector3.Dot(push, travel);
                if (against < 0f)
                {
                    push -= travel * against;
                }
            }

            if (arriving)
            {
                Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                push -= ahead * Vector3.Dot(push, ahead);
            }

            if (push.sqrMagnitude > 1e-6f)
            {
                _agent.Move(Vector3.ClampMagnitude(push, PushSpeed * dt));
            }
        }

        // 바닥을 걷는 동안 좁은 곳(문틀·좁은 복도)에서는 다리를 접고 천천히 비집고 지나간다(서버). 다리 접기는 SpiderCrabLegGrounding이 한다.
        // MonsterBrain이 상태마다 정한 속도에 배율만 곱한다. MonsterBrain이 속도를 새로 정하면 그 값을 기준으로 삼는다.
        private void SlowInTightSpace(float dt)
        {
            float wanted = 1f;
            if (_mode == Mode.Floor && _agent.enabled && _brain.IsVisible)
            {
                float width = PassageWidth();
                float tight = Mathf.Clamp01((WideWidth - width) / (WideWidth - TightWidth));
                wanted = Mathf.Lerp(1f, TightSpeedScale, tight);
            }

            if (!Mathf.Approximately(_agent.speed, _speedWritten))
            {
                _speedBase = _agent.speed;
            }

            _speedScale = Mathf.MoveTowards(_speedScale, wanted, dt * 1.5f);
            if (_speedBase > 0f)
            {
                _agent.speed = _speedBase * _speedScale;
                _speedWritten = _agent.speed;
            }
        }

        // 몸통 가운데에서 좌우·대각선 두 쌍으로 잰 가장 좁은 통로 폭(두 높이).
        private float PassageWidth()
        {
            float width = WideWidth;
            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            for (int level = 0; level < 2; level++)
            {
                Vector3 center =
                    transform.position
                    + transform.rotation * new Vector3(0f, level == 0 ? 0.6f : 1.2f, -0.16f);
                for (int pair = 0; pair < 3; pair++)
                {
                    Vector3 side = pair switch
                    {
                        0 => right,
                        1 => (right + forward).normalized,
                        _ => (right - forward).normalized,
                    };
                    float a = Cast(center, side, WideWidth, out RaycastHit hitA)
                        ? hitA.distance
                        : WideWidth;
                    float b = Cast(center, -side, WideWidth, out RaycastHit hitB)
                        ? hitB.distance
                        : WideWidth;
                    width = Mathf.Min(width, a + b);
                }
            }

            return width;
        }

        // 바닥을 걷는 동안(서버) 몸통(가운데·뒤·위 상자 3개, 앞다리 제외)이 벽·문틀·닫힌 문 같은 구조물에 들어가지 않게 한다.
        // 문틀을 꺾어 지나갈 때 몸통 뒤·옆이 휘어 들어가는 것을 막는다. 앞다리는 SpiderCrabLegGrounding, 가구는 SteerAroundObstacles가 맡는다.
        // 1) 이번 프레임 회전이 몸통을 넣으면 직전(안 겹치던) 회전과의 사이에서 겹치지 않는 가장 큰 회전만 쓴다(필요한 만큼만 늦춤).
        // 2) 그래도(또는 직진 중) 들어가 있으면 벽 법선 방향으로 들어간 깊이만큼만 옮긴다. 옮기는 길이 NavMesh 안이고 옮긴 자리에서
        //    다른 구조물에 새로 들어가지 않을 때만. 못 옮기면 그대로 두고 기록한다(보정을 끄고 밀어붙이지 않는다).
        // 옮긴 쪽은 다음 장애물 우회가 먼저 보는 쪽으로 넘긴다. 멈춰 있을 때(공격·노려보기·도착)와 플레이어는 건드리지 않는다.
        private void KeepBodyOutOfWalls(float dt)
        {
            Quaternion rotation = transform.rotation;
            if (
                !_agent.enabled
                || !_agent.isOnNavMesh
                || _agent.isStopped
                || _brain.IsInVent
                || !_brain.IsVisible
                || _agent.velocity.sqrMagnitude < 0.04f
            )
            {
                _bodyClearRotation = rotation;
                _bodyGuardStreak = 0;
                return;
            }

            Vector3 position = transform.position;
            if (BodyPenetration(position, rotation, out Vector3 push) <= 0f)
            {
                _bodyClearRotation = rotation;
                _bodyGuardStreak = 0;
                return;
            }

            _bodyGuardStreak++;
            MaxBodyGuardStreak = Mathf.Max(MaxBodyGuardStreak, _bodyGuardStreak);

            // 1) 회전을 필요한 만큼만 늦춘다.
            if (
                Quaternion.Angle(_bodyClearRotation, rotation) > 0.5f
                && BodyPenetration(position, _bodyClearRotation, out _) <= 0f
            )
            {
                float low = 0f;
                float high = 1f;
                for (int i = 0; i < 6; i++)
                {
                    float middle = (low + high) * 0.5f;
                    Quaternion candidate = Quaternion.Slerp(_bodyClearRotation, rotation, middle);
                    if (BodyPenetration(position, candidate, out _) <= 0f)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                rotation = Quaternion.Slerp(_bodyClearRotation, rotation, low);
                transform.rotation = rotation;
                _bodyClearRotation = rotation;
                BodyGuardTurnFrames++;
                return;
            }

            // 2) 벽 법선 방향으로 들어간 만큼만 옮긴다.
            float depth = push.magnitude;
            Vector3 step = push / depth * Mathf.Min(depth + 0.02f, BodyPushSpeed * dt);
            Vector3 from = _agent.nextPosition;
            float after = BodyPenetration(position + step, rotation, out _);
            if (NavMesh.Raycast(from, from + step, out _, NavMesh.AllAreas) || after >= depth)
            {
                BodyGuardStuckFrames++;
                LastBodyGuardCause = _bodyGuardCollider + " at " + position.ToString("F1");
                return;
            }

            _agent.Move(step);
            BodyGuardPushFrames++;
            Vector3 travel = _agent.desiredVelocity;
            if (travel.sqrMagnitude > 0.01f)
            {
                _detourSide = Mathf.Sign(Vector3.Dot(step, Vector3.Cross(Vector3.up, travel)));
            }

            if (_bodyGuardStreak > 30)
            {
                LastBodyGuardCause = _bodyGuardCollider + " at " + position.ToString("F1");
            }
        }

        // 몸통 상자 3개(가운데·뒤·위)가 구조물(벽·문틀·문)에 들어간 가장 큰 깊이와, 빠져나올 방향·거리(수평)를 더한 값.
        private float BodyPenetration(Vector3 origin, Quaternion rotation, out Vector3 push)
        {
            push = Vector3.zero;
            float deepest = 0f;
            foreach (BodyBox box in _bodyBoxes)
            {
                Vector3 center =
                    origin
                    + rotation
                        * new Vector3(
                            (SpiderCrabBody.MinX + SpiderCrabBody.MaxX) * 0.5f,
                            (box.Bottom + box.Top) * 0.5f,
                            (box.Back + box.Front) * 0.5f
                        );
                Vector3 half =
                    new Vector3(
                        (SpiderCrabBody.MaxX - SpiderCrabBody.MinX) * 0.5f,
                        (box.Top - box.Bottom) * 0.5f,
                        (box.Front - box.Back) * 0.5f
                    )
                    - Vector3.one * SpiderCrabBody.Clearance;
                int count = Physics.OverlapBoxNonAlloc(
                    center,
                    half,
                    _bodyOverlaps,
                    rotation,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                );
                for (int i = 0; i < count; i++)
                {
                    Collider collider = _bodyOverlaps[i];
                    if (!IsStructure(collider) || collider is MeshCollider { convex: false })
                    {
                        continue;
                    }

                    Vector3 closest = collider.ClosestPoint(center);
                    Vector3 away = Vector3.ProjectOnPlane(center - closest, Vector3.up);
                    float distance = away.magnitude;
                    if (distance < 1e-4f)
                    {
                        continue;
                    }

                    away /= distance;
                    float reach =
                        Mathf.Abs(Vector3.Dot(away, rotation * Vector3.right)) * half.x
                        + Mathf.Abs(Vector3.Dot(away, rotation * Vector3.forward)) * half.z;
                    float depth = reach - distance;
                    if (depth <= 0f)
                    {
                        continue;
                    }

                    if (depth > deepest)
                    {
                        deepest = depth;
                        _bodyGuardCollider = collider.name;
                    }

                    push += away * depth;
                }
            }

            if (push.sqrMagnitude > deepest * deepest)
            {
                push = push.normalized * deepest;
            }

            return deepest;
        }

        // 방의 벽·문틀·문·엘리베이터 문(맵 구조물)인지. 미션 장치·가구·소품은 아니다.
        private static bool IsStructure(Collider collider)
        {
            for (Transform t = collider.transform; t != null; t = t.parent)
            {
                string name = t.name;
                if (
                    name.StartsWith("Props")
                    || name.StartsWith("Clutter")
                    || t.GetComponent<Missions.Mission>() != null
                )
                {
                    return false;
                }

                if (
                    name == "Structure"
                    || name.StartsWith("W_")
                    || name.StartsWith("Wall")
                    || name.StartsWith("Door")
                    || t.GetComponent<Escape.ElevatorDoor>() != null
                )
                {
                    return true;
                }
            }

            return false;
        }

        // 바닥을 걷는 동안(서버) 경로 앞의 문틀을 몸통 크기에 맞춰 지난다. 공용 NavMesh 경로는 사람 크기(반지름 0.5 m) 기준이라
        // 문 바로 앞뒤에서 꺾거나 문 안에서 되돌아 나가는 길을 주는데, 앞뒤 2.96 m인 몸통은 문 안에서 크게 돌면 뒤·옆이 문틀을 쓴다.
        // 1) 경로를 따라 앞을 살펴 양옆이 구조물(벽·문틀)로 좁아졌다가 다시 넓어지는 자리(문틀)를 찾고, 그 문틀의 중심·벽 방향·두께를 잰다.
        // 2) 문 정면 방향으로 몸통(SpiderCrabBody 상자)을 문 앞에서 문 뒤까지 쓸어 보아 들어가지 않는 통과선(옆 오프셋)을 고른다.
        //    통과선이 없으면 이 문은 몸 크기로 못 지나가므로 손대지 않는다(DoorImpassable로 센다).
        // 3) 앞부분이 문틀에 닿기 전에 통과선·문 정면 방향으로 정렬하고, 문 안에서는 정면으로만 걷는다(급회전·U턴 없음).
        // 4) 몸 뒤끝이 문틀을 지나고, 어느 방향으로 돌아도 몸 외곽(루트에서 가장 먼 모서리)이 문틀 벽면에 닿지 않을 만큼 나온 뒤 놓아준다.
        //    그 전에 앞이 막히면 뒤끝이 문틀을 지난 곳에서 놓아준다. 경로가 문 안에서 되돌아가도 먼저 끝까지 빠져나온 뒤 돈다.
        // 목적지·속도(MonsterBrain)는 바꾸지 않고 걷는 방향만 정한다. 벽·천장 이동과 환풍구 길은 건드리지 않는다.
        private void GuideThroughDoor()
        {
            if (
                !_agent.enabled
                || !_agent.isOnNavMesh
                || _agent.isStopped
                || _agent.pathPending
                || _brain.IsInVent
                || !_brain.IsVisible
                || IsHeadingToVent()
            )
            {
                _doorActive = false;
                return;
            }

            Vector3 position = transform.position;
            if (!_doorActive)
            {
                if (Time.time < _nextDoorScan)
                {
                    return;
                }

                _nextDoorScan = Time.time + DoorScanInterval;
                if (!FindDoorAhead(position) || !FindDoorLine())
                {
                    return;
                }

                _doorActive = true;
                DoorPassages++;
                LastDoor = _doorCenter.ToString("F1");
            }

            Vector3 desired = _agent.desiredVelocity;
            desired.y = 0f;
            float speed = desired.magnitude;
            float along = Vector3.Dot(position - _doorCenter, _doorNormal);
            float front = along + SpiderCrabBody.FrontZ;
            float back = along + SpiderCrabBody.BackZ;
            float inner = _doorHalfDepth + SpiderCrabBody.Clearance;

            // 아직 문에 들어서지 않았는데 경로가 이 문을 지나지 않게 바뀌면(뒤로 돌아감) 놓아준다.
            bool entered = front > -inner;
            if (!entered && (speed < 0.3f || Vector3.Dot(desired, _doorNormal) < 0f))
            {
                _doorActive = false;
                return;
            }

            if (back > inner)
            {
                bool turnSafe = along - _bodyReach > inner;
                bool straightOn =
                    speed > 0.3f && Vector3.Angle(desired, _doorNormal) < DoorStraightAngle;
                bool blocked =
                    NavMesh.Raycast(
                        position,
                        position + _doorNormal * 0.5f,
                        out _,
                        NavMesh.AllAreas
                    ) || !IsBodyPathClear(position, _doorNormal, _doorNormal, 0.5f, 0f, out _);
                if (turnSafe || straightOn || blocked)
                {
                    _doorActive = false;
                    return;
                }
            }

            if (speed < 0.3f)
            {
                speed = Mathf.Min(_agent.speed, 1f);
            }

            // 통과선으로 다가가며 문 정면을 본다. 문에 닿기 전에는 남은 거리 안에서 옆 오차를 메우고, 문 안에서는 정면을 유지한다.
            float lateral = Vector3.Dot(position - _doorCenter, _doorAxis) - _doorOffset;
            float look = entered ? 1f : Mathf.Clamp(-front - inner, 0.4f, 1.5f);
            Vector3 heading = (_doorNormal * look - _doorAxis * lateral).normalized;
            _agent.velocity = heading * speed;
            DoorFrames++;
        }

        // 경로를 따라 몸 길이 + 회전 반경까지 앞을 BodyStep 간격으로 살피며 문틀을 찾는다.
        // 문틀: 그 자리를 지나는 가장 좁은 폭이 DoorMaxOpening 이하이고 양쪽 모두 구조물이며, 문 정면 앞뒤로 조금만 가도 폭이 넓어지는 곳.
        private bool FindDoorAhead(Vector3 position)
        {
            Vector3[] corners = _agent.path.corners;
            if (corners.Length < 2)
            {
                return false;
            }

            float reach = (SpiderCrabBody.FrontZ - SpiderCrabBody.BackZ) + _bodyReach;
            float walked = 0f;
            Vector3 from = position;
            for (int i = 1; i < corners.Length && walked < reach; i++)
            {
                Vector3 segment = corners[i] - from;
                segment.y = 0f;
                float length = segment.magnitude;
                if (length < 1e-3f)
                {
                    from = corners[i];
                    continue;
                }

                for (float s = 0f; s < length && walked + s < reach; s += DoorSampleStep)
                {
                    Vector3 point = from + segment / length * s;
                    point.y = corners[i].y;
                    if (MeasureDoor(point, segment / length))
                    {
                        return true;
                    }
                }

                walked += length;
                from = corners[i];
            }

            return false;
        }

        private bool MeasureDoor(Vector3 point, Vector3 travel)
        {
            Vector3 eye = point + Vector3.up * DoorProbeHeight;
            float best = float.MaxValue;
            Vector3 bestAxis = Vector3.zero;
            RaycastHit bestA = default;
            RaycastHit bestB = default;
            for (int k = 0; k < 12; k++)
            {
                Vector3 axis = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                if (
                    !Physics.Raycast(
                        eye,
                        axis,
                        out RaycastHit a,
                        DoorMaxOpening,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                    || !Physics.Raycast(
                        eye,
                        -axis,
                        out RaycastHit b,
                        DoorMaxOpening,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    continue;
                }

                if (a.distance + b.distance < best)
                {
                    best = a.distance + b.distance;
                    bestAxis = axis;
                    bestA = a;
                    bestB = b;
                }
            }

            if (
                best > DoorMaxOpening
                || !IsStructure(bestA.collider)
                || !IsStructure(bestB.collider)
            )
            {
                return false;
            }

            Vector3 normal = Vector3.Cross(bestAxis, Vector3.up);
            if (Vector3.Dot(normal, travel) < 0f)
            {
                normal = -normal;
            }

            // 문틀 두께: 문 정면 앞뒤로 옮겨 가며 같은 폭이 유지되는 구간. 적어도 한쪽 너머에서 폭이 넓어져야 문틀이다(긴 좁은 복도는 아니다).
            // 좁은 복도로 이어지는 쪽은 DoorMaxDepth까지를 문틀로 보아 더 멀리 빠져나온 뒤 놓아준다.
            float behind = OpeningDepth(eye, bestAxis, -normal, best);
            float ahead = OpeningDepth(eye, bestAxis, normal, best);
            if (behind >= DoorMaxDepth && ahead >= DoorMaxDepth)
            {
                return false;
            }

            Vector3 middle = (bestA.point + bestB.point) * 0.5f;
            middle.y = point.y;
            _doorCenter = middle + normal * ((ahead - behind) * 0.5f);
            _doorHalfDepth = (ahead + behind) * 0.5f;
            _doorNormal = normal;
            _doorAxis = Vector3.Cross(Vector3.up, normal);
            _doorWidth = best;
            return true;
        }

        // eye에서 direction으로 DoorDepthStep씩 옮기며 axis 방향 폭이 width + 여유 안으로 유지되는 거리.
        private static float OpeningDepth(Vector3 eye, Vector3 axis, Vector3 direction, float width)
        {
            float depth = 0f;
            for (float s = DoorDepthStep; s < DoorMaxDepth; s += DoorDepthStep)
            {
                Vector3 probe = eye + direction * s;
                float a = Physics.Raycast(
                    probe,
                    axis,
                    out RaycastHit hitA,
                    DoorMaxOpening,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                    ? hitA.distance
                    : DoorMaxOpening;
                float b = Physics.Raycast(
                    probe,
                    -axis,
                    out RaycastHit hitB,
                    DoorMaxOpening,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                    ? hitB.distance
                    : DoorMaxOpening;
                if (a + b > width + DoorWiden)
                {
                    return depth;
                }

                depth = s;
            }

            return DoorMaxDepth;
        }

        // 문 정면을 본 몸통을 앞부분이 문틀 앞에 있을 때부터 뒤끝이 문틀을 지날 때까지 쓸어 구조물에 들어가지 않는 옆 오프셋을 고른다.
        // 가운데부터 DoorLineStep씩 바깥으로. 없으면 이 문은 몸 크기로 못 지나간다.
        private bool FindDoorLine()
        {
            Quaternion facing = Quaternion.LookRotation(_doorNormal, Vector3.up);
            float inner = _doorHalfDepth + SpiderCrabBody.Clearance;
            float start = -inner - SpiderCrabBody.FrontZ - DoorLineStep;
            float end = inner - SpiderCrabBody.BackZ + DoorLineStep;
            float limit = Mathf.Max(
                0f,
                _doorWidth * 0.5f - (SpiderCrabBody.MaxX - SpiderCrabBody.MinX) * 0.5f
            );
            for (float distance = 0f; distance <= limit + 0.001f; distance += DoorLineStep)
            {
                for (int side = 0; side < (distance > 0f ? 2 : 1); side++)
                {
                    float offset = side == 0 ? distance : -distance;
                    bool clear = true;
                    for (float s = start; s <= end && clear; s += DoorLineStep)
                    {
                        Vector3 root = _doorCenter + _doorNormal * s + _doorAxis * offset;
                        clear = BodyPenetration(root, facing, out _) <= 0f;
                    }

                    if (clear)
                    {
                        _doorOffset = offset;
                        return true;
                    }
                }
            }

            DoorImpassable++;
            LastDoorImpassable = _doorCenter.ToString("F1") + " width " + _doorWidth.ToString("F2");
            return false;
        }

        // 목적지에 도착한 몸통(다가가는 방향을 본 채)이 벽·문틀에 들어가면 그 목적지는 몸 크기로는 닿을 수 없다.
        // 경로를 따라 목적지에서 거꾸로, 그리고 목적지 둘레를 돌며 몸통이 들어가지 않고 길이 이어지는 가장 가까운 NavMesh 자리로 목적지를 바꾼다
        // (MonsterBrain은 에이전트 남은 거리로 도착을 본다). MonsterBrain이 같은 목적지를 다시 주면 다시 고친다.
        // 마땅한 자리가 없으면 그대로 둔다. 환풍구로 가는 목적지는 고치지 않는다.
        private void ReplanReachableDestination()
        {
            if (
                !_agent.enabled
                || !_agent.isOnNavMesh
                || !_agent.hasPath
                || _agent.pathPending
                || _agent.remainingDistance > BodyReplanLookAhead
                || _agent.pathStatus != NavMeshPathStatus.PathComplete
                || _brain.IsInVent
                || IsHeadingToVent()
            )
            {
                return;
            }

            Vector3 destination = _agent.destination;
            if ((destination - _replanChecked).sqrMagnitude < 0.0025f)
            {
                return;
            }

            _replanChecked = destination;
            Vector3[] corners = _agent.path.corners;
            if (corners.Length < 2)
            {
                return;
            }

            Vector3 approach = corners[corners.Length - 1] - corners[corners.Length - 2];
            approach.y = 0f;
            if (approach.sqrMagnitude < 1e-4f)
            {
                return;
            }

            if (
                BodyPenetration(
                    destination,
                    Quaternion.LookRotation(approach.normalized, Vector3.up),
                    out _
                ) <= 0f
            )
            {
                return;
            }

            if (
                TryFindStand(corners, destination, out Vector3 stand)
                && _agent.SetDestination(stand)
            )
            {
                _replanChecked = stand;
                DestinationReplans++;
                LastDestinationReplan = destination.ToString("F1") + " -> " + stand.ToString("F1");
            }
        }

        private bool TryFindStand(Vector3[] corners, Vector3 destination, out Vector3 stand)
        {
            // 경로를 따라 목적지에서 거꾸로.
            float walked = 0f;
            for (int i = corners.Length - 1; i > 0 && walked <= BodyReplanRadius; i--)
            {
                Vector3 segment = corners[i - 1] - corners[i];
                segment.y = 0f;
                float length = segment.magnitude;
                if (length < 1e-4f)
                {
                    continue;
                }

                Quaternion facing = Quaternion.LookRotation(-segment / length, Vector3.up);
                for (
                    float d = BodyReplanStep;
                    d <= length && walked + d <= BodyReplanRadius;
                    d += BodyReplanStep
                )
                {
                    Vector3 point = corners[i] + segment / length * d;
                    if (IsStandable(point, facing))
                    {
                        stand = point;
                        return true;
                    }
                }

                walked += length;
            }

            // 목적지 둘레(가까운 고리부터, 목적지를 바라보는 방향).
            for (
                float radius = BodyReplanStep;
                radius <= BodyReplanRadius;
                radius += BodyReplanStep
            )
            {
                for (int k = 0; k < 12; k++)
                {
                    Vector3 offset = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * radius;
                    if (
                        !NavMesh.SamplePosition(
                            destination + offset,
                            out NavMeshHit hit,
                            0.2f,
                            NavMesh.AllAreas
                        )
                    )
                    {
                        continue;
                    }

                    Vector3 look = destination - hit.position;
                    look.y = 0f;
                    if (
                        look.sqrMagnitude < 1e-4f
                        || Mathf.Abs(hit.position.y - destination.y) > 0.5f
                    )
                    {
                        continue;
                    }

                    if (
                        IsStandable(
                            hit.position,
                            Quaternion.LookRotation(look.normalized, Vector3.up)
                        )
                    )
                    {
                        stand = hit.position;
                        return true;
                    }
                }
            }

            stand = destination;
            return false;
        }

        // 그 자리에 몸통이 구조물에 들어가지 않고 서 있을 수 있고, 지금 자리에서 NavMesh 길이 이어지는지.
        private bool IsStandable(Vector3 point, Quaternion facing)
        {
            if (BodyPenetration(point, facing, out _) > 0f)
            {
                return false;
            }

            var path = new NavMeshPath();
            return NavMesh.CalculatePath(transform.position, point, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;
        }

        private float RootSpeed()
        {
            return Mathf.Max(_agent.velocity.magnitude, _agent.speed);
        }

        // 바닥에서 벽 오르기를 시작할지 본다. 순찰·조사 중이고, 같은 층을 걷고 있고, 바로 옆에 오를 수 있는 기둥이 있을 때만.
        private void TryStartClimb()
        {
            if (Time.time < _nextClimbCheck || Time.time < _climbAllowedAt)
            {
                return;
            }

            _nextClimbCheck = Time.time + _climbCheckInterval;
            if (
                _nav == null
                || !_nav.Ready
                || !_agent.enabled
                || _agent.isStopped
                || _agent.isOnOffMeshLink
                || _brain.IsInVent
                || !_brain.IsVisible
                || !IsSurfaceState()
                || _vision.Visible != null
                || _settings.FloorOf(_agent.destination) != _brain.Floor
                || IsHeadingToVent()
                || _agent.velocity.sqrMagnitude < 0.25f
                || RootSpeed() > _maxClimbRootSpeed
                || IsPlayerNear(_noClimbPlayerDistance)
                || Random.value > _climbChancePerCheck
            )
            {
                return;
            }

            int start = _nav.FindFloorNode(transform.position, ClimbSearchRadius);
            if (start < 0 || !IsApproachClear(start))
            {
                return;
            }

            int island = _nav[start].Island;
            int goal = _nav.RandomNode(island, transform.position, 5f, 18f, 0.7f);
            if (goal < 0 || !_nav.FindPath(start, goal, _nodePath))
            {
                return;
            }

            // 이동 권한을 가져온다. MonsterBrain·에이전트는 계속 돌지만 루트 위치·회전에 쓰지 않는다.
            TakeControl();
            _island = island;
            _currentNode = start;
            _leaveSurfaceAt = Time.time + Random.Range(_ceilingStay.x, _ceilingStay.y);
            _pendingTarget = null;
            _stalked = null;
            _awareness = 0f;
            _urgent = false;
            WallTravel = 0f;
            CeilingTravel = 0f;
            BuildPlan(_nodePath, goal);
            _mode = Mode.Climb;
        }

        // 이동 권한을 가져온다. MonsterBrain·에이전트는 계속 돌지만 루트 위치·회전(위쪽 축 맞춤 포함)에 쓰지 않는다.
        private void TakeControl()
        {
            ResetDetour();
            _surfaceFloor = _settings.FloorOf(transform.position);
            _agent.updatePosition = false;
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
        }

        // 지금 자리에서 오르기 시작 자리까지 바닥을 걸어가며 벽을 향해 도는 동안 몸통이 막히지 않는지 본다(문틀 옆 등).
        private bool IsApproachClear(int floorNode)
        {
            SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(_nav[floorNode].Column);
            Vector3 from = transform.position;
            Vector3 to = _nav[floorNode].Position;
            Quaternion fromRotation = transform.rotation;
            Quaternion toRotation = Quaternion.LookRotation(-column.Normal, Vector3.up);
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.3f));
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                if (
                    SpiderCrabBody.IsBlocked(
                        Vector3.Lerp(from, to, t),
                        Quaternion.Slerp(fromRotation, toRotation, t)
                    )
                )
                {
                    return false;
                }
            }

            return true;
        }

        // MonsterBrain이 다른 층으로 가려고 환풍구 입구로 걷는 중이면(목적지가 환풍구 자리) true.
        // 표면에 있는 동안 그대로 두면 MonsterBrain이 환풍구에 들어가는 순간 모델이 천장에서 사라지므로 미리 내려온다.
        private bool IsHeadingToVent()
        {
            Vector3 destination = _agent.destination;
            foreach (MonsterVent vent in MonsterVent.Active)
            {
                Vector3 offset = vent.Position - destination;
                offset.y *= 0.5f;
                if (offset.sqrMagnitude < 1f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsSurfaceState()
        {
            return _brain.State is MonsterState.Patrol or MonsterState.Investigate;
        }

        private void UpdateSurface(float dt)
        {
            // 환풍구로 들어가 모델이 숨으면 바로 바닥(에이전트 자리)으로 돌린다. 보이지 않아 순간 이동이 드러나지 않는다.
            if (!_brain.IsVisible || _brain.IsInVent || !_agent.enabled)
            {
                ReturnControl(false);
                return;
            }

            if (_mode == Mode.Drop)
            {
                UpdateDrop(dt);
                return;
            }

            // MonsterBrain이 쫓기·수색에 들어가거나 다른 층으로 가려 하면 내려간다. 층은 오르기 시작한 바닥 층(_surfaceFloor)과 비교한다.
            // MonsterBrain.Floor는 루트 높이로 정해져, 바닥이 높은 방(바닥 y≈4.2·천장 y≈8.9)의 천장에서는 위층으로 잘못 나온다.
            if (!_pendingExit)
            {
                if (!IsSurfaceState())
                {
                    LeaveSurface(_brain.State == MonsterState.Chase, "brain state " + _brain.State);
                }
                else if (_settings.FloorOf(_agent.destination) != _surfaceFloor)
                {
                    LeaveSurface(false, "destination on another floor");
                }
                else if (IsHeadingToVent())
                {
                    LeaveSurface(false, "heading to vent");
                }
                else if (
                    _agent.hasPath
                    && !_agent.pathPending
                    && _agent.pathStatus != NavMeshPathStatus.PathComplete
                )
                {
                    // 경로가 있는데 끊긴 때만 본다. 목적지에 도착해 서 있으면(경로 없음) 내려오지 않는다.
                    // 길이 끊기면 MonsterBrain이 몇 초 뒤 "갇힘"을 확인하는데, 그 경로 계산은 루트(벽·천장 위)에서 시작해 늘 실패하므로
                    // 거미가 표면에서 환풍구로 사라진다. 그 전에 바닥으로 내려온다(천장이면 바로 떨어진다).
                    LastExitReason = "agent path incomplete";
                    if (_mode == Mode.Ceiling)
                    {
                        _pendingExit = true;
                        StartDrop();
                    }
                    else
                    {
                        LeaveSurface(true, LastExitReason);
                    }
                }
            }

            if (!_pendingExit && Time.time >= _leaveSurfaceAt)
            {
                LeaveSurface(false, "surface time over");
            }

            if (_mode is Mode.Ceiling or Mode.Wall)
            {
                ReactToPlayerBelow();
            }

            if (_mode is Mode.Ceiling or Mode.Wall)
            {
                UpdateSurfaceVision(dt);
            }

            // 방금 떨어지기로 했으면 이번 프레임은 경로를 따라가지 않는다.
            if (_mode == Mode.Drop)
            {
                return;
            }

            AdvancePlan(dt);
        }

        // 지금 경로를 따라 간다. 칸을 지날 때마다 바뀐 목표가 있으면 그 칸에서부터 다시 찾는다.
        private void AdvancePlan(float dt)
        {
            if (_keys.Count < 2)
            {
                ChooseNext();
                return;
            }

            int segment = SegmentAt(_planPosition);
            SpiderCrabSurfaceMotion.Key to = _keys[segment + 1];
            float speed = to.Down || _urgent ? _descendSpeed : _climbSpeed;
            float total = _keyDistance[_keyDistance.Count - 1];
            if (_keys[_keys.Count - 1].Surface == SpiderCrabSurfaceNav.Kind.Floor)
            {
                speed *= Mathf.Lerp(
                    EaseMinimum,
                    1f,
                    Mathf.Clamp01((total - _planPosition) / LandingEase)
                );
            }

            float previous = _planPosition;
            _planPosition = Mathf.Min(total, _planPosition + speed * dt);
            Vector3 before = transform.position;
            Evaluate(
                _planPosition,
                out Vector3 position,
                out Quaternion rotation,
                out SpiderCrabSurfaceMotion.Key current
            );
            transform.SetPositionAndRotation(position, rotation);
            _mode = ModeFor(current, _planPosition, total);

            float moved = Vector3.Distance(before, position);
            if (_mode == Mode.Ceiling)
            {
                CeilingTravel += moved;
            }
            else if (_mode == Mode.Wall)
            {
                WallTravel += moved;
            }

            // 지나간 키 중 칸에 닿은 것이 있으면 지금 칸을 바꾸고, 바꿔야 할 목표가 있으면 그 칸에서 다시 찾는다.
            for (
                int i = SegmentAt(previous) + 1;
                i <= SegmentAt(_planPosition) + 1 && i < _keys.Count;
                i++
            )
            {
                if (_keyDistance[i] > _planPosition || _keyNode[i] < 0)
                {
                    continue;
                }

                _currentNode = _keyNode[i];
                if ((_pendingExit && !_exitPlanned) || (!_exitPlanned && _pendingGoal != -2))
                {
                    Replan();
                    return;
                }
            }

            // 예상보다 한참 오래 걸리면(끼임) 가까운 바닥 자리로 내려간다.
            if (Time.time - _planStartedAt > _planExpectedSeconds * 2f + 3f && !_pendingExit)
            {
                LeaveSurface(true, "plan took too long");
            }

            if (_planPosition >= total - 0.0001f)
            {
                if (_keys[_keys.Count - 1].Surface == SpiderCrabSurfaceNav.Kind.Floor)
                {
                    ReturnControl(true);
                }
                else
                {
                    ChooseNext();
                }
            }
        }

        private Mode ModeFor(SpiderCrabSurfaceMotion.Key key, float position, float total)
        {
            switch (key.Surface)
            {
                case SpiderCrabSurfaceNav.Kind.Ceiling:
                    return Mode.Ceiling;
                case SpiderCrabSurfaceNav.Kind.Wall:
                    return key.Down ? Mode.Descend : Mode.Wall;
                default:
                    return position > total * 0.5f ? Mode.Descend : Mode.Climb;
            }
        }

        // 경로 끝에 닿았다. 플레이어를 쫓는 중이면 다가가고, 아니면 같은 섬에서 다른 곳으로 간다.
        private void ChooseNext()
        {
            if (!AutoWander && !_pendingExit && _pendingGoal == -2)
            {
                _keys.Clear();
                return;
            }

            if (_pendingExit || _pendingGoal != -2)
            {
                Replan();
                return;
            }

            int goal = -1;
            if (_stalked != null && _stalked.IsAlive)
            {
                goal = TargetNodeFor(_stalked);

                // 노리는 플레이어 머리 위에 와 있으면 그 자리에서 기다린다(바로 아래로 오면 떨어지고, 움직이면 다시 따라간다).
                if (goal == _currentNode)
                {
                    _keys.Clear();
                    return;
                }
            }

            if (goal < 0 || goal == _currentNode)
            {
                goal = _nav.RandomNode(_island, transform.position, 4f, 14f, 0.7f);
            }

            // 섬이 작아 그 거리 안에 칸이 없으면 거리와 상관없이 같은 섬의 다른 칸으로 간다.
            if (goal < 0)
            {
                goal = _nav.RandomNode(_island, transform.position, 1.5f, 1000f, 0.5f);
            }

            if (goal < 0 || !_nav.FindPath(_currentNode, goal, _nodePath))
            {
                LeaveSurface(false, "no next goal (" + goal + ")");
                Replan();
                return;
            }

            BuildPlan(_nodePath, goal);
        }

        // 바닥으로 내려가기로 한다. 칸 경계에서 가장 가까운 바닥 자리로 경로를 다시 찾는다. urgent면 빠르게 내려간다.
        private void LeaveSurface(bool urgent, string reason)
        {
            LastExitReason = reason;
            _pendingExit = true;
            _urgent |= urgent;
            if (
                urgent
                && _mode == Mode.Ceiling
                && _pendingTarget != null
                && IsAbove(_pendingTarget, AmbushRadius)
            )
            {
                StartDrop();
            }
        }

        private void Replan()
        {
            ReplanCount++;
            if (_pendingExit)
            {
                if (_nav.FindPath(_currentNode, -1, _nodePath, true))
                {
                    BuildPlan(_nodePath, _nodePath[_nodePath.Count - 1]);
                    _exitPlanned = true;
                }
                else if (_mode == Mode.Ceiling)
                {
                    StartDrop();
                }

                return;
            }

            int goal = _pendingGoal;
            _pendingGoal = -2;
            if (goal >= 0 && _nav.FindPath(_currentNode, goal, _nodePath))
            {
                BuildPlan(_nodePath, goal);
            }
        }

        // 노드 경로를 자세(키) 목록으로 바꾼다. 첫 키는 지금 자세다.
        private void BuildPlan(List<int> nodes, int goal)
        {
            _keys.Clear();
            _keyNode.Clear();
            AddKey(transform.position, transform.rotation, SurfaceOf(_mode), false, -1);
            for (int i = 1; i < nodes.Count; i++)
            {
                AppendEdge(nodes[i - 1], nodes[i], i + 1 < nodes.Count ? nodes[i + 1] : -1);
            }

            _keyDistance.Clear();
            float distance = 0f;
            for (int i = 0; i < _keys.Count; i++)
            {
                if (i > 0)
                {
                    distance +=
                        Vector3.Distance(_keys[i - 1].Position, _keys[i].Position)
                        + Quaternion.Angle(_keys[i - 1].Rotation, _keys[i].Rotation)
                            * Mathf.Deg2Rad
                            * TurnRadius;
                }

                _keyDistance.Add(distance);
            }

            _planPosition = 0f;
            _planStartedAt = Time.time;
            _planExpectedSeconds = distance / Mathf.Min(_climbSpeed, _descendSpeed);
            _goalNode = goal;
        }

        private SpiderCrabSurfaceNav.Kind SurfaceOf(Mode mode)
        {
            return mode switch
            {
                Mode.Ceiling => SpiderCrabSurfaceNav.Kind.Ceiling,
                Mode.Wall or Mode.Descend => SpiderCrabSurfaceNav.Kind.Wall,
                _ => SpiderCrabSurfaceNav.Kind.Floor,
            };
        }

        private void AppendEdge(int from, int to, int after)
        {
            SpiderCrabSurfaceNav.Node a = _nav[from];
            SpiderCrabSurfaceNav.Node b = _nav[to];
            int start = _keys.Count;
            var buffer = new List<SpiderCrabSurfaceMotion.Key>();
            if (
                a.Kind == SpiderCrabSurfaceNav.Kind.Floor
                && b.Kind == SpiderCrabSurfaceNav.Kind.Wall
            )
            {
                SpiderCrabSurfaceMotion.Climb(
                    _nav.ColumnAt(b.Column),
                    buffer,
                    LaneDirection(b, after)
                );
            }
            else if (
                a.Kind == SpiderCrabSurfaceNav.Kind.Wall
                && b.Kind == SpiderCrabSurfaceNav.Kind.Floor
            )
            {
                SpiderCrabSurfaceMotion.Descend(
                    _nav.ColumnAt(a.Column),
                    buffer,
                    CurrentLaneDirection(a)
                );
            }
            else if (
                a.Kind == SpiderCrabSurfaceNav.Kind.Wall
                && b.Kind == SpiderCrabSurfaceNav.Kind.Ceiling
            )
            {
                SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(a.Column);
                SpiderCrabSurfaceMotion.LaneToCeiling(column, buffer, CurrentLaneDirection(a));
                Quaternion away = Quaternion.LookRotation(column.Normal, Vector3.down);
                buffer.Add(Key(b.Position, away, SpiderCrabSurfaceNav.Kind.Ceiling, false));
            }
            else if (
                a.Kind == SpiderCrabSurfaceNav.Kind.Ceiling
                && b.Kind == SpiderCrabSurfaceNav.Kind.Wall
            )
            {
                SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(b.Column);
                Quaternion facing = SpiderCrabSurfaceMotion.FacingWallOnCeiling(column);
                buffer.Add(Key(a.Position, facing, SpiderCrabSurfaceNav.Kind.Ceiling, false));
                buffer.Add(
                    Key(
                        SpiderCrabSurfaceMotion.CeilingExit(column),
                        facing,
                        SpiderCrabSurfaceNav.Kind.Ceiling,
                        false
                    )
                );
                SpiderCrabSurfaceMotion.CeilingToLane(column, buffer, LaneDirection(b, after));
            }
            else if (
                a.Kind == SpiderCrabSurfaceNav.Kind.Wall
                && b.Kind == SpiderCrabSurfaceNav.Kind.Wall
            )
            {
                AppendLaneMove(from, a, b, buffer);
            }
            else
            {
                // 천장 칸끼리: 제자리에서 진행 방향으로 돌고 곧게 간다.
                Vector3 direction = Vector3.ProjectOnPlane(b.Position - a.Position, Vector3.up);
                Quaternion rotation =
                    direction.sqrMagnitude > 1e-4f
                        ? Quaternion.LookRotation(direction.normalized, Vector3.down)
                        : _keys[_keys.Count - 1].Rotation;
                buffer.Add(Key(a.Position, rotation, SpiderCrabSurfaceNav.Kind.Ceiling, false));
                buffer.Add(Key(b.Position, rotation, SpiderCrabSurfaceNav.Kind.Ceiling, false));
            }

            foreach (SpiderCrabSurfaceMotion.Key key in buffer)
            {
                AddKey(key.Position, key.Rotation, key.Surface, key.Down, -1);
            }

            if (_keys.Count > start)
            {
                _keyNode[_keyNode.Count - 1] = to;
            }
        }

        // 벽 레인을 따라 옆으로 간다. 진행 방향이 반대로 바뀌면 몸을 돌릴 수 있는 높이(TurnUp)에서 머리를 위로 거쳐 돈다.
        private void AppendLaneMove(
            int from,
            SpiderCrabSurfaceNav.Node a,
            SpiderCrabSurfaceNav.Node b,
            List<SpiderCrabSurfaceMotion.Key> buffer
        )
        {
            SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(a.Column);
            float direction = Mathf.Sign(Vector3.Dot(b.Position - a.Position, column.Along));
            Quaternion lane = SpiderCrabSurfaceMotion.LaneRotation(column, direction);
            Quaternion last = _keys[_keys.Count - 1].Rotation;
            if (Quaternion.Angle(last, lane) > 100f)
            {
                // 이 기둥에서는 반 바퀴 돌 자리가 좁으면(옆 문틀·벽) 가던 방향으로 돌 수 있는 기둥까지 가서 돌고 돌아온다.
                // 가던 방향에 없으면(레인 끝·문 앞) 머리 방향은 그대로 두고 뒤쪽(새로 갈 방향)의 돌 수 있는 기둥까지 물러나서 돈다.
                SpiderCrabSurfaceNav.Column turnColumn = column;
                bool turnedBehind = false;
                if (!column.TurnClearUp && !column.TurnClearDown)
                {
                    bool found = FindTurnColumn(from, -direction, out int spot);
                    if (!found)
                    {
                        found = FindTurnColumn(from, direction, out spot);
                        turnedBehind = found;
                    }

                    if (found)
                    {
                        buffer.Add(
                            Key(_nav[spot].Position, last, SpiderCrabSurfaceNav.Kind.Wall, false)
                        );
                        turnColumn = _nav.ColumnAt(_nav[spot].Column);
                    }
                }

                // 머리를 위(안 되면 아래)로 거쳐 돈다. 몸통이 바닥·천장·옆 문틀에 닿지 않는 쪽을 고른다.
                bool viaUp =
                    turnColumn.TurnClearUp
                    || (
                        !turnColumn.TurnClearDown
                        && (turnColumn.CanTurnUp || !turnColumn.CanTurnDown)
                    );
                Vector3 turn = SpiderCrabSurfaceMotion.WallPoint(
                    turnColumn,
                    viaUp ? turnColumn.TurnUp : turnColumn.TurnDown
                );
                Vector3 pivot = viaUp ? Vector3.up : Vector3.down;
                buffer.Add(Key(turn, last, SpiderCrabSurfaceNav.Kind.Wall, false));
                buffer.Add(
                    Key(
                        turn,
                        Quaternion.LookRotation(pivot, turnColumn.Normal),
                        SpiderCrabSurfaceNav.Kind.Wall,
                        false
                    )
                );
                buffer.Add(Key(turn, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
                if (turnedBehind)
                {
                    // 이미 새로 갈 방향 쪽에 와 있으므로 a로 되돌아가지 않고 b로 간다.
                    buffer.Add(Key(b.Position, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
                    return;
                }
            }

            buffer.Add(Key(a.Position, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
            buffer.Add(Key(b.Position, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
        }

        // from 칸에서 같은 벽 레인을 heading 방향(Along 기준 부호)으로 따라가며, 몸을 반 바퀴 돌릴 수 있는 가장 가까운 칸(최대 8칸).
        private bool FindTurnColumn(int from, float heading, out int found)
        {
            found = -1;
            int current = from;
            Vector3 normal = _nav[from].Normal;
            Vector3 along = _nav.ColumnAt(_nav[from].Column).Along;
            for (int step = 0; step < 8; step++)
            {
                int next = -1;
                foreach (SpiderCrabSurfaceNav.Edge edge in _nav.EdgesOf(current))
                {
                    SpiderCrabSurfaceNav.Node node = _nav[edge.To];
                    if (
                        node.Kind == SpiderCrabSurfaceNav.Kind.Wall
                        && Vector3.Dot(node.Normal, normal) > 0.99f
                        && Vector3.Dot(node.Position - _nav[current].Position, along) * heading
                            > 0.2f
                    )
                    {
                        next = edge.To;
                        break;
                    }
                }

                if (next < 0)
                {
                    return false;
                }

                SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(_nav[next].Column);
                if (column.TurnClearUp || column.TurnClearDown)
                {
                    found = next;
                    return true;
                }

                current = next;
            }

            return false;
        }

        // 다음에 레인을 따라 갈 방향(다음 칸이 같은 벽이면 그쪽, 아니면 지금 방향 유지).
        private float LaneDirection(SpiderCrabSurfaceNav.Node node, int after)
        {
            SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(node.Column);
            if (after >= 0 && _nav[after].Kind == SpiderCrabSurfaceNav.Kind.Wall)
            {
                float dot = Vector3.Dot(_nav[after].Position - node.Position, column.Along);
                if (Mathf.Abs(dot) > 0.01f)
                {
                    return Mathf.Sign(dot);
                }
            }

            return 1f;
        }

        private float CurrentLaneDirection(SpiderCrabSurfaceNav.Node node)
        {
            SpiderCrabSurfaceNav.Column column = _nav.ColumnAt(node.Column);
            Vector3 forward = _keys[_keys.Count - 1].Rotation * Vector3.forward;
            float dot = Vector3.Dot(forward, column.Along);
            return Mathf.Abs(dot) > 0.3f ? Mathf.Sign(dot) : 1f;
        }

        private static SpiderCrabSurfaceMotion.Key Key(
            Vector3 position,
            Quaternion rotation,
            SpiderCrabSurfaceNav.Kind surface,
            bool down
        )
        {
            return new SpiderCrabSurfaceMotion.Key
            {
                Position = position,
                Rotation = rotation,
                Surface = surface,
                Down = down,
            };
        }

        private void AddKey(
            Vector3 position,
            Quaternion rotation,
            SpiderCrabSurfaceNav.Kind surface,
            bool down,
            int node
        )
        {
            _keys.Add(Key(position, rotation, surface, down));
            _keyNode.Add(node);
        }

        private int SegmentAt(float position)
        {
            int index = 0;
            while (index < _keyDistance.Count - 2 && _keyDistance[index + 1] <= position)
            {
                index++;
            }

            return index;
        }

        private void Evaluate(
            float position,
            out Vector3 point,
            out Quaternion rotation,
            out SpiderCrabSurfaceMotion.Key current
        )
        {
            int segment = SegmentAt(position);
            SpiderCrabSurfaceMotion.Key a = _keys[segment];
            SpiderCrabSurfaceMotion.Key b = _keys[segment + 1];
            float length = _keyDistance[segment + 1] - _keyDistance[segment];
            float t =
                length > 1e-5f ? Mathf.Clamp01((position - _keyDistance[segment]) / length) : 1f;
            point = Vector3.Lerp(a.Position, b.Position, t);
            rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t);
            current = b;
        }

        // 노린 플레이어 쪽으로 다가갈 칸: 같은 섬에서 플레이어 머리 위에 가장 가까운 천장(없으면 벽) 칸.
        private int TargetNodeFor(MonsterTarget target)
        {
            int node = _nav.FindNearest(
                target.Position,
                _island,
                SpiderCrabSurfaceNav.Kind.Ceiling
            );
            return node >= 0
                ? node
                : _nav.FindNearest(target.Position, _island, SpiderCrabSurfaceNav.Kind.Wall);
        }

        private bool IsAbove(MonsterTarget target, float radius)
        {
            Vector3 offset = target.Position - transform.position;
            float height = -offset.y;
            offset.y = 0f;
            return height > 1f && offset.sqrMagnitude <= radius * radius;
        }

        // 표면 경로를 마치고 바닥 자리에 섰다. 에이전트를 지금 자리로 옮기고 이동 권한을 MonsterBrain에 돌려준다.
        // landed가 false면(환풍구로 숨음) 에이전트 자리로 루트를 옮긴다. 모델이 숨어 있어 보이지 않는다.
        private void ReturnControl(bool landed)
        {
            ResetDetour();
            if (landed)
            {
                Vector3 position = transform.position;
                if (NavMesh.SamplePosition(position, out NavMeshHit hit, 1f, NavMesh.AllAreas))
                {
                    position = hit.position;
                }

                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.01f)
                {
                    forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
                }

                transform.SetPositionAndRotation(
                    position,
                    Quaternion.LookRotation(forward.normalized, Vector3.up)
                );
                if (_agent.enabled)
                {
                    // Warp는 에이전트의 목적지·경로를 지운다. 그러면 MonsterBrain이 "도착했다"고 보고 하던 이동(환풍구로 걸어가기 등)을
                    // 접으므로, 표면에 있는 동안 MonsterBrain이 정해 둔 목적지를 그대로 다시 준다.
                    bool hadDestination = _agent.hasPath || _agent.pathPending;
                    Vector3 destination = _agent.destination;
                    _agent.Warp(position);
                    if (hadDestination)
                    {
                        _agent.SetDestination(destination);
                    }
                }
            }

            if (!landed)
            {
                // 모델이 숨은 동안 바닥(에이전트 자리)으로 옮기고 똑바로 세운다.
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                Quaternion upright =
                    forward.sqrMagnitude > 0.01f
                        ? Quaternion.LookRotation(forward.normalized, Vector3.up)
                        : Quaternion.identity;
                transform.SetPositionAndRotation(
                    _agent.enabled ? _agent.nextPosition : transform.position,
                    upright
                );
            }

            _agent.updatePosition = true;
            _agent.updateRotation = true;
            _agent.updateUpAxis = true;

            _mode = Mode.Floor;
            _keys.Clear();
            _keyNode.Clear();
            _keyDistance.Clear();
            _pendingExit = false;
            _exitPlanned = false;
            _pendingGoal = -2;
            _urgent = false;
            _climbAllowedAt = Time.time + Random.Range(_climbCooldown.x, _climbCooldown.y);
            MonsterTarget target = _pendingTarget;
            _pendingTarget = null;
            _stalked = null;
            if (landed && target != null && target.IsAlive && target.isActiveAndEnabled)
            {
                _brain.ReportTargetVisible(target);
            }
        }

        // 천장에서 곧장 아래로 떨어진다. 몸을 좌우 축으로 반 바퀴 돌려 발부터 내리고, 몸통이 바닥에 닿지 않게 기다렸다 내려앉는다.
        private void StartDrop()
        {
            _mode = Mode.Drop;
            _dropVelocity = 0f;
            _dropElapsed = 0f;
            _dropStartRotation = transform.rotation;
            _dropFloor = transform.position.y - 5f;
            if (
                Physics.Raycast(
                    transform.position + Vector3.down * 0.2f,
                    Vector3.down,
                    out RaycastHit hit,
                    6f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                _dropFloor = hit.point.y;
            }

            if (
                NavMesh.SamplePosition(
                    new Vector3(transform.position.x, _dropFloor, transform.position.z),
                    out NavMeshHit onMesh,
                    1.5f,
                    NavMesh.AllAreas
                )
            )
            {
                _dropFloor = onMesh.position.y;
            }
        }

        private void UpdateDrop(float dt)
        {
            _dropElapsed += dt;
            _dropVelocity += DropGravity * dt;
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_dropElapsed / DropTurnSeconds));
            Vector3 pitchAxis = _dropStartRotation * Vector3.right;
            Quaternion rotation = Quaternion.AngleAxis(180f * turn, pitchAxis) * _dropStartRotation;

            Vector3 position = transform.position;
            float wanted = Mathf.Max(_dropFloor, position.y - _dropVelocity * dt);
            position.y = Mathf.Max(wanted, LowestOriginAbove(_dropFloor, rotation));
            if (position.y > wanted + 0.0001f)
            {
                _dropVelocity = 0f;
            }

            transform.SetPositionAndRotation(position, rotation);
            if (turn >= 1f && position.y <= _dropFloor + 0.001f)
            {
                ReturnControl(true);
            }
        }

        // 몸통 외곽선이 floorY 위로 간격만큼 떠 있으려면 기준점이 가장 낮게 내려갈 수 있는 높이.
        private static float LowestOriginAbove(float floorY, Quaternion rotation)
        {
            return floorY + SpiderCrabBody.Clearance * 0.5f - LowestOffset(rotation);
        }

        // 다리 보정이 쓰는 주변 면. 몸 아래(붙은 면)와 몸 앞뒤·좌우·위로 가까운 면을 레이로 찾는다. 모든 피어가 같은 방식으로 잰다.
        public int GetSurfacePlanes(Plane[] planes)
        {
            if (_mode is Mode.Floor or Mode.Return)
            {
                return 0;
            }

            Vector3 up = transform.up;
            Vector3 center = transform.position + up * 1.1f;
            int count = 0;
            if (Cast(transform.position + up * 0.8f, -up, 2f, out RaycastHit home))
            {
                planes[count++] = new Plane(home.normal, home.point);
            }

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            for (int i = 0; i < 5 && count < planes.Length; i++)
            {
                Vector3 direction = i switch
                {
                    0 => forward,
                    1 => -forward,
                    2 => right,
                    3 => -right,
                    _ => up,
                };
                if (!Cast(center, direction, 2.6f, out RaycastHit hit))
                {
                    continue;
                }

                bool duplicate = false;
                for (int j = 0; j < count; j++)
                {
                    if (Vector3.Dot(planes[j].normal, hit.normal) > 0.95f)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    planes[count++] = new Plane(hit.normal, hit.point);
                }
            }

            return count;
        }

        private static bool Cast(
            Vector3 origin,
            Vector3 direction,
            float distance,
            out RaycastHit hit
        )
        {
            return Physics.Raycast(
                    origin,
                    direction,
                    out hit,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                && hit.collider.GetComponentInParent<MonsterTarget>() == null;
        }

        private void LateUpdate()
        {
            ApplySway();
        }

        // 벽·천장을 기는 동안 다리 걸음에 맞춰 몸통을 약하게 들썩이고 흔든다. 붙은 면에서 멀어지는 쪽(몸 위)으로만 들썩이고,
        // 좌우·기울기는 몸통과 표면 사이 간격보다 작게 둔다. 보이는 자세(뼈대·메시)에만 더한다.
        private void ApplySway()
        {
            if (_rig == null)
            {
                return;
            }

            const float Lift = 0.02f;
            const float Bob = 0.04f;
            const float Side = 0.04f;
            const float RollDegrees = 2.5f;
            const float PitchDegrees = 1.5f;

            float dt = Time.deltaTime;
            bool crawling = _mode is Mode.Climb or Mode.Descend or Mode.Wall or Mode.Ceiling;
            _swayWeight = Mathf.MoveTowards(
                _swayWeight,
                crawling && _surfaceSpeed > 0.2f ? 1f : 0f,
                dt * 3f
            );
            Vector3 offset = Vector3.zero;
            Quaternion tilt = Quaternion.identity;
            if (_swayWeight > 0.001f)
            {
                float rate =
                    (_mode == Mode.Descend ? 9f : 6.5f) + Mathf.Min(_surfaceSpeed, 4f) * 1.5f;
                _swayPhase += dt * rate;
                float corner = _legs != null ? _legs.CornerFactor : 0f;
                float side = _swayWeight * (1f - corner);
                float bob = Lift + Bob * 0.5f * (1f + Mathf.Sin(_swayPhase * 2f));
                offset = new Vector3(Side * side * Mathf.Sin(_swayPhase), bob * _swayWeight, 0f);
                tilt = Quaternion.Euler(
                    PitchDegrees * side * Mathf.Sin(_swayPhase * 2f + 0.9f),
                    0f,
                    RollDegrees * side * Mathf.Sin(_swayPhase + 0.6f)
                );
            }

            // 바닥에서 몸 앞쪽이 정면 벽·닫힌 문에 겹치면 겹친 만큼 몸(뼈대·메시)을 뒤로 물린다. 보이는 모습만 바꾸고
            // 루트·에이전트 위치(MonsterBrain 도착 판정)는 그대로다. 몸을 돌리지 않으며, 뒤쪽 여유 공간만큼만 물린다.
            float wanted = FrontOverlap(out float room);
            _leanBack = Mathf.Min(Mathf.MoveTowards(_leanBack, wanted, dt * LeanRate), room);
            offset.z -= _leanBack;

            // Animator가 이번 프레임에 뼈대를 쓰지 않았으면(화면 밖 컬링) 지난 프레임 애니메이션 자세를 다시 쓴다.
            if (
                _rig.localPosition != _rigWrittenPosition
                || _rig.localRotation != _rigWrittenRotation
            )
            {
                _rigAnimatedPosition = _rig.localPosition;
                _rigAnimatedRotation = _rig.localRotation;
            }

            _rig.localPosition = offset + tilt * _rigAnimatedPosition;
            _rig.localRotation = tilt * _rigAnimatedRotation;
            _rigWrittenPosition = _rig.localPosition;
            _rigWrittenRotation = _rig.localRotation;
            if (_mesh != null)
            {
                _mesh.localPosition = offset + tilt * _meshBasePosition;
                _mesh.localRotation = tilt * _meshBaseRotation;
            }

            if (_breath != null)
            {
                _breath.localPosition = offset + tilt * _breathBasePosition;
                _breath.localRotation = tilt * _breathBaseRotation;
            }
        }

        // 낮은 표면에서 보이는 플레이어가 몸통 가까이 오면 몸 아래로 들어오기 전에 반응한다(몸통을 뚫고 지나가지 않게).
        // 천장이면 그 자리에서 떨어져 덮치고, 벽이면 빠르게 내려간다. 몸통 아래가 플레이어 키보다 높은 표면에서는 반응하지 않는다.
        private void ReactToPlayerBelow()
        {
            if (_pendingExit)
            {
                return;
            }

            float bottom = transform.position.y + LowestOffset(transform.rotation);
            Vector3 center = transform.position + transform.rotation * _bodyCenter;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                float gap = bottom - target.Position.y;
                Vector3 offset = target.Position - center;
                offset.y = 0f;
                if (
                    !target.IsAlive
                    || gap < 0f
                    || gap >= SpiderCrabBody.PlayerSpace
                    || offset.sqrMagnitude > LowSurfaceSenseRadius * LowSurfaceSenseRadius
                )
                {
                    continue;
                }

                Vector3 chest = target.Position + Vector3.up * (_settings.TargetHeight * 0.6f);
                if (IsBlocked(center, chest, target))
                {
                    continue;
                }

                _pendingTarget = target;
                _stalked = target;
                _awareness = 1f;
                if (_mode == Mode.Ceiling)
                {
                    LastExitReason = "player under low ceiling";
                    StartDrop();
                }
                else
                {
                    LeaveSurface(true, "player near low wall");
                }

                return;
            }
        }

        // 몸통 외곽선에서 가장 낮은 점이 기준점보다 얼마나 아래(-) 또는 위(+)에 있는지.
        private static float LowestOffset(Quaternion rotation)
        {
            float lowest = float.MaxValue;
            foreach (Vector2 point in SpiderCrabBody.SectionHull)
            {
                for (int row = 0; row < 2; row++)
                {
                    float x = row == 0 ? SpiderCrabBody.MinX : SpiderCrabBody.MaxX;
                    lowest = Mathf.Min(lowest, (rotation * new Vector3(x, point.y, point.x)).y);
                }
            }

            return lowest;
        }

        // 바닥에서 몸 앞쪽(앞다리 포함 외곽선 앞 끝)이 정면·좌우 25도 벽에 들어간 깊이(물리고 싶은 거리).
        // room은 몸통 전체를 지금 자세에서 뒤로 쓸어 보았을 때 새로 닿는 벽·물체 바로 앞까지의 거리(물려도 되는 최대 거리)다.
        private float FrontOverlap(out float room)
        {
            room = 0f;
            if (_mode is not (Mode.Floor or Mode.Return))
            {
                return 0f;
            }

            room = FreeRoomBehind();

            Vector3 forward = transform.forward;
            Vector3 up = transform.up;
            float need = 0f;
            for (int level = 0; level < 2; level++)
            {
                Vector3 center = transform.position + up * (level == 0 ? 0.6f : 1.3f);
                for (int i = -1; i <= 1; i++)
                {
                    float angle = 25f * i;
                    float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float reach = (SpiderCrabBody.FrontZ + SpiderCrabBody.Clearance) / cos;
                    Vector3 direction = Quaternion.AngleAxis(angle, up) * forward;
                    if (Cast(center, direction, reach, out RaycastHit hit))
                    {
                        need = Mathf.Max(need, (reach - hit.distance) * cos);
                    }
                }
            }

            if (need <= 0f)
            {
                return 0f;
            }

            return Mathf.Min(need, room);
        }

        // 바닥을 걷는 동안(서버) NavMesh에 없는 실제 충돌체(미션 장치·열린 문짝 등)를 앞에서 미리 보고 옆으로 짧게 비켜 지나간다.
        // 가려는 방향으로 몸통 전체를 DetourLookAhead까지 쓸어 막히면, 좌우로 DetourStep씩 DetourMaxOffset까지 옮긴 선 중
        // (1) 옆으로 옮기는 동안 (2) 옮긴 선을 따라 앞으로 몸통 전체가 비어 있고 (3) 두 길 모두 NavMesh 안인 가장 가까운 선을 고른다.
        // 그 선을 따라 장애물 + 몸통 길이만큼 지나간 뒤 원래 경로로 돌아간다. 목적지·속도(MonsterBrain)는 바꾸지 않고 걷는 방향만 튼다.
        // 비킬 선이 없으면 억지로 밀지 않고 원래 경로를 따른다(DetourBlockedFrames로 센다).
        private void SteerAroundObstacles()
        {
            Vector3 position = transform.position;

            // 순간이동(Warp·환풍구)으로 크게 옮겨졌으면 이전 우회 상태를 지운다.
            if ((position - _detourLastPosition).sqrMagnitude > 4f)
            {
                ResetDetour();
            }

            _detourLastPosition = position;
            if (
                !_agent.enabled
                || !_agent.isOnNavMesh
                || _agent.isStopped
                || _agent.pathPending
                || _agent.remainingDistance < 1.5f
                || _brain.IsInVent
                || !_brain.IsVisible
            )
            {
                ResetDetour();
                return;
            }

            Vector3 desired = _agent.desiredVelocity;
            desired.y = 0f;
            float speed = desired.magnitude;
            if (speed < 0.3f)
            {
                return;
            }

            desired /= speed;
            if (_detourActive)
            {
                float passed = Vector3.Dot(position - _detourAnchor, _detourAxis);
                if (passed > _detourLength || Vector3.Angle(desired, _detourAxis) > 60f)
                {
                    _detourActive = false;
                    _detourEndedAt = Time.time;
                }
                else
                {
                    // 옮긴 선으로 다가가며(옆 오차를 1.5 m 앞에서 메움) 장애물 옆을 지난다.
                    Vector3 side = Vector3.Cross(Vector3.up, _detourAxis);
                    float error = _detourOffset - Vector3.Dot(position - _detourAnchor, side);
                    Vector3 heading = (_detourAxis * 1.5f + side * error).normalized;
                    DetourFrames++;
                    _agent.velocity = heading * speed;
                    return;
                }
            }

            float look = Mathf.Min(_agent.remainingDistance - 0.5f, DetourLookAhead);
            if (IsBodyPathClear(position, desired, desired, look, 0f, out float hit))
            {
                return;
            }

            // 같은 장애물 근처에서 다시 막히면(우회가 끝나고 DetourRejoinSeconds 안, 방향 30도 안) 처음 경로 선을 기준으로 다시 잰다.
            // 그래야 비킨 자리에서 또 비켜 원래 경로에서 점점 멀어지지 않는다(처음 선에서 DetourMaxOffset 이내).
            bool same =
                Time.time - _detourEndedAt < DetourRejoinSeconds
                && Vector3.Angle(desired, _detourAxis) < 30f;
            Vector3 anchor = same ? _detourAnchor : position;
            Vector3 axis = same ? _detourAxis : desired;
            Vector3 right = Vector3.Cross(Vector3.up, axis);
            float current = Vector3.Dot(position - anchor, right);
            if (
                TryFindDetour(position, axis, right, current, look, DetourMargin, out float offset)
                || TryFindDetour(position, axis, right, current, look, 0f, out offset)
            )
            {
                _detourSide = Mathf.Sign(offset);
                _detourActive = true;
                _detourAnchor = anchor;
                _detourAxis = axis;
                _detourOffset = offset;
                _detourLength =
                    Vector3.Dot(position - anchor, axis)
                    + hit
                    + (SpiderCrabBody.FrontZ - SpiderCrabBody.BackZ)
                    + DetourMargin;
                DetourFrames++;
                return;
            }

            DetourBlockedFrames++;
            LastDetourBlockedAt = position;
        }

        // 경로 선(anchor·axis)에서 옆으로 DetourStep씩 DetourMaxOffset까지, 가까운 거리부터 찾는다. 옆으로 옮기는 동안과 옮긴 선을 따라
        // 앞으로 몸통(좌우로 grow만큼 넓힌 상자)이 닿는 것이 없고 두 길 모두 NavMesh 안인 가장 가까운 선(경로 선 기준 옆 거리)을 돌려준다.
        private bool TryFindDetour(
            Vector3 position,
            Vector3 axis,
            Vector3 right,
            float current,
            float look,
            float grow,
            out float offset
        )
        {
            offset = 0f;
            float first = _detourSide != 0f ? _detourSide : 1f;
            for (
                float distance = DetourStep;
                distance <= DetourMaxOffset + 0.001f;
                distance += DetourStep
            )
            {
                for (int k = 0; k < 2; k++)
                {
                    float total = (k == 0 ? first : -first) * distance;
                    float amount = total - current;
                    if (Mathf.Abs(amount) < 0.01f)
                    {
                        continue;
                    }

                    Vector3 shift = right * amount;
                    Vector3 from = _agent.nextPosition;
                    if (
                        NavMesh.Raycast(from, from + shift, out _, NavMesh.AllAreas)
                        || NavMesh.Raycast(
                            from + shift,
                            from + shift + axis * look,
                            out _,
                            NavMesh.AllAreas
                        )
                        || !IsBodyPathClear(
                            position,
                            axis,
                            shift / Mathf.Abs(amount),
                            Mathf.Abs(amount),
                            grow,
                            out _
                        )
                        || !IsBodyPathClear(position + shift, axis, axis, look, grow, out _)
                    )
                    {
                        continue;
                    }

                    offset = total;
                    return true;
                }
            }

            return false;
        }

        private void ResetDetour()
        {
            _detourActive = false;
            _detourSide = 0f;
            _detourEndedAt = float.NegativeInfinity;
        }

        // origin에 facing 방향을 보고 선 몸통(앞다리 포함 외곽선을 감싸는 상자)을 direction으로 distance만큼 쓸었을 때 닿는 것이 없는지.
        // 시작부터 겹쳐 있는 물체는 Unity가 빼므로, 이미 옆에 붙은 물체는 그쪽으로 다가갈 때만 막힌다. hit은 처음 닿은 거리.
        // grow는 몸통 좌우에 더하는 여유(벽·물체에 바짝 붙어 지나가지 않게).
        private bool IsBodyPathClear(
            Vector3 origin,
            Vector3 facing,
            Vector3 direction,
            float distance,
            float grow,
            out float hit
        )
        {
            hit = distance;
            Quaternion rotation = Quaternion.LookRotation(facing, Vector3.up);
            Vector3 center =
                origin
                + rotation
                    * new Vector3(
                        (SpiderCrabBody.MinX + SpiderCrabBody.MaxX) * 0.5f,
                        (SpiderCrabBody.BottomY + SpiderCrabBody.TopY) * 0.5f,
                        (SpiderCrabBody.BackZ + SpiderCrabBody.FrontZ) * 0.5f
                    );
            Vector3 half =
                new Vector3(
                    (SpiderCrabBody.MaxX - SpiderCrabBody.MinX) * 0.5f,
                    (SpiderCrabBody.TopY - SpiderCrabBody.BottomY) * 0.5f,
                    (SpiderCrabBody.FrontZ - SpiderCrabBody.BackZ) * 0.5f
                )
                - Vector3.one * (SpiderCrabBody.Clearance * 0.5f)
                + Vector3.right * grow;
            int count = Physics.BoxCastNonAlloc(
                center,
                half,
                direction,
                _leanHits,
                rotation,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            bool clear = true;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = _leanHits[i];
                if (
                    candidate.distance > 0f
                    && candidate.collider.GetComponentInParent<MonsterTarget>() == null
                )
                {
                    clear = false;
                    hit = Mathf.Min(hit, candidate.distance);
                }
            }

            return clear;
        }

        // 몸통 상자(앞다리 포함 앞 끝 ~ 뒤 끝, 몸통 아래 ~ 위)를 지금 자세에서 뒤로 MaxLean까지 쓸어 처음 닿는 물체 바로 앞까지의 거리.
        // 시작할 때 이미 겹쳐 있는 물체(물리는 이유인 앞쪽 벽·문)는 Unity가 빼므로, 물리면서 새로 닿는 뒤쪽·옆 물체만 막는다.
        private float FreeRoomBehind()
        {
            Vector3 center =
                transform.position
                + transform.rotation
                    * new Vector3(
                        (SpiderCrabBody.MinX + SpiderCrabBody.MaxX) * 0.5f,
                        (SpiderCrabBody.BottomY + SpiderCrabBody.TopY) * 0.5f,
                        (SpiderCrabBody.BackZ + SpiderCrabBody.FrontZ) * 0.5f
                    );
            Vector3 half =
                new Vector3(
                    (SpiderCrabBody.MaxX - SpiderCrabBody.MinX) * 0.5f,
                    (SpiderCrabBody.TopY - SpiderCrabBody.BottomY) * 0.5f,
                    (SpiderCrabBody.FrontZ - SpiderCrabBody.BackZ) * 0.5f
                )
                - Vector3.one * (SpiderCrabBody.Clearance * 0.5f);
            int count = Physics.BoxCastNonAlloc(
                center,
                half,
                -transform.forward,
                _leanHits,
                transform.rotation,
                MaxLean,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            float room = MaxLean;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _leanHits[i];
                if (
                    hit.distance <= 0f
                    || hit.collider.GetComponentInParent<MonsterTarget>() != null
                )
                {
                    continue;
                }

                room = Mathf.Min(room, hit.distance - SpiderCrabBody.Clearance);
            }

            return Mathf.Max(0f, room);
        }

        private bool IsPlayerNear(float distance)
        {
            Vector3 root = transform.position;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (target.IsAlive && (target.Position - root).sqrMagnitude <= distance * distance)
                {
                    return true;
                }
            }

            return false;
        }

        // 벽·천장에 붙은 몸의 눈으로 본다. 시야 거리·알아채는 시간·손전등 규칙은 MonsterVision과 같은 설정값을 쓴다.
        // 알아채면 같은 섬 안에서 그 플레이어 쪽(머리 위)으로 다가가고, 바로 아래에 오면 떨어져 덮친다.
        // 섬 밖으로 가 버리면 가까운 바닥 자리로 내려가 MonsterBrain에 넘긴다(내려온 뒤에야 추격·공격이 시작된다).
        private void UpdateSurfaceVision(float dt)
        {
            Vector3 up = transform.up;
            Vector3 forward = transform.forward;
            Vector3 eye =
                transform.position + up * _surfaceEyeOffset + forward * _surfaceEyeForward;
            Vector3 axis = (forward + up).normalized;
            MonsterTarget seen = null;
            float nearest = float.MaxValue;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                float headHeight = target.IsCrouching
                    ? _settings.CrouchTargetHeight
                    : _settings.TargetHeight;
                Vector3 head = target.Position + Vector3.up * headHeight;
                Vector3 body = target.Position + Vector3.up * (headHeight * 0.6f);
                Vector3 toTarget = head - eye;
                float distance = toTarget.magnitude;
                if (distance >= nearest)
                {
                    continue;
                }

                bool lit =
                    target.IsFlashlightOn
                    && distance <= _settings.FlashlightReach
                    && Vector3.Angle(target.FlashlightForward, -toTarget)
                        <= _settings.FlashlightAngle * 0.5f;
                float viewDistance = target.IsFlashlightOn
                    ? _settings.LitViewDistance
                    : _settings.ViewDistanceAt(_brain.Stage);
                bool inView =
                    distance <= viewDistance
                    && Vector3.Angle(axis, toTarget) <= _settings.ViewAngle * 0.5f;
                if (
                    !(inView || lit)
                    || (IsBlocked(eye, head, target) && IsBlocked(eye, body, target))
                )
                {
                    continue;
                }

                seen = target;
                nearest = distance;
            }

            if (seen == null)
            {
                _awareness = Mathf.MoveTowards(_awareness, 0f, _settings.AwarenessDecay * dt);
                if (_awareness <= 0f)
                {
                    _stalked = null;
                }

                return;
            }

            float noticeTime = Mathf.Lerp(
                _settings.NoticeTimeNear,
                _settings.NoticeTimeFarAt(_brain.Stage),
                nearest / _settings.ViewDistanceAt(_brain.Stage)
            );
            _awareness = Mathf.MoveTowards(_awareness, 1f, dt / Mathf.Max(0.01f, noticeTime));
            if (_awareness < 1f)
            {
                return;
            }

            _pendingTarget = seen;
            _stalked = seen;
            if (_mode == Mode.Ceiling && IsAbove(seen, AmbushRadius))
            {
                StartDrop();
                return;
            }

            // 다가갈 칸이 바뀌었으면(1초에 한 번, 1.5 m 이상 바뀔 때만) 다음 칸 경계에서 경로를 다시 찾는다.
            int goal = TargetNodeFor(seen);
            if (goal < 0 || Time.time - _lastRetargetAt < RetargetSeconds)
            {
                return;
            }

            bool changed =
                _goalNode < 0
                || Vector3.Distance(_nav[goal].Position, _nav[_goalNode].Position)
                    > RetargetDistance;
            if (changed)
            {
                _lastRetargetAt = Time.time;
                _pendingGoal = goal;
            }

            // 섬에서 다가갈 수 있는 가장 가까운 칸도 플레이어와 멀면 내려가서 쫓는다.
            if (Vector3.Distance(_nav[goal].Position, seen.Position) > 6f)
            {
                LeaveSurface(true, "target out of reach");
            }
        }

        private static bool IsBlocked(Vector3 eye, Vector3 point, MonsterTarget target)
        {
            Vector3 from = eye;
            Vector3 direction = (point - eye).normalized;
            for (int i = 0; i < 4; i++)
            {
                if (
                    !Physics.Linecast(
                        from,
                        point,
                        out RaycastHit hit,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    return false;
                }

                if (hit.transform.IsChildOf(target.transform))
                {
                    return false;
                }

                if (!IsSeeThrough(hit.collider))
                {
                    return true;
                }

                from = hit.point + direction * 0.01f;
            }

            return true;
        }

        private static bool IsSeeThrough(Collider collider)
        {
            if (collider.TryGetComponent(out Renderer renderer))
            {
                Material material = renderer.sharedMaterial;
                return material != null
                    && material.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            return collider.GetComponentInParent<Telephone.TelephoneBoothDoor>() != null;
        }

        // 확인용(서버): 지금 자리(바닥 자리 반경 안)에서 표면 이동을 시작해 goal 칸으로 간다. 오르기 확률·쿨타임과 상관없이 바로 시도한다.
        public bool ServerStartTravel(int goal)
        {
            if (!IsAuthority || _nav == null || !_nav.Ready || _mode != Mode.Floor)
            {
                return false;
            }

            int start = _nav.FindFloorNode(transform.position, ClimbSearchRadius);
            if (
                start < 0
                || goal < 0
                || _nav[goal].Island != _nav[start].Island
                || !_nav.FindPath(start, goal, _nodePath)
            )
            {
                return false;
            }

            TakeControl();
            _island = _nav[start].Island;
            _currentNode = start;
            _leaveSurfaceAt = Time.time + 999f;
            WallTravel = 0f;
            CeilingTravel = 0f;
            BuildPlan(_nodePath, goal);
            _mode = Mode.Climb;
            return true;
        }

        // 확인용(서버): 표면 위에서 다음 칸 경계부터 goal 칸으로 간다(-1이면 바닥으로 내려간다).
        public void ServerRequestGoal(int goal)
        {
            if (goal < 0)
            {
                LeaveSurface(false, "requested");
            }
            else
            {
                _pendingGoal = goal;
            }
        }
    }
}
