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

        [SerializeField, Min(0.5f)]
        private float _maxClimbRootSpeed = 2.6f;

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
        private bool _urgent;
        private float _lastRetargetAt;
        private int _island = -1;
        private float _nextClimbCheck;
        private float _climbAllowedAt;
        private float _leaveSurfaceAt;
        private float _surfaceSpeed;
        private Vector3 _lastPosition;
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
            }
            else
            {
                UpdateSurface(dt);
            }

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

            // MonsterBrain이 쫓기·수색에 들어가거나 다른 층으로 가려 하면 내려간다.
            if (
                !_pendingExit
                && (
                    !IsSurfaceState()
                    || _settings.FloorOf(_agent.destination) != _brain.Floor
                    || IsHeadingToVent()
                )
            )
            {
                LeaveSurface(
                    _brain.State == MonsterState.Chase,
                    "brain state " + _brain.State + " / other floor or vent"
                );
            }

            if (!_pendingExit && Time.time >= _leaveSurfaceAt)
            {
                LeaveSurface(false, "surface time over");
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
                AppendLaneMove(a, b, buffer);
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
                // 머리를 위(안 되면 아래)로 거쳐 돈다. 그 높이에서 몸통이 바닥·천장에 닿지 않는 기둥이어야 한다.
                bool viaUp = column.CanTurnUp || !column.CanTurnDown;
                Vector3 turn = SpiderCrabSurfaceMotion.WallPoint(
                    column,
                    viaUp ? column.TurnUp : column.TurnDown
                );
                Vector3 pivot = viaUp ? Vector3.up : Vector3.down;
                buffer.Add(Key(turn, last, SpiderCrabSurfaceNav.Kind.Wall, false));
                buffer.Add(
                    Key(
                        turn,
                        Quaternion.LookRotation(pivot, column.Normal),
                        SpiderCrabSurfaceNav.Kind.Wall,
                        false
                    )
                );
                buffer.Add(Key(turn, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
            }

            buffer.Add(Key(a.Position, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
            buffer.Add(Key(b.Position, lane, SpiderCrabSurfaceNav.Kind.Wall, false));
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
                    _agent.Warp(position);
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
            float lowest = float.MaxValue;
            foreach (Vector2 point in SpiderCrabBody.SectionHull)
            {
                for (int row = 0; row < 2; row++)
                {
                    float x = row == 0 ? SpiderCrabBody.MinX : SpiderCrabBody.MaxX;
                    lowest = Mathf.Min(lowest, (rotation * new Vector3(x, point.y, point.x)).y);
                }
            }

            return floorY + SpiderCrabBody.Clearance * 0.5f - lowest;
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
