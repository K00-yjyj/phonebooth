using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Hiding;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    public enum MonsterState
    {
        Patrol,
        Investigate,
        Chase,
        Search,
    }

    // 괴물의 행동 판단. 서버에서만 동작하고 클라이언트는 동기화된 위치만 받는다.
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class MonsterBrain : MonoBehaviour
    {
        private const float ArrivalTolerance = 0.2f;
        private const float StareHold = 0.2f;

        // 목소리 흉내가 "말하는 중"으로 보이는 시간.
        private const float MimicSeconds = 3f;

        // 방 선택을 맡긴 뒤 이 시간 안에 답이 없으면(모델 불일치 등) 규칙대로 고른다. 안 그러면 영원히 서 있는다.
        private const float RoomChoiceTimeoutSeconds = 2f;

        // 부스 앞 자리에 이만큼 가까우면 도착으로 본다. 마지막으로 본 지점이 부스에서 이 거리 안이어야 숨은 것을 안다.
        private const float BoothStandTolerance = 0.4f;
        private const float BoothMemoryDistance = 3f;
        private const float BarrelPassPastCenter = .62f;
        private const float EyeContactStepDuration = .42f;
        private const float EyeContactStepSpeedMultiplier = 1.2f;
        private const float EyeContactMoveSample = .04f;
        private const float EyeContactRunSpeed = 3.25f;

        // 놓친 순간 위아래로 이보다 빨리 움직이고 있었으면 계단을 타던 것으로 본다.
        private const float StairClimbSpeed = 0.5f;

        // 숨은 곳에서 잡힌 사람을 죽일 때까지 때리는 횟수의 상한. 플레이어 체력(맞아야 죽는 횟수)보다 넉넉히 둔다.
        private const int CaughtKillHits = 10;

        // 이 간격 안에 이어서 들린 소리는 끊기지 않은 소리로 센다. 음성 소음은 0.5초마다 난다.
        private const float HideoutNoiseGap = 1f;

        // 추격 중 목표는 매 프레임 바뀌지만 경로 계산은 비싸다. 목표가 이만큼 움직였거나 이 시간이 지났을 때만 다시 요청한다.
        private const float ChaseRepathDistance = 0.5f;
        private const float ChaseRepathInterval = 0.2f;

        // 이보다 느리면 서 있던 것으로 보고 도주 방향을 쓰지 않는다. 앞선 지점은 이 거리 안에서만 걸을 수 있는 곳을 찾는다.
        private const float MinLeadSpeed = 0.5f;
        private const float LeadSampleDistance = 2f;

        // 문 닫힌 엘리베이터 칸처럼 어느 환풍구로도 걸어갈 수 없는 곳에 이만큼 갇혀 있으면 가까운 환풍구로 빠져나온다.
        // 길이 막혔을 때만 이 간격으로 확인한다(경로 계산이 비싸다).
        private const float TrappedEscapeSeconds = 3f;
        private const float TrappedCheckInterval = 1f;

        // 엘리베이터 칸 중심에서 가로·높이로 이 거리 안이면 그 칸 안에 갇힌 것으로 본다.
        // 칸은 5.2 x 5.0 m이고 문이 중심에서 4 m라 구석·문 앞까지 넉넉히 잡는다. 층 사이는 9 m다.
        private const float CabinReach = 4.5f;
        private const float CabinHeightReach = 3f;

        // 환풍구 입구 지점에서 이 거리 안에 멈춰야 들어간다. 정상 도착은 멈춤 거리(0.5 m 안팎) 안이다.
        private const float VentEntryReach = 2f;

        private enum VentTravel
        {
            None,
            WalkingToVent,
            Inside,
        }

        [SerializeField]
        private MonsterSettings _settings;

        private readonly List<MonsterWaypoint> _candidates = new List<MonsterWaypoint>();
        private readonly List<float> _exitWeights = new List<float>();

        // 순찰 방마다 "사람이 있을 확률"을 내는 예측. 설정에서 켜고 모델이 읽혔을 때만 있다.
        private PatrolPresenceTracker _presence;
        private readonly List<float> _presenceWeights = new List<float>();

        // 시작 엘리베이터. 탈출이 열리면(문이 다시 열려 출발할 수 있으면) 그 근처 방을 우선 순찰한다.
        private ElevatorEntrySequence _exit;

        private NavMeshAgent _agent;
        private BigEyesHideoutPeek _hideoutPeek;
        private bool _eyeContactPlayed;
        private float _eyeContactStepUntil;
        private Vector3 _eyeContactPlayerPosition;
        private float _eyeContactSampleAt;
        private BigEyesDeathMouth _deathMouth;
        private float _executionEndsAt;
        private float _executionStartsAt;
        private Vector3? _executionFacingPoint;
        private Vector3 _executionStepStart;
        private Vector3 _executionStepEnd;
        private MonsterWaypoint _patrolWaypoint;
        private float _patrolPauseLeft;

        // 추격 스태미너. 전속력으로 쫓는 동안 줄고 바닥나면 지친 속도로 쫓는다. 플레이어와 달리 누적 페널티는 없다.
        private float _chaseStamina;
        private bool _chaseTired;

        // 학습 결정이 정한 매복 시간. 방에 도착하면 그만큼 서서 기다린다(보고 들으면 평소처럼 반응).
        private float _ambushSeconds;
        private float _mimicUntil;
        private float _ignoreNoiseUntil;

        // 조사는 들은 소리 위치, 수색은 마지막 목격 위치.
        private Vector3 _focus;
        private bool _reachedFocus;
        private float _sweepTimeLeft;

        private MonsterTarget _chased;
        private float _lastSeenTime;

        // 마지막으로 직접 본 위치. _focus는 소리로 옮겨 가므로 "어디 숨었는지 아는가"는 이쪽으로도 본다.
        private Vector3 _lastSeenPosition;

        // 쫓다 놓친 플레이어. 마지막 목격 지점 근처 숨는 곳에 들어가 있으면 수색 대신 다시 쫓아 문 앞 포위로 잇는다.
        private MonsterTarget _lostTarget;
        private Vector3 _chaseDestination;
        private float _nextChaseRepathTime;

        // 놓쳤을 때 어느 쪽으로 도망갔는지 짐작하는 데 쓴다. 직전 목격과의 위치 차이로 잰다.
        private Vector3 _lastSeenVelocity;
        private float _appearedTime;

        // 순찰·조사 중 다른 층으로 갈 때만 환풍구를 쓴다. 추격·수색은 계단(NavMesh)으로 간다.
        private VentTravel _ventTravel;
        private MonsterVent _entryVent;
        private MonsterVent _exitVent;
        private Vector3 _afterVent;
        private float _ventTimeLeft;

        // 갇힌 것을 처음 확인한 시각. 갇히지 않았으면 음수다.
        private float _trappedSince = -1f;
        private float _nextTrappedCheck;
        private float _attackWindupLeft;
        private float _attackPauseLeft;

        // 목 뻗기 공격은 MonsterNeckLunge가 붙은 괴물(LongNeck)만 한다. _lunging은 지금 공격이 목 뻗기인 동안 켜진다.
        private bool _canLunge;
        private MonsterVision _vision;
        private bool _lunging;

        // 추격을 시작한 뒤 이 시각까지는 목을 뻗지 않고 서서 대상을 본다.
        private float _lungeHoldUntil;
        private bool _holdingLunge;

        // 쫓던 플레이어가 숨은 전화부스나 캐비닛. 이번 추격에서 한 번 기다린 곳은 다시 닫혀도 바로 연다.
        private Transform _siegeBooth;
        private System.Action _siegeOpen;
        private Transform _waitedBooth;
        private Vector3 _siegeStand;
        private Vector3? _siegePassStart;
        private bool _siegePassing;
        private HidingCabinet _openingCabinet;
        private MonsterTarget _cabinetVictim;

        // 노려보기 남은 시간을 세던 곳. 포위가 잠깐 풀렸다 같은 곳에 다시 붙어도 처음부터 세지 않는다.
        private Transform _stareBooth;
        private float _boothStareLeft;
        private float _boothDoorLeft;
        private bool _boothDoorOpened;

        // 쫓은 적 없는 사람이 숨어서 내는 소리. 같은 숨는 곳 근처에서 이어서 들린 시간을 쌓는다.
        private Transform _suspectHideout;
        private float _suspicion;
        private float _suspectHeardTime;

        // 이번 판에서 플레이어마다 보고 겪은 것. 추격을 시작한 층은 놓쳤을 때 다른 층으로 달아났는지 가리는 데 쓴다.
        private readonly MonsterPlayerMemory _memory = new MonsterPlayerMemory();
        private int _chaseStartFloor;

        // 숨는 버릇이 있는 사람을 놓쳤을 때 차례로 확인할 숨는 곳(S15P31E107-577). 맨 앞이 지금 가는 곳이다.
        private readonly List<Transform> _hideoutChecks = new List<Transform>();
        private Vector3 _checkStand;
        private bool _checkStarted;
        private float _checkWaitLeft;
        private float _checkTimeLeft;

        // 알아채는 중에는 멈춰 서서 그쪽을 본다. 보고가 끊기면 잠시 뒤 하던 이동을 이어 간다.
        private Vector3 _starePoint;
        private float _stareTimeLeft;
        private Renderer[] _renderers;

        // 붙어 있으면 등장 초반 뒤의 순찰 방은 이쪽이 고른다. 고르는 동안 괴물은 제자리에서 기다린다.
        private IPatrolRoomChooser _roomChooser;
        private bool _awaitingRoom;
        private float _awaitingRoomSince;

        // 공격 연출(애니메이션·소리)을 붙이는 곳.
        public event System.Action AttackStarted;

        // 목 뻗기 공격을 시작할 때의 대상. 같은 프레임의 AttackStarted보다 먼저 온다. 목 연출(MonsterNeckLunge)이 받는다.
        public event System.Action<MonsterTarget> LungeStarted;

        // 전화부스 문을 여는 동작을 시작할 때. 애니메이션이 받는다.
        public event System.Action BoothDoorOpening;

        // 타격이 실제로 맞았을 때와 그 타격으로 죽였을 때. 학습 보상용.
        public event System.Action TargetHit;
        public event System.Action TargetKilled;

        // 학습 에이전트가 관측·보상에 쓴다. 소리가 난 방, 와서 확인한 방, 추격 시작.
        public event System.Action<MonsterWaypoint> NoiseHeard;
        public event System.Action<MonsterWaypoint> RoomChecked;
        public event System.Action ChaseStarted;

        // 환풍구에 들어갈 때·나올 때. 클라이언트 동기화(MonsterVentSync)가 받는다.
        public event System.Action<MonsterVent> VentEntered;
        public event System.Action<MonsterVent> VentExited;

        // 순찰할 다음 방을 고르기 직전. 게임의 목소리 흉내(MonsterVoiceMimic)가 이때 발동 여부를 정한다.
        public event System.Action PatrolRoomPicking;

        // 순찰 방이 정해진 순간. 방식("exit" 탈출구 쪽, "learned" 학습 모델, "rule" 관심도 가중치)과 결정. 매치 로그가 받는다.
        // 발생하는 동안 PatrolCandidates에 그때 고를 수 있던 방이 들어 있다.
        public event System.Action<string, PatrolChoice> PatrolChosen;

        public IReadOnlyList<MonsterWaypoint> PatrolCandidates => _candidates;

        public MonsterState State { get; private set; }
        public MonsterTarget Chased => _chased;
        public MonsterPlayerMemory PlayerMemory => _memory;
        public int Floor => _settings.FloorOf(transform.position);
        public bool IsInVent => _ventTravel == VentTravel.Inside;

        // 목 뻗기 공격의 선딜레이부터 후딜레이가 끝날 때까지.
        public bool IsLunging => _lunging;

        // 목을 뻗는 괴물은 닿는 거리 안에서 본 사람을 알아채는 시간 없이 바로 쫓아, 그 자리에서 목을 뻗는다.
        public bool LungesOnSight(MonsterTarget target)
        {
            return _canLunge && IsWithin(target, _settings.LungeRange);
        }

        // 방 선택을 맡겨 두고 답을 기다리는 중인지. 시간 초과나 상태 변화로 접은 뒤 늦게 온 답을 걸러 낸다.
        public bool IsAwaitingRoomChoice => _awaitingRoom && State == MonsterState.Patrol;

        // 이번 순찰 구간을 달리는 중인지. 방을 고르기 전에 이미 정해져 있어 학습 관측이 읽는다.
        public bool IsPatrolRunning =>
            State == MonsterState.Patrol && _agent.speed > _settings.PatrolSpeed;

        // 마지막으로 추격을 끝낸(놓치거나 접은) 시각. 학습 보상이 "놓친 직후 다시 쫓기"를 가려낼 때 쓴다.
        public float ChaseEndedTime { get; private set; } = float.NegativeInfinity;

        // 환풍구 안에서는 모델을 숨긴다. 소리 같은 연출도 이 값을 따른다.
        public bool IsVisible { get; private set; } = true;

        // 목소리를 흉내 내는 중. 봇·플레이어 쪽에서 동료 단서로 착각하는 데 쓴다.
        public bool IsMimicking => Time.time < _mimicUntil;

        // 이번 판의 단계. 설정의 단계별 강화가 단계마다 붙는다(5단계가 기획서 기준). 서버가 MissionDirector에서 읽고, 학습 씬은 SetStage로 준다.
        private int _stage;

        public float ChaseStamina => _chaseStamina;
        public bool IsChaseTired => _chaseTired;
        public float AppearedTime => _appearedTime;
        public int Stage => _stage;
        public MonsterSettings Settings => _settings;

        // 환풍구에 들어가는 순간 이미 정해진 나올 환풍구. 서버(샌드박스) 전용이며 환풍구 소리가 읽는다.
        public MonsterVent ExitVent => _exitVent;

        // 괴물 전용 동작이 true를 돌려주는 동안은 공격을 시작하지 않고 계속 쫓기만 한다(S15P31E107-582).
        // SpiderCrab이 벽·천장에서 바닥으로 내려오는 중에 쓴다. 비어 있으면 기존과 같다.
        public System.Func<bool> AttackHold { get; set; }

        public void SetStage(int stage)
        {
            _stage = Mathf.Max(stage, 1);
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _renderers = GetComponentsInChildren<Renderer>();
            _vision = GetComponent<MonsterVision>();
            _canLunge = GetComponent<MonsterNeckLunge>() != null;
        }

        private void Start()
        {
            TryGetComponent(out _hideoutPeek);
            TryGetComponent(out _deathMouth);
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.IsServer)
            {
                _agent.enabled = false;
                enabled = false;
                return;
            }

            if (_stage == 0)
            {
                _stage = MissionDirector.Instance != null ? MissionDirector.Instance.Difficulty : 1;
            }

            _chaseStamina = _settings.ChaseStaminaAt(_stage);
            Debug.Log(
                $"[MonsterBrain] 단계 {_stage}: 추격 속도 {_settings.ChaseSpeedAt(_stage):F1} m/s, 추격 체력 {_chaseStamina:F0}, 시야 {_settings.ViewDistanceAt(_stage):F0} m, "
                    + $"시야 끝 알아채기 {_settings.NoticeTimeFarAt(_stage):F1}초, 수색 {_settings.SearchDurationAt(_stage):F0}초, "
                    + $"탈출구 순찰 {_settings.ExitPatrolChanceAt(_stage):F2}, 흉내 {_settings.MimicChanceAt(_stage):F2}"
            );
            _appearedTime = Time.time;
            _roomChooser = UsesLearnedRoomChoice ? GetComponent<IPatrolRoomChooser>() : null;
            PatrolPresenceModel presenceModel = _settings.UsePresencePatrol
                ? PatrolPresenceModel.Load(_settings.PresenceModel)
                : null;
            if (presenceModel != null)
            {
                // 인원은 매치 로그 첫 줄(players)과 같은 값이다. 모델이 그 값으로 학습했다.
                _presence = new PatrolPresenceTracker(
                    presenceModel,
                    _settings,
                    _appearedTime,
                    MonsterTarget.Active.Count,
                    _stage
                );
            }

            EnterPatrol();
        }

        // 학습 에이전트가 붙어 있고, 네트워크 게임이면 설정에서 켰을 때만 모델로 방을 고른다.
        public bool UsesLearnedRoomChoice
        {
            get
            {
                if (GetComponent<IPatrolRoomChooser>() == null)
                {
                    return false;
                }

                NetworkManager network = NetworkManager.Singleton;
                bool inGame = network != null && network.IsListening;
                return !inGame || _settings.UseLearnedRoomChoice;
            }
        }

        // 들은 소리는 그 방의 관심도로 남긴다. 추격 중에는 소리보다 눈에 보이는 플레이어를 우선하되,
        // 놓친 직후 마지막으로 보거나 들은 지점 근처에서 나는 소리는 계속 쫓는 근거가 되고, 그 소리 쪽으로 간다.
        // 플레이어 실제 위치는 쓰지 않는다. 환풍구 안에서는 듣지도 않고 나올 때까지 계획을 바꾸지 않는다.
        public void HearNoise(Vector3 position)
        {
            // 자기가 낸 흉내 소리는 듣지 않는다.
            if (IsInVent || Time.time < _ignoreNoiseUntil)
            {
                return;
            }

            MonsterWaypoint room = NearestWaypoint(position);
            if (room != null)
            {
                room.Interest = Mathf.Min(
                    room.Interest + _settings.InterestPerNoise,
                    _settings.MaxInterest
                );
                _presence?.Heard(room);
                NoiseHeard?.Invoke(room);
            }

            if (State == MonsterState.Chase)
            {
                // 문 앞 포위 중에는 소리로 자리를 옮기지 않는다. 옮기면 포위가 풀렸다 붙으며 노려보기가 길어진다.
                if (
                    _chased != null
                    && _siegeBooth == null
                    && Time.time > _lastSeenTime
                    && (position - _focus).sqrMagnitude
                        <= _settings.ChaseNoiseDistance * _settings.ChaseNoiseDistance
                )
                {
                    _lastSeenTime = Time.time;
                    _focus = GuessNoisePosition(position);
                }

                return;
            }

            Vector3 guess = GuessNoisePosition(position);
            if (SuspectHideout(guess))
            {
                return;
            }

            // 벽 쪽 전화부스처럼 걸을 수 없는 위치의 소리는 가장 가까운 걸을 수 있는 지점을 조사한다.
            // 짐작한 지점 근처가 막혀 있으면 실제 소리 위치로, 거기도 없으면 갈 수 없는 소리로 보고 무시한다.
            if (
                !NavMesh.SamplePosition(
                    guess,
                    out NavMeshHit reachable,
                    _settings.NoiseReachDistance,
                    NavMesh.AllAreas
                )
                && !NavMesh.SamplePosition(
                    position,
                    out reachable,
                    _settings.NoiseReachDistance,
                    NavMesh.AllAreas
                )
            )
            {
                return;
            }

            _focus = reachable.position;
            EnterSweep(MonsterState.Investigate, _settings.InvestigateSpeed);
        }

        // 본 적 없는 사람이라도 닫힌 숨는 곳 근처에서 소리가 이어지면 그 안에 있다고 보고 문 앞 포위로 넘어간다.
        // 실제 위치가 아니라 짐작한 소리 위치로 고르므로 멀리서는 어느 곳인지 자주 빗나간다. 조용해지면 잊는다.
        private bool SuspectHideout(Vector3 guess)
        {
            MonsterTarget hider = null;
            Transform hideout = null;
            float nearest = BoothMemoryDistance * BoothMemoryDistance;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                Transform spot = HideoutHolding(target, out bool isOpen, out _);
                if (spot == null || isOpen)
                {
                    continue;
                }

                float sqr = (guess - spot.position).sqrMagnitude;
                if (sqr <= nearest)
                {
                    nearest = sqr;
                    hider = target;
                    hideout = spot;
                }
            }

            if (hideout == null)
            {
                return false;
            }

            float gap = Time.time - _suspectHeardTime;
            _suspectHeardTime = Time.time;
            if (hideout != _suspectHideout)
            {
                _suspectHideout = hideout;
                _suspicion = 0f;
            }
            else if (gap <= HideoutNoiseGap)
            {
                _suspicion += gap;
            }
            else
            {
                _suspicion = Mathf.Max(0f, _suspicion - gap);
            }

            if (_suspicion < _settings.HideoutNoiseSeconds)
            {
                return false;
            }

            _suspicion = 0f;
            _ventTravel = VentTravel.None;
            _chased = hider;
            _lostTarget = null;
            _lastSeenTime = Time.time;
            _focus = hideout.position;
            _waitedBooth = null;
            _stareBooth = null;
            BeginChase();
            return true;
        }

        private Vector3 GuessNoisePosition(Vector3 position)
        {
            float error = Mathf.Min(
                Vector3.Distance(transform.position, position) * _settings.HearingErrorRatio,
                _settings.MaxHearingError
            );
            Vector2 offset = Random.insideUnitCircle * error;
            return position + new Vector3(offset.x, 0f, offset.y);
        }

        // 시각 감지가 플레이어를 보고 있는 동안 매 프레임 호출한다.
        public void ReportTargetVisible(MonsterTarget target) =>
            ReportTargetVisible(target, target.Position);

        internal void ReportTargetVisible(MonsterTarget target, Vector3 position)
        {
            if (!target.IsAlive || IsInVent || Time.time < _executionEndsAt)
            {
                return;
            }

            _memory.Seen(target);
            _ventTravel = VentTravel.None;
            if (_chased != target)
            {
                EndEyeContact();
            }
            _lastSeenVelocity =
                _chased == target && Time.time > _lastSeenTime
                    ? (position - _focus) / (Time.time - _lastSeenTime)
                    : Vector3.zero;
            // 쫓는 중에 다른 사람이 보여 대상이 바뀌면 그 사람을 새로 쫓기 시작한 것으로 센다.
            bool switched = State == MonsterState.Chase && _chased != target;
            _chased = target;
            _lastSeenTime = Time.time;
            _focus = position;
            _lastSeenPosition = position;
            if (switched)
            {
                _chaseStartFloor = _settings.FloorOf(target.Position);
                _memory.ChaseStarted(target);
            }

            if (State != MonsterState.Chase)
            {
                _waitedBooth = null;
                _stareBooth = null;
                BeginChase();
            }
        }

        private void BeginChase()
        {
            State = MonsterState.Chase;
            _eyeContactPlayed = false;
            _agent.speed = _chaseTired ? _settings.TiredChaseSpeed : _settings.ChaseSpeedAt(_stage);
            _stareTimeLeft = 0f;
            _attackWindupLeft = 0f;
            _attackPauseLeft = 0f;
            _lunging = false;
            _lungeHoldUntil = Time.time + _settings.LungeSightDelay;
            _holdingLunge = false;
            _agent.isStopped = false;
            if (_chased != null)
            {
                _chaseStartFloor = _settings.FloorOf(_chased.Position);
                _memory.ChaseStarted(_chased);
            }

            ChaseStarted?.Invoke();
        }

        internal bool CanReactToEyeContact(MonsterTarget target) =>
            !_eyeContactPlayed
            && _hideoutPeek != null
            && State == MonsterState.Chase
            && _chased == target
            && _siegeBooth == null
            && _attackWindupLeft <= 0f
            && _attackPauseLeft <= 0f
            && Time.time >= _executionEndsAt
            && !IsWithin(target, _settings.AttackRange)
            && !IsShutIn(target);

        internal void ReactToEyeContact(MonsterTarget target)
        {
            _eyeContactPlayed = true;
            _eyeContactStepUntil = Time.time + EyeContactStepDuration;
            _eyeContactPlayerPosition = target.Position;
            _eyeContactSampleAt = Time.time;
            _agent.speed = Mathf.Min(
                _agent.speed,
                _settings.PatrolSpeed * EyeContactStepSpeedMultiplier
            );
            _nextChaseRepathTime = 0f;
            _hideoutPeek.ShowEyeContact(target);
        }

        private void EndEyeContact()
        {
            ResumeChaseAfterEyeContactStep();
            _hideoutPeek?.HideEyeContact();
        }

        private void ResumeChaseAfterEyeContactStep()
        {
            if (_eyeContactStepUntil <= 0f)
            {
                return;
            }

            _eyeContactStepUntil = 0f;
            _agent.speed = _chaseTired ? _settings.TiredChaseSpeed : _settings.ChaseSpeedAt(_stage);
            _nextChaseRepathTime = 0f;
        }

        private void UpdateEyeContactStep()
        {
            if (
                _eyeContactStepUntil > 0f
                && (Time.time >= _eyeContactStepUntil || PlayerRunsAwayFromEyeContact())
            )
            {
                ResumeChaseAfterEyeContactStep();
            }
        }

        private bool PlayerRunsAwayFromEyeContact()
        {
            float sampleTime = Time.time - _eyeContactSampleAt;
            if (sampleTime < EyeContactMoveSample)
            {
                return false;
            }

            Vector3 playerPosition = _chased.Position;
            Vector3 movement = Vector3.ProjectOnPlane(
                playerPosition - _eyeContactPlayerPosition,
                Vector3.up
            );
            _eyeContactPlayerPosition = playerPosition;
            _eyeContactSampleAt = Time.time;

            Vector3 away = Vector3
                .ProjectOnPlane(playerPosition - transform.position, Vector3.up)
                .normalized;
            float runDistance = EyeContactRunSpeed * sampleTime;
            bool running =
                movement.sqrMagnitude >= runDistance * runDistance
                || (
                    _chased.TryGetComponent(out FirstPersonPlayerController player)
                    && player.IsRunningSynced
                    && movement.sqrMagnitude >= .01f * .01f
                );
            return running
                && Vector3.Dot(away, movement.normalized) > .55f
                && Vector3.Dot(away, _chased.transform.forward) > .5f;
        }

        // 쫓다 놓친 플레이어가 마지막 목격 지점 근처 숨는 곳에 들어가 있으면 어디 숨었는지 아는 것이다.
        // 주변을 배회하는 대신 다시 쫓아 문 앞 포위(노려보다 열기)로 잇는다. 기다린 곳 기록은 그대로 둔다.
        private bool ResumeChaseIfHiding()
        {
            if (_lostTarget == null || !_lostTarget.IsAlive || !HidesNearLastSeen(_lostTarget))
            {
                return false;
            }

            _chased = _lostTarget;
            _lostTarget = null;
            _lastSeenTime = Time.time;
            _focus = _chased.Position;
            BeginChase();
            return true;
        }

        // 시각 감지가 플레이어를 알아채는 중일 때 매 프레임 호출한다. 추격 중에는 오지 않는다.
        public void ReportSuspicion(Vector3 position)
        {
            if (IsInVent)
            {
                return;
            }

            _starePoint = position;
            _stareTimeLeft = StareHold;
        }

        private void Update()
        {
            CoolInterest();
            _presence?.Tick(transform.position);
            if (Time.time < _executionEndsAt)
            {
                if (_executionFacingPoint.HasValue)
                {
                    float elapsed = Time.time - _executionStartsAt;
                    float step = BigEyesExecution.Ease(
                        elapsed,
                        BigEyesExecution.GrabContact,
                        BigEyesExecution.PullEnd
                    );
                    Vector3 position = Vector3.Lerp(_executionStepStart, _executionStepEnd, step);
                    _agent.Move(position - transform.position);
                    FaceTowards(_executionFacingPoint.Value);
                }

                return;
            }

            UpdateChaseStamina();
            if (UpdateStare())
            {
                return;
            }

            if (_ventTravel != VentTravel.None)
            {
                UpdateVentTravel();
                return;
            }

            if (EscapeIfTrapped())
            {
                return;
            }

            switch (State)
            {
                case MonsterState.Patrol:
                    UpdatePatrol();
                    break;
                case MonsterState.Investigate:
                    if (!ResumeChaseIfHiding())
                    {
                        UpdateSweep(_settings.InvestigateRadius);
                    }
                    break;
                case MonsterState.Chase:
                    UpdateChase();
                    break;
                case MonsterState.Search:
                    if (!ResumeChaseIfHiding() && !UpdateHideoutChecks())
                    {
                        UpdateSweep(_settings.SearchRadius);
                    }
                    break;
            }
        }

        // 들은 지 오래된 소리는 잊는다.
        private void CoolInterest()
        {
            float step = _settings.InterestDecay * Time.deltaTime;
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                waypoint.Interest = Mathf.MoveTowards(waypoint.Interest, 0f, step);
            }
        }

        // 방에 와서 확인했으면 그 방의 소리는 잊는다.
        private void ForgetRoom(MonsterWaypoint room)
        {
            if (room != null)
            {
                room.Interest = 0f;
                RoomChecked?.Invoke(room);
            }
        }

        // 멈춰 선 채 플레이어 쪽으로 몸만 돌린다. 하던 상태의 시간은 그동안 흐르지 않는다.
        private bool UpdateStare()
        {
            if (_stareTimeLeft <= 0f)
            {
                return false;
            }

            _stareTimeLeft -= Time.deltaTime;
            if (_stareTimeLeft <= 0f)
            {
                _agent.isStopped = false;
                return false;
            }

            _agent.isStopped = true;
            Vector3 toPoint = _starePoint - transform.position;
            toPoint.y = 0f;
            if (toPoint.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(toPoint),
                    _settings.StareTurnSpeed * Time.deltaTime
                );
            }

            return true;
        }

        // 판이 끝나 괴물이 사라질 때 플레이어별 기억을 남긴다. 클라이언트는 기억이 비어 있어 찍지 않는다.
        private void OnDestroy()
        {
            if (_memory.Known.Count > 0)
            {
                Debug.Log($"[MonsterMemory] {_memory.Summary()}");
            }
        }

        private void MarkChaseEnded()
        {
            EndEyeContact();
            _hideoutPeek?.Hide();
            if (State == MonsterState.Chase)
            {
                ChaseEndedTime = Time.time;
            }
        }

        private void EnterPatrol()
        {
            MarkChaseEnded();
            State = MonsterState.Patrol;
            _chased = null;
            _lostTarget = null;
            MoveToNextWaypoint();
        }

        private void UpdatePatrol()
        {
            if (_awaitingRoom)
            {
                if (Time.time - _awaitingRoomSince < RoomChoiceTimeoutSeconds)
                {
                    return;
                }

                Debug.LogWarning("[MonsterBrain] 방 선택 응답이 없어 규칙대로 고릅니다.");
                _awaitingRoom = false;
                _patrolWaypoint = PickPatrolWaypoint();
                if (_patrolWaypoint != null)
                {
                    MoveTo(_patrolWaypoint.Position);
                }

                return;
            }

            if (_patrolPauseLeft > 0f)
            {
                _patrolPauseLeft -= Time.deltaTime;
                if (_patrolPauseLeft <= 0f)
                {
                    MoveToNextWaypoint();
                }

                return;
            }

            if (HasArrived())
            {
                _patrolPauseLeft = Mathf.Max(_settings.PatrolPause, _ambushSeconds);
                _ambushSeconds = 0f;
                ForgetRoom(_patrolWaypoint);
            }
        }

        // 플레이어 목소리 흉내. 학습 씬에서는 Voice 소음 하나로 봇을 꾀고, 게임에서는 MonsterVoiceMimic이 실제 목소리를 함께 튼다.
        public void MimicVoice()
        {
            _mimicUntil = Time.time + MimicSeconds;
            _ignoreNoiseUntil = Time.time + 0.2f;
            NoiseEvents.Emit(NoiseType.Voice, transform.position, Floor);
        }

        private void MoveToNextWaypoint()
        {
            _patrolPauseLeft = 0f;
            _awaitingRoom = false;

            // 방 하나를 갈 때마다 걸을지 달릴지 새로 뽑는다. 발소리만으로 순찰과 추격을 가를 수 없게 한다.
            _agent.speed =
                Random.value < _settings.PatrolRunChance
                    ? _settings.PatrolRunSpeed
                    : _settings.PatrolSpeed;
            PatrolRoomPicking?.Invoke();
            if (TryPickExitRoom(out MonsterWaypoint exitRoom))
            {
                _patrolWaypoint = exitRoom;
                PatrolChosen?.Invoke("exit", new PatrolChoice { Room = exitRoom });
                MoveTo(exitRoom.Position);
                return;
            }

            if (_roomChooser != null)
            {
                CollectPatrolRooms();
                if (_candidates.Count > 0)
                {
                    _awaitingRoom = true;
                    _awaitingRoomSince = Time.time;
                    _agent.ResetPath();
                    _roomChooser.Choose(_candidates, OnRoomChosen);
                    return;
                }
            }

            _patrolWaypoint = PickPatrolWaypoint();
            if (_patrolWaypoint != null)
            {
                PatrolChosen?.Invoke(
                    _presence != null ? "presence" : "rule",
                    new PatrolChoice { Room = _patrolWaypoint }
                );
                MoveTo(_patrolWaypoint.Position);
            }
        }

        // 탈출이 열렸으면 확률적으로 탈출구 층의 방을 고른다. 탈출구에서 걸어서 가까울수록 자주 고르고, 나머지 순찰은 평소대로.
        private bool TryPickExitRoom(out MonsterWaypoint room)
        {
            room = null;
            if (_exit == null)
            {
                _exit = FindAnyObjectByType<ElevatorEntrySequence>();
            }

            if (
                _exit == null
                || !_exit.CanDepart
                || Random.value >= _settings.ExitPatrolChanceAt(_stage)
            )
            {
                return false;
            }

            // 층 사이 경로는 끊겨 직선거리로 재므로 위층 방이 가깝게 잡힌다. 탈출구와 같은 층 방만 본다.
            Vector3 exit = _exit.transform.position;
            int exitFloor = _settings.FloorOf(exit);
            CollectPatrolRooms();
            _candidates.RemoveAll(candidate => _settings.FloorOf(candidate.Position) != exitFloor);
            if (_candidates.Count == 0)
            {
                return false;
            }

            _exitWeights.Clear();
            float totalWeight = 0f;
            foreach (MonsterWaypoint candidate in _candidates)
            {
                float weight =
                    1f / (1f + WalkLength(exit, candidate.Position) / _settings.ExitPatrolFalloff);
                _exitWeights.Add(weight);
                totalWeight += weight;
            }

            float pick = Random.value * totalWeight;
            for (int i = 0; i < _candidates.Count; i++)
            {
                pick -= _exitWeights[i];
                if (pick <= 0f)
                {
                    room = _candidates[i];
                    return true;
                }
            }

            room = _candidates[_candidates.Count - 1];
            return true;
        }

        // 고르는 사이에 소리를 듣거나 플레이어를 봐서 상태가 바뀌었으면 결과는 버린다.
        private void OnRoomChosen(PatrolChoice choice)
        {
            if (!_awaitingRoom || State != MonsterState.Patrol)
            {
                return;
            }

            _awaitingRoom = false;
            _patrolWaypoint = choice.Room;
            _ambushSeconds = choice.AmbushSeconds;
            PatrolChosen?.Invoke("learned", choice);
            if (choice.MimicVoice)
            {
                MimicVoice();
            }

            if (choice.Room != null)
            {
                MoveTo(choice.Room.Position, choice.Vent);
            }
        }

        private MonsterWaypoint PickPatrolWaypoint()
        {
            CollectPatrolRooms();
            if (_candidates.Count == 0)
            {
                return null;
            }

            if (_presence != null)
            {
                return PickByPresence();
            }

            // 최근에 소리가 난 방일수록 자주 고른다. 가중치 = 1 + 관심도.
            float totalWeight = 0f;
            foreach (MonsterWaypoint waypoint in _candidates)
            {
                totalWeight += 1f + waypoint.Interest;
            }

            float pick = Random.value * totalWeight;
            foreach (MonsterWaypoint waypoint in _candidates)
            {
                pick -= 1f + waypoint.Interest;
                if (pick <= 0f)
                {
                    return waypoint;
                }
            }

            return _candidates[_candidates.Count - 1];
        }

        // 사람이 있을 확률이 높은 방일수록 자주 고른다. 들은 소리는 모델 입력에 들어 있어 관심도를 따로 곱하지 않는다.
        private MonsterWaypoint PickByPresence()
        {
            _presenceWeights.Clear();
            float totalWeight = 0f;
            foreach (MonsterWaypoint waypoint in _candidates)
            {
                float weight = Mathf.Pow(
                    _presence.Probability(waypoint, transform.position),
                    _settings.PresenceSharpness
                );
                _presenceWeights.Add(weight);
                totalWeight += weight;
            }

            float pick = Random.value * totalWeight;
            for (int i = 0; i < _candidates.Count; i++)
            {
                pick -= _presenceWeights[i];
                if (pick <= 0f)
                {
                    return _candidates[i];
                }
            }

            return _candidates[_candidates.Count - 1];
        }

        private void CollectPatrolRooms()
        {
            _candidates.Clear();
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                if (waypoint != _patrolWaypoint && CanPatrolTo(waypoint))
                {
                    _candidates.Add(waypoint);
                }
            }
        }

        // 순찰은 계단을 쓰지 않으므로 다른 층 방은 양쪽 층에 환풍구가 있을 때만 고른다.
        private bool CanPatrolTo(MonsterWaypoint waypoint)
        {
            int floor = _settings.FloorOf(waypoint.Position);
            return floor == Floor
                || (
                    NearestVent(transform.position, Floor) != null
                    && NearestVent(waypoint.Position, floor) != null
                );
        }

        private static MonsterWaypoint NearestWaypoint(Vector3 position)
        {
            MonsterWaypoint nearest = null;
            float nearestSqr = float.MaxValue;
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                float sqr = (waypoint.Position - position).sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearest = waypoint;
                    nearestSqr = sqr;
                }
            }

            return nearest;
        }

        // 전속력 추격 중에만 줄고, 그 밖(순찰·조사·수색·지친 추격·공격 동작)에는 찬다.
        // 바닥나면 지친 속도로 쫓다가 기준만큼 차면 다시 전속력. 플레이어 110·탈진 페널티와 짝을 이루는 괴물 100·페널티 없음.
        private void UpdateChaseStamina()
        {
            bool sprinting =
                State == MonsterState.Chase
                && _siegeBooth == null
                && _eyeContactStepUntil <= 0f
                && !_chaseTired
                && _attackWindupLeft <= 0f
                && _attackPauseLeft <= 0f
                && !IsInVent;
            if (sprinting)
            {
                _chaseStamina -= _settings.ChaseStaminaDrainPerSecond * Time.deltaTime;
                if (_chaseStamina <= 0f)
                {
                    _chaseStamina = 0f;
                    _chaseTired = true;
                    _agent.speed = _settings.TiredChaseSpeed;
                }

                return;
            }

            _chaseStamina = Mathf.Min(
                _settings.ChaseStaminaAt(_stage),
                _chaseStamina + _settings.ChaseStaminaRecoveryPerSecond * Time.deltaTime
            );
            if (_chaseTired && _chaseStamina >= _settings.ChaseStaminaToResume)
            {
                _chaseTired = false;
                if (State == MonsterState.Chase && _eyeContactStepUntil <= 0f)
                {
                    _agent.speed = _settings.ChaseSpeedAt(_stage);
                }
            }
        }

        private void UpdateChase()
        {
            // 휘두르는 동안 멈춰 선다. 타격 순간에 범위 밖이면 헛치고, 안이면 맞는다.
            if (_attackWindupLeft > 0f)
            {
                if (_deathMouth != null && _chased != null && _chased.IsAlive)
                {
                    FaceTowards(_chased.Position, _agent.angularSpeed);
                }
                _attackWindupLeft -= Time.deltaTime;
                if (_attackWindupLeft > 0f)
                {
                    // 목은 몸이 보는 쪽으로 뻗는다. 뻗는 동안 대상을 향해 돈다(대상이 죽으면 점프스케어가 이 방향에서 이어진다).
                    if (_lunging && _chased != null)
                    {
                        FaceTowards(_chased.Position);
                    }

                    return;
                }

                // 뻗은 목은 타격 순간에도 대상이 가려지지 않고 보여야 닿는다.
                if (
                    _chased != null
                    && _chased.IsAlive
                    && IsWithin(
                        _chased,
                        _lunging ? _settings.LungeHitRange : _settings.AttackHitRange
                    )
                    && !IsShutIn(_chased)
                    && (!_lunging || _vision.Visible == _chased)
                )
                {
                    PrepareExecution(_chased);
                    _chased.ReceiveAttack();
                    _memory.Hit(_chased);
                    TargetHit?.Invoke();
                    if (!_chased.IsAlive)
                    {
                        TargetKilled?.Invoke();
                    }
                }

                _attackPauseLeft = _lunging ? _settings.LungeRecovery : _settings.AttackRecovery;
            }

            // 휘두른 뒤 잠깐 멈춰 플레이어가 도망칠 틈을 준다. 없으면 붙은 채로 바로 두 번째 타격이 들어간다.
            if (_attackPauseLeft > 0f)
            {
                _attackPauseLeft -= Time.deltaTime;
                if (_attackPauseLeft > 0f)
                {
                    if (
                        _deathMouth != null
                        && _chased != null
                        && _chased.IsAlive
                        && IsWithin(_chased, _settings.AttackHitRange)
                    )
                    {
                        FaceTowards(_chased.Position);
                    }
                    return;
                }

                _agent.isStopped = false;
                _lunging = false;
            }

            if (UpdateBoothSiege())
            {
                return;
            }

            if (_chased == null || !_chased.IsAlive)
            {
                _focus = LeadLastSeen();
                EnterSweep(MonsterState.Search, _settings.SearchSpeed);
                return;
            }

            // 눈앞에서 숨는 곳에 들어간 플레이어는 문이 아직 열려 있어도 어디 있는지 안다.
            // 옆벽에 가려 문 닫기 전에 시야가 끊겨도 추격을 놓지 않아야 문이 닫히면 포위로 이어진다.
            if (HidesNearLastSeen(_chased))
            {
                _lastSeenTime = Time.time;
                _focus = _chased.Position;
            }

            if (Time.time - _lastSeenTime > _settings.ChaseMemory)
            {
                _lostTarget = _chased;
                // 이번에 놓친 것은 기억에 넣기 전에 본다. 처음 한 번은 통하고 두 번째부터 대응한다.
                bool stairRunner = _memory.Of(_chased).EscapedOtherFloor > 0;
                bool onStairs = Mathf.Abs(_lastSeenVelocity.y) > StairClimbSpeed;
                _memory.Escaped(
                    _chased,
                    _lastSeenPosition,
                    onStairs || _settings.FloorOf(_lastSeenPosition) != _chaseStartFloor
                );
                _focus = LeadLastSeen();
                EnterSweep(MonsterState.Search, _settings.SearchSpeed);
                PlanHideoutChecks();
                if (stairRunner && onStairs)
                {
                    HeadToNextFloor(_lastSeenVelocity.y > 0f ? 1 : -1);
                }

                return;
            }

            // SpiderCrab이 벽·천장에서 내려오는 동안은 공격·목 뻗기를 시작하지 않고 쫓기만 한다(S15P31E107-582).
            bool attackHeld = AttackHold != null && AttackHold();
            bool lunge = !attackHeld && CanLunge(_chased);
            // 서서 보기 시작했으면 그 사이 잠깐 시야가 끊겨도 끝까지 서 있는다.
            if ((lunge || _holdingLunge) && Time.time < _lungeHoldUntil)
            {
                _holdingLunge = true;
                _agent.isStopped = true;
                FaceTowards(_chased.Position);
                return;
            }

            // 서서 보는 사이 대상이 목이 닿지 않는 곳으로 갔으면 다시 쫓는다.
            if (_holdingLunge)
            {
                _holdingLunge = false;
                _agent.isStopped = false;
            }

            if (
                lunge
                || (!attackHeld && IsWithin(_chased, _settings.AttackRange) && !IsShutIn(_chased))
            )
            {
                EndEyeContact();
                _agent.isStopped = true;
                if (_deathMouth != null)
                {
                    FaceTowards(_chased.Position, _agent.angularSpeed);
                    Vector3 toTarget = Vector3.ProjectOnPlane(
                        _chased.Position - transform.position,
                        Vector3.up
                    );
                    if (Vector3.Angle(transform.forward, toTarget) > 12f)
                    {
                        return;
                    }
                }

                _lunging = lunge;
                if (lunge)
                {
                    LungeStarted?.Invoke(_chased);
                }

                AttackStarted?.Invoke();
                _attackWindupLeft = lunge ? _settings.LungeWindup : _settings.AttackWindup;
                return;
            }

            UpdateEyeContactStep();
            // 공격 거리에서 멈춘 채(BigEyes 12도 조준 대기 포함) 대상이 거리 밖으로 나가면 위 공격 분기를 거치지 않고 여기로 온다.
            _agent.isStopped = false;

            // 보이는 동안은 플레이어 위치, 놓친 뒤에는 마지막으로 보거나 들은 지점으로 간다.
            if (
                Time.time >= _nextChaseRepathTime
                || (_focus - _chaseDestination).sqrMagnitude
                    > ChaseRepathDistance * ChaseRepathDistance
            )
            {
                _chaseDestination = _focus;
                _nextChaseRepathTime = Time.time + ChaseRepathInterval;
                _agent.SetDestination(_focus);
            }
        }

        // 쫓던 플레이어가 문을 닫은 부스 안에 있으면 문 앞에 서서 응시하며 기다렸다가 문을 연다.
        // 유리·문에 시야가 막혀도 들어가는 것을 쫓아왔으므로 계속 노리고, 문이 열리면 평소 추격(공격)으로 돌아간다.
        private bool UpdateBoothSiege()
        {
            if (_openingCabinet != null)
            {
                bool stillInside =
                    _cabinetVictim != null
                    && _chased == _cabinetVictim
                    && _cabinetVictim.IsAlive
                    && _openingCabinet.IsOpen
                    && _openingCabinet.IsInside(_cabinetVictim.Position);
                if (stillInside && !_openingCabinet.HasClearDoorway)
                {
                    _boothDoorLeft -= Time.deltaTime;
                    if (_boothDoorLeft > 0f)
                    {
                        return true;
                    }
                }

                HidingCabinet openedCabinet = _openingCabinet;
                bool cabinetCaught = stillInside && openedCabinet.HasClearDoorway;
                EndBoothSiege();
                if (cabinetCaught)
                {
                    KillCaught(openedCabinet);
                }
                return cabinetCaught;
            }

            // 문 여는 동작 중에는 문이 열린 뒤에도 동작이 끝날 때까지 서 있는다.
            if (_boothDoorLeft > 0f)
            {
                _boothDoorLeft -= Time.deltaTime;
                if (
                    !_boothDoorOpened
                    && _settings.BoothDoorMotion - _boothDoorLeft >= _settings.BoothDoorPull
                )
                {
                    _boothDoorOpened = true;
                    // 여는 순간 드럼통은 사람을 밖으로 내보내므로 열기 전에 안에 있었는지 본다.
                    IHidingSpot caught =
                        _chased != null && _chased.IsAlive ? HidingSpots.Holding(_chased) : null;
                    _siegeOpen();
                    _waitedBooth = _siegeBooth;
                    if (_deathMouth != null && caught is HidingCabinet cabinet)
                    {
                        _openingCabinet = cabinet;
                        _cabinetVictim = _chased;
                        return true;
                    }
                    if (caught != null)
                    {
                        KillCaught(caught);
                    }
                }

                if (_boothDoorLeft > 0f)
                {
                    return true;
                }

                EndBoothSiege();
                return false;
            }

            Transform booth = ClosedBoothHolding(_chased, out System.Action open);
            if (booth == null)
            {
                EndBoothSiege();
                return false;
            }

            if (booth != _siegeBooth)
            {
                EndEyeContact();
                _hideoutPeek?.Hide();
                _siegeBooth = booth;
                _siegeOpen = open;
                _siegeStand = BoothStandPoint(booth);
                _siegePassStart = null;
                _siegePassing = false;
                // 포위가 잠깐 풀렸다 같은 곳에 다시 붙으면 남은 시간을 이어 센다.
                if (booth != _stareBooth)
                {
                    _memory.Hid(_chased, HideoutKind(booth));
                    _stareBooth = booth;
                    float stareSeconds =
                        _hideoutPeek != null && BigEyesHideoutPeek.Supports(booth)
                            ? BigEyesHideoutPeek.Duration
                            : _settings.BoothStareSeconds;
                    _boothStareLeft = booth == _waitedBooth ? 0f : stareSeconds;
                    if (
                        _boothStareLeft > 0f
                        && _hideoutPeek != null
                        && BigEyesHideoutPeek.Supports(booth)
                    )
                    {
                        _siegePassStart = FindHideoutPassStart(booth);
                        _siegePassing = _siegePassStart.HasValue;
                    }
                }
            }

            _lastSeenTime = Time.time;
            _focus = _chased.Position;
            if (_siegePassing && UpdateHideoutPass(booth))
            {
                return true;
            }

            Vector3 toStand = _siegeStand - transform.position;
            toStand.y = 0f;
            if (toStand.sqrMagnitude > BoothStandTolerance * BoothStandTolerance)
            {
                _hideoutPeek?.Hide();
                _agent.isStopped = false;
                _agent.SetDestination(_siegeStand);
                return true;
            }

            _agent.isStopped = true;
            FaceTowards(booth.position);
            if (_boothStareLeft > 0f)
            {
                if (_hideoutPeek != null && BigEyesHideoutPeek.Supports(booth))
                {
                    _hideoutPeek.Show(booth, _chased, _boothStareLeft);
                }

                _boothStareLeft -= Time.deltaTime;
                return true;
            }

            _hideoutPeek?.Hide();
            _boothDoorLeft = _settings.BoothDoorMotion;
            _boothDoorOpened = false;
            BoothDoorOpening?.Invoke();
            return true;
        }

        // 캐비닛·드럼통에 숨었다가 문이 열린 사람은 남은 체력과 상관없이 죽는다.
        // 열린 문을 바로 다시 닫으며 끝없이 버티지 못하게 한다. 전화부스는 해당하지 않는다.
        private void KillCaught(IHidingSpot hideout)
        {
            PrepareExecution(_chased, hideout);
            for (int i = 0; i < CaughtKillHits && _chased.IsAlive; i++)
            {
                _chased.ReceiveAttack();
            }

            _memory.Hit(_chased);
            TargetHit?.Invoke();
            if (!_chased.IsAlive)
            {
                TargetKilled?.Invoke();
            }
        }

        // 계단으로 층을 바꿔 달아나는 버릇이 있는 사람을 계단에서 놓치면, 놓친 자리 주변을 뒤지지 않고
        // 그 사람이 향하던 층으로 바로 가서 수색한다(S15P31E107-577). 걸어가는 길과 환풍구 길 중 짧은 쪽을 쓴다.
        private void HeadToNextFloor(int floorStep)
        {
            int floor = _settings.FloorOf(_lastSeenPosition) + floorStep;
            MonsterWaypoint ahead = null;
            float nearest = float.MaxValue;
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                if (_settings.FloorOf(waypoint.Position) != floor)
                {
                    continue;
                }

                Vector3 offset = waypoint.Position - _lastSeenPosition;
                offset.y = 0f;
                if (offset.sqrMagnitude < nearest)
                {
                    nearest = offset.sqrMagnitude;
                    ahead = waypoint;
                }
            }

            if (ahead == null)
            {
                return;
            }

            _hideoutChecks.Clear();
            _focus = ahead.Position;
            float walk = WalkLength(_focus);
            float vent = VentRouteLength(_focus);
            if (vent >= 0f && (walk < 0f || vent < walk))
            {
                MoveTo(_focus, VentPreference.Vent);
            }
            else
            {
                _agent.SetDestination(_focus);
            }
        }

        // 걸어서 가는 길이. 길이 끊겨 있으면 -1.
        private float WalkLength(Vector3 destination)
        {
            var path = new NavMeshPath();
            if (
                !NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete
            )
            {
                return -1f;
            }

            float length = 0f;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return length;
        }

        // 놓친 사람이 숨는 버릇이 있으면 마지막 목격 지점 근처 숨는 곳을 확인할 차례에 넣는다.
        // 전에 눈앞에서 쓴 종류를 먼저, 그다음 가까운 순이다. 버릇이 없는 사람은 평소처럼 수색한다.
        private void PlanHideoutChecks()
        {
            if (_lostTarget == null || !_memory.Of(_lostTarget).IsHider)
            {
                return;
            }

            if (HideoutsNear(_lastSeenPosition, _hideoutChecks) == 0)
            {
                return;
            }

            MonsterPlayerMemory.Hideout? preferred = _memory.Of(_lostTarget).PreferredHideout;
            Vector3 origin = _lastSeenPosition;
            _hideoutChecks.Sort(
                (a, b) =>
                {
                    bool first = preferred.HasValue && HideoutKind(a) == preferred.Value;
                    bool second = preferred.HasValue && HideoutKind(b) == preferred.Value;
                    if (first != second)
                    {
                        return first ? -1 : 1;
                    }

                    return (a.position - origin).sqrMagnitude.CompareTo(
                        (b.position - origin).sqrMagnitude
                    );
                }
            );
            if (_hideoutChecks.Count > _settings.HideoutCheckCount)
            {
                _hideoutChecks.RemoveRange(
                    _settings.HideoutCheckCount,
                    _hideoutChecks.Count - _settings.HideoutCheckCount
                );
            }

            _checkStarted = false;
        }

        // 같은 층, 확인 반경 안의 숨는 곳(캐비닛·드럼통) 수. found가 있으면 거기에 담는다.
        // 전화부스는 유리라 안이 보여 숨는 곳으로 치지 않는다.
        private int HideoutsNear(Vector3 position, List<Transform> found)
        {
            found?.Clear();
            int count = 0;
            int floor = _settings.FloorOf(position);
            float limit = _settings.HideoutCheckRadius * _settings.HideoutCheckRadius;
            foreach (IHidingSpot spot in HidingSpots.All)
            {
                if (IsHideoutNear(spot.Root, position, floor, limit))
                {
                    count++;
                    found?.Add(spot.Root);
                }
            }

            return count;
        }

        private bool IsHideoutNear(Transform hideout, Vector3 position, int floor, float limit)
        {
            Vector3 offset = hideout.position - position;
            offset.y = 0f;
            return offset.sqrMagnitude <= limit && _settings.FloorOf(hideout.position) == floor;
        }

        // 차례의 숨는 곳 앞으로 가서 잠깐 살핀다. 안에 사람이 있으면 그 사람을 쫓아 문 앞 포위로 넘어가고,
        // 비어 있으면 닫힌 문을 열어 본 뒤 다음 곳으로 간다. 다 보면 평소 수색으로 돌아간다.
        private bool UpdateHideoutChecks()
        {
            if (_hideoutChecks.Count == 0)
            {
                return false;
            }

            Transform hideout = _hideoutChecks[0];
            if (hideout == null)
            {
                NextHideoutCheck();
                return true;
            }

            if (!_checkStarted)
            {
                _checkStarted = true;
                _checkStand = BoothStandPoint(hideout);
                _checkWaitLeft = _settings.HideoutCheckSeconds;
                _checkTimeLeft = _settings.HideoutCheckTimeout;
                _agent.isStopped = false;
                _agent.SetDestination(_checkStand);
            }

            Vector3 toStand = _checkStand - transform.position;
            toStand.y = 0f;
            if (toStand.sqrMagnitude > BoothStandTolerance * BoothStandTolerance)
            {
                _checkTimeLeft -= Time.deltaTime;
                if (_checkTimeLeft <= 0f)
                {
                    NextHideoutCheck();
                }

                return true;
            }

            _agent.isStopped = true;
            FaceTowards(hideout.position);
            _checkWaitLeft -= Time.deltaTime;
            if (_checkWaitLeft > 0f)
            {
                return true;
            }

            _agent.isStopped = false;
            MonsterTarget hider = HiderIn(hideout);
            if (hider == null)
            {
                OpenEmptyHideout(hideout);
                NextHideoutCheck();
                return true;
            }

            _hideoutChecks.Clear();
            _chased = hider;
            _lostTarget = null;
            _lastSeenTime = Time.time;
            _focus = hideout.position;
            _waitedBooth = null;
            _stareBooth = null;
            BeginChase();
            return true;
        }

        private void NextHideoutCheck()
        {
            _hideoutChecks.RemoveAt(0);
            _checkStarted = false;
            _agent.isStopped = false;
            if (_hideoutChecks.Count > 0)
            {
                return;
            }

            if (_reachedFocus)
            {
                WanderAround(_focus, _settings.SearchRadius);
            }
            else
            {
                _agent.SetDestination(_focus);
            }
        }

        private static MonsterTarget HiderIn(Transform hideout)
        {
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (
                    target.IsAlive
                    && HideoutHolding(target, out bool isOpen, out _) == hideout
                    && !isOpen
                )
                {
                    return target;
                }
            }

            return null;
        }

        // 빈 캐비닛은 문이 닫혀 있으면 열어 본다. 빈 드럼통은 이미 뚜껑이 열려 있어 그대로 둔다.
        private static void OpenEmptyHideout(Transform hideout)
        {
            foreach (IHidingSpot spot in HidingSpots.All)
            {
                if (spot.Root == hideout)
                {
                    if (!spot.IsOpen)
                    {
                        spot.OpenByMonster();
                    }

                    return;
                }
            }
        }

        private static MonsterPlayerMemory.Hideout HideoutKind(Transform hideout)
        {
            if (hideout.GetComponent<HidingBarrel>() != null)
            {
                return MonsterPlayerMemory.Hideout.Barrel;
            }

            return hideout.GetComponent<TelephoneBooth>() != null
                ? MonsterPlayerMemory.Hideout.Booth
                : MonsterPlayerMemory.Hideout.Cabinet;
        }

        private void PrepareExecution(MonsterTarget target, IHidingSpot hideout = null)
        {
            if (
                _deathMouth == null
                || !target.TryGetComponent(out PlayerHealth health)
                || (hideout == null && health.Hits + 1 < health.MaxHits)
                || !TryGetComponent(out NetworkObject monster)
                || !monster.IsSpawned
                || !monster.NetworkManager.IsServer
            )
            {
                return;
            }

            _executionStepStart = transform.position;
            _executionStepEnd = _executionStepStart;
            if (hideout is HidingCabinet)
            {
                Vector3 retreat = _executionStepStart + hideout.Root.forward * .48f;
                if (
                    NavMesh.SamplePosition(retreat, out var floor, .25f, NavMesh.AllAreas)
                    && !_agent.Raycast(floor.position, out _)
                )
                {
                    _executionStepEnd = floor.position;
                }
            }

            BigEyesExecution execution = BigEyesExecution.Start(
                monster,
                target.Position,
                hideout,
                _executionStepEnd
            );
            health.BeginBigEyesExecution(execution);
            _executionFacingPoint = hideout != null ? execution.BitePosition : (Vector3?)null;
            _executionStartsAt = Time.time;
            _executionEndsAt = _executionStartsAt + execution.EndTime;
            _agent.isStopped = true;
            _hideoutPeek?.Hide();
        }

        private void EndBoothSiege()
        {
            if (_siegeBooth == null)
            {
                return;
            }

            _hideoutPeek?.Hide();
            _siegeBooth = null;
            _siegeOpen = null;
            _boothDoorLeft = 0f;
            _siegePassStart = null;
            _siegePassing = false;
            _openingCabinet = null;
            _cabinetVictim = null;
            _agent.isStopped = false;
            if (_hideoutPeek != null && State == MonsterState.Chase)
            {
                _agent.speed = _chaseTired
                    ? _settings.TiredChaseSpeed
                    : _settings.ChaseSpeedAt(_stage);
            }
        }

        private Vector3? FindHideoutPassStart(Transform booth)
        {
            if (booth.TryGetComponent<HidingBarrel>(out _))
            {
                // The inflated rim obstacle can split the front edge of the NavMesh.
                Vector3 front = _siegeStand + booth.forward * .38f;
                Vector3? start = FindHideoutPassStart(booth, front, BarrelPassPastCenter);
                if (!start.HasValue)
                {
                    start = FindHideoutPassStart(booth, _siegeStand, BarrelPassPastCenter);
                }
                if (start.HasValue)
                {
                    return start;
                }
            }

            return FindHideoutPassStart(booth, _siegeStand, 0f);
        }

        private Vector3? FindHideoutPassStart(Transform booth, Vector3 front, float passPastCenter)
        {
            float side = Vector3.Dot(transform.position - _siegeStand, booth.right) < 0f ? -1f : 1f;
            var path = new NavMeshPath();
            for (int attempt = 0; attempt < 2; attempt++, side = -side)
            {
                Vector3 start = front + booth.right * (1.55f * side);
                Vector3 stop = front - booth.right * (passPastCenter * side);
                if (
                    NavMesh.SamplePosition(start, out var hit, .32f, _agent.areaMask)
                    && NavMesh.SamplePosition(stop, out var end, .18f, _agent.areaMask)
                    && !NavMesh.Raycast(hit.position, end.position, out _, _agent.areaMask)
                    && _agent.CalculatePath(hit.position, path)
                    && path.status == NavMeshPathStatus.PathComplete
                )
                {
                    _siegeStand = end.position;
                    return hit.position;
                }
            }

            return null;
        }

        private bool UpdateHideoutPass(Transform booth)
        {
            Vector3 goal = _siegePassStart ?? _siegeStand;
            Vector3 offset = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up);
            if (_siegePassStart.HasValue && offset.sqrMagnitude < .22f * .22f)
            {
                _siegePassStart = null;
                goal = _siegeStand;
                offset = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up);
                if (booth.TryGetComponent<HidingBarrel>(out _))
                {
                    _hideoutPeek.BeginBarrelPass(booth);
                }
            }

            if (offset.sqrMagnitude > .16f * .16f)
            {
                _agent.isStopped = false;
                float chaseSpeed = _chaseTired
                    ? _settings.TiredChaseSpeed
                    : _settings.ChaseSpeedAt(_stage);
                _agent.speed =
                    offset.sqrMagnitude < 4f || !_siegePassStart.HasValue
                        ? Mathf.Min(chaseSpeed, _settings.PatrolSpeed)
                        : chaseSpeed;
                bool destinationChanged = (_agent.destination - goal).sqrMagnitude > .04f;
                bool routeFailed = destinationChanged
                    ? !_agent.SetDestination(goal)
                    : !_agent.pathPending && _agent.pathStatus != NavMeshPathStatus.PathComplete;
                if (routeFailed)
                {
                    _hideoutPeek.Hide();
                    _siegePassStart = null;
                    _siegePassing = false;
                    _agent.speed = chaseSpeed;
                    return false;
                }

                return true;
            }

            _agent.isStopped = true;
            _agent.ResetPath();
            FaceTowards(booth.position);
            Vector3 toDoor = Vector3.ProjectOnPlane(
                booth.position - transform.position,
                Vector3.up
            );
            _siegePassing = Vector3.Angle(transform.forward, toDoor) > 7f;
            return _siegePassing;
        }

        // 마지막으로 보거나 들은 지점이 부스·캐비닛 근처일 때만 숨은 것을 안다. 멀리서 들어간 곳까지 꿰뚫어 보지 않는다.
        // 찾으면 그 곳의 Transform(앞이 문 쪽)과 문 여는 동작을 돌려준다.
        private Transform ClosedBoothHolding(MonsterTarget target, out System.Action open)
        {
            open = null;
            if (target == null || !target.IsAlive)
            {
                return null;
            }

            Transform hideout = HideoutHolding(target, out bool isOpen, out System.Action openDoor);
            if (hideout == null || isOpen || !Remembers(hideout.position))
            {
                return null;
            }

            open = openDoor;
            return hideout;
        }

        // 대상이 들어가 있는 숨는 곳(캐비닛·드럼통은 HidingSpots, 전화부스는 따로). 앞이 문 쪽인 Transform과 문 상태·여는 동작.
        private static Transform HideoutHolding(
            MonsterTarget target,
            out bool isOpen,
            out System.Action open
        )
        {
            isOpen = true;
            open = null;
            IHidingSpot spot = HidingSpots.Holding(target);
            if (spot != null)
            {
                isOpen = spot.IsOpen;
                open = spot.OpenByMonster;
                return spot.Root;
            }

            foreach (TelephoneBooth booth in TelephoneBooth.All)
            {
                if (!booth.IsInside(target.Position))
                {
                    continue;
                }

                TelephoneBoothDoor door = booth.GetComponentInChildren<TelephoneBoothDoor>();
                if (door == null)
                {
                    return null;
                }

                isOpen = door.IsOpen;
                open = door.OpenByMonster;
                return booth.transform;
            }

            return null;
        }

        // 닫힌 캐비닛·부스 안은 문을 열기 전에는 닿지 않는다. 문 앞에 선 채 관심이 다른 소리로 옮겨 가도 문 너머로 때리지 않게 한다.
        private static bool IsShutIn(MonsterTarget target)
        {
            return HideoutHolding(target, out bool isOpen, out _) != null && !isOpen;
        }

        // 마지막 목격 지점 근처 숨는 곳에 들어가 있는가. 문이 열려 있어도 참이다.
        private bool HidesNearLastSeen(MonsterTarget target)
        {
            if (target == null || !target.IsAlive)
            {
                return false;
            }

            Transform hideout = HideoutHolding(target, out _, out _);
            return hideout != null && Remembers(hideout.position);
        }

        // 마지막으로 본 지점이나 보고 들은 지점(_focus)이 숨는 곳 가까이면 그곳에 숨은 것을 안다.
        // 소리는 거리 오차가 붙어 _focus가 튈 수 있어 직접 본 위치도 같이 본다.
        private bool Remembers(Vector3 hideout)
        {
            float limit = BoothMemoryDistance * BoothMemoryDistance;
            return (_focus - hideout).sqrMagnitude <= limit
                || (_lastSeenPosition - hideout).sqrMagnitude <= limit;
        }

        private Vector3 BoothStandPoint(Transform booth)
        {
            Vector3 front = booth.position + booth.forward * _settings.BoothStandDistance;
            return NavMesh.SamplePosition(
                front,
                out NavMeshHit hit,
                LeadSampleDistance,
                NavMesh.AllAreas
            )
                ? hit.position
                : front;
        }

        private void FaceTowards(Vector3 point, float degreesPerSecond = 0f)
        {
            Vector3 toPoint = point - transform.position;
            toPoint.y = 0f;
            if (toPoint.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(toPoint),
                    (degreesPerSecond > 0f ? degreesPerSecond : _settings.StareTurnSpeed)
                        * Time.deltaTime
                );
            }
        }

        // 놓친 플레이어가 달리던 방향으로 앞선 지점부터 찾는다. 서 있었거나 그 지점이 걸을 수 없으면 마지막 목격 위치.
        private Vector3 LeadLastSeen()
        {
            Vector3 velocity = _lastSeenVelocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < MinLeadSpeed * MinLeadSpeed)
            {
                return _focus;
            }

            Vector3 lead = _focus + velocity.normalized * _settings.SearchLeadDistance;
            return NavMesh.SamplePosition(
                lead,
                out NavMeshHit hit,
                LeadSampleDistance,
                NavMesh.AllAreas
            )
                ? hit.position
                : _focus;
        }

        // 일반 공격 거리 밖에서 가려지지 않고 보이는 대상에게만 목을 뻗는다. 일반 공격 거리 안은 다른 괴물과 같은 공격이다.
        private bool CanLunge(MonsterTarget target)
        {
            return _canLunge
                && !IsWithin(target, _settings.AttackRange)
                && IsWithin(target, _settings.LungeRange)
                && !IsShutIn(target)
                && _vision.Visible == target;
        }

        private bool IsWithin(MonsterTarget target, float range)
        {
            Vector3 offset = target.Position - transform.position;
            offset.y = 0f;
            return _settings.FloorOf(target.Position) == Floor
                && offset.sqrMagnitude <= range * range;
        }

        private void EnterSweep(MonsterState state, float speed)
        {
            MarkChaseEnded();
            _hideoutChecks.Clear();
            _awaitingRoom = false;
            State = state;
            _agent.speed = speed;
            _chased = null;
            _reachedFocus = false;
            // 숨은 곳 앞에 멈춰 확인하던 중 소리를 듣고 넘어오면 확인 목록만 비워지고 멈춤이 남는다.
            _agent.isStopped = false;
            if (state == MonsterState.Investigate)
            {
                _sweepTimeLeft = _settings.InvestigateDuration;
                MoveTo(_focus);
            }
            else
            {
                _sweepTimeLeft = _settings.SearchDurationAt(_stage);
                _ventTravel = VentTravel.None;
                _agent.SetDestination(_focus);
            }
        }

        // 목표 위치에 도착한 뒤부터 정해진 시간 동안 주변을 돌아다닌다.
        private void UpdateSweep(float radius)
        {
            if (!_reachedFocus)
            {
                if (HasArrived())
                {
                    _reachedFocus = true;
                    ForgetRoom(NearestWaypoint(_focus));
                    WanderAround(_focus, radius);
                }

                return;
            }

            _sweepTimeLeft -= Time.deltaTime;
            if (_sweepTimeLeft <= 0f)
            {
                // 숨는 곳이 가까운 자리에서 놓치고 끝내 못 찾았으면, 안 보이는 데서 숨은 것으로 기억한다.
                if (
                    State == MonsterState.Search
                    && _lostTarget != null
                    && _lostTarget.IsAlive
                    && HideoutsNear(_lastSeenPosition, null) > 0
                )
                {
                    _memory.Vanished(_lostTarget);
                }

                EnterPatrol();
                return;
            }

            if (HasArrived())
            {
                WanderAround(_focus, radius);
            }
        }

        private void WanderAround(Vector3 center, float radius)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 point = center + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, radius, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        // 목적지가 다른 층이면 가까운 환풍구로 들어가 목적지와 가까운 환풍구로 나온 뒤 이어서 간다.
        private void MoveTo(Vector3 destination)
        {
            MoveTo(destination, VentPreference.Rule);
        }

        // 규칙: 다른 층이고 양쪽 층에 환풍구가 있으면 환풍구로 간다. 학습 결정은 걷기·환풍구를 직접 고를 수 있다.
        private void MoveTo(Vector3 destination, VentPreference preference)
        {
            _ventTravel = VentTravel.None;
            int targetFloor = _settings.FloorOf(destination);
            if (targetFloor != Floor && preference != VentPreference.Walk)
            {
                MonsterVent entry = NearestVent(transform.position, Floor);
                MonsterVent exit = NearestVent(destination, targetFloor);
                if (entry != null && exit != null)
                {
                    _ventTravel = VentTravel.WalkingToVent;
                    _entryVent = entry;
                    _exitVent = exit;
                    _afterVent = destination;
                    _agent.SetDestination(entry.Position);
                    return;
                }
            }

            _agent.SetDestination(destination);
        }

        // 환풍구로 갈 때의 길이: 입구까지 + 출구에서 목적지까지 + 통과 시간만큼의 거리. 환풍구 경로가 없으면 -1.
        // 통과 시간은 이번 순찰 구간의 속도로 환산한다. 달리는 구간에서는 관 안 6초가 그만큼 더 큰 손해다.
        public float VentRouteLength(Vector3 destination)
        {
            int targetFloor = _settings.FloorOf(destination);
            if (targetFloor == Floor)
            {
                return -1f;
            }

            MonsterVent entry = NearestVent(transform.position, Floor);
            MonsterVent exit = NearestVent(destination, targetFloor);
            if (entry == null || exit == null)
            {
                return -1f;
            }

            return WalkLength(transform.position, entry.Position)
                + WalkLength(exit.Position, destination)
                + _settings.VentTravelTime * _agent.speed;
        }

        // NavMesh 경로 길이. 끊겨 있으면 직선거리.
        private static float WalkLength(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (
                !NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete
            )
            {
                return Vector3.Distance(from, to);
            }

            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++)
            {
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }

            return length;
        }

        private void UpdateVentTravel()
        {
            if (_ventTravel == VentTravel.WalkingToVent)
            {
                // 길이 막혀 입구 앞까지 못 갔는데 막힌 길 끝을 도착으로 치면, 문 닫힌 엘리베이터 칸에서 먼 환풍구로 순간 이동한다.
                // 입구에 닿지 못했으면 환풍구 이동을 접는다. 갇혔으면 EscapeIfTrapped가 엘리베이터를 부른다.
                if (HasArrived() && !IsAtVent(_entryVent))
                {
                    _ventTravel = VentTravel.None;
                    return;
                }

                if (HasArrived())
                {
                    _ventTravel = VentTravel.Inside;
                    _ventTimeLeft = _settings.VentTravelTime;
                    _agent.enabled = false;
                    SetVisible(false);
                    _entryVent.PlayMonsterPassing();
                    VentEntered?.Invoke(_entryVent);
                }

                return;
            }

            _ventTimeLeft -= Time.deltaTime;
            if (_ventTimeLeft > 0f)
            {
                return;
            }

            _ventTravel = VentTravel.None;
            transform.position = _exitVent.Position;
            _agent.enabled = true;
            _agent.Warp(_exitVent.Position);
            SetVisible(true);
            _exitVent.PlayMonsterPassing();
            VentExited?.Invoke(_exitVent);
            _agent.SetDestination(_afterVent);
        }

        // 괴물은 엘리베이터를 타지 못한다. 플레이어가 타고 떠나 문이 닫히면 그 층 빈 칸이 길에서 잘려 갇힌다.
        // 어느 환풍구로도 걸어갈 수 없는 상태가 이어지면 갇힌 것으로 본다. 환풍구는 방 밖(막힌 문 자리)에만 있으므로,
        // 평소처럼 길이 이어져 있으면 하나는 늘 닿는다.
        // 엘리베이터 칸 안이면 칸 안 버튼을 누른 것처럼 엘리베이터를 그 층으로 불러 문이 열리면 걸어 나온다.
        // 그 밖의 곳에 갇혔으면 가장 가까운 환풍구로 들어가 그 환풍구로 나온다.
        private bool EscapeIfTrapped()
        {
            if (_agent.pathStatus == NavMeshPathStatus.PathComplete)
            {
                _trappedSince = -1f;
                return false;
            }

            if (Time.time < _nextTrappedCheck)
            {
                return false;
            }

            _nextTrappedCheck = Time.time + TrappedCheckInterval;
            if (CanWalkToAnyVent())
            {
                _trappedSince = -1f;
                return false;
            }

            if (_trappedSince < 0f)
            {
                _trappedSince = Time.time;
                return false;
            }

            if (Time.time - _trappedSince < TrappedEscapeSeconds)
            {
                return false;
            }

            // 칸이 오는 동안은 다시 부르지 않고 하던 일을 하며 기다린다. 문이 열리면 길이 이어져 갇힘이 풀린다.
            if (FindClosedCabin(out ElevatorShaft shaft, out int cabinFloor))
            {
                if (!shaft.IsMoving)
                {
                    Debug.Log(
                        $"[MonsterBrain] 엘리베이터 칸에 갇혀 {cabinFloor + 1}층으로 엘리베이터를 부릅니다."
                    );
                    CallElevator(shaft, cabinFloor);
                }

                return false;
            }

            MonsterVent vent =
                NearestVent(transform.position, Floor) ?? NearestVent(transform.position);
            if (vent == null)
            {
                return false;
            }

            _trappedSince = -1f;
            Debug.Log(
                $"[MonsterBrain] 갇혀서 환풍구로 빠져나옵니다: {transform.position:F1} → {vent.Position:F1}"
            );
            _entryVent = vent;
            _exitVent = vent;
            _afterVent = vent.Position;
            _ventTravel = VentTravel.Inside;
            _ventTimeLeft = _settings.VentTravelTime;
            _agent.enabled = false;
            SetVisible(false);
            vent.PlayMonsterPassing();
            VentEntered?.Invoke(vent);
            return true;
        }

        private bool IsAtVent(MonsterVent vent)
        {
            Vector3 offset = vent.Position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= VentEntryReach * VentEntryReach
                && _settings.FloorOf(vent.Position) == Floor;
        }

        // 괴물이 서 있는 층 이동 엘리베이터 칸 중 문이 닫힌 곳. 칸은 층마다 따로 있고 사람이 탄 칸만 순간 이동한다.
        private bool FindClosedCabin(out ElevatorShaft shaft, out int floor)
        {
            foreach (
                ElevatorShaft candidate in FindObjectsByType<ElevatorShaft>(
                    FindObjectsSortMode.None
                )
            )
            {
                for (int stop = 0; stop < candidate.FloorCount; stop++)
                {
                    Vector3 offset = candidate.BoardingCenter(stop) - transform.position;
                    if (
                        Mathf.Abs(offset.y) < CabinHeightReach
                        && new Vector2(offset.x, offset.z).sqrMagnitude < CabinReach * CabinReach
                        && !candidate.IsDoorOpen(stop)
                    )
                    {
                        shaft = candidate;
                        floor = stop;
                        return true;
                    }
                }
            }

            shaft = null;
            floor = -1;
            return false;
        }

        // 멀티에서는 모든 피어가 같은 순서로 엘리베이터를 움직이도록 서버가 ElevatorSync로 보낸다.
        private static void CallElevator(ElevatorShaft shaft, int floor)
        {
            if (ElevatorSync.Instance != null)
            {
                ElevatorSync.Instance.RequestFloorForMonster(shaft, floor);
                return;
            }

            shaft.RequestFloor(floor);
        }

        private bool CanWalkToAnyVent()
        {
            var path = new NavMeshPath();
            foreach (MonsterVent vent in MonsterVent.Active)
            {
                if (
                    NavMesh.CalculatePath(transform.position, vent.Position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete
                )
                {
                    return true;
                }
            }

            // 환풍구가 없는 맵(백룸 등)에서는 빠져나올 곳이 없으니 갇힌 것으로 보지 않는다.
            return MonsterVent.Active.Count == 0;
        }

        // 층을 가리지 않는 가장 가까운 환풍구. 갇힌 층에 환풍구가 없을 때 쓴다.
        private static MonsterVent NearestVent(Vector3 position)
        {
            MonsterVent nearest = null;
            float nearestSqr = float.MaxValue;
            foreach (MonsterVent vent in MonsterVent.Active)
            {
                float sqr = (vent.Position - position).sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearest = vent;
                    nearestSqr = sqr;
                }
            }

            return nearest;
        }

        private MonsterVent NearestVent(Vector3 position, int floor)
        {
            MonsterVent nearest = null;
            float nearestSqr = float.MaxValue;
            foreach (MonsterVent vent in MonsterVent.Active)
            {
                float sqr = (vent.Position - position).sqrMagnitude;
                if (_settings.FloorOf(vent.Position) == floor && sqr < nearestSqr)
                {
                    nearest = vent;
                    nearestSqr = sqr;
                }
            }

            return nearest;
        }

        // 클라이언트에서는 MonsterVentSync가 서버 값을 받아 부른다.
        public void SetVisible(bool visible)
        {
            IsVisible = visible;
            foreach (Renderer part in _renderers)
            {
                part.enabled = visible;
            }
        }

        private bool HasArrived()
        {
            return !_agent.pathPending
                && _agent.remainingDistance <= _agent.stoppingDistance + ArrivalTolerance;
        }
    }
}
