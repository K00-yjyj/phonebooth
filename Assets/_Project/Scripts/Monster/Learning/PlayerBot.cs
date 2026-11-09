using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Player;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    // 학습 씬의 가짜 플레이어. 사람처럼 보이는 게 목적이 아니라, 괴물이 사람에게서 받는 입력
    // (위치·손전등·소음)과 같은 분포를 만드는 게 목적이다. 무서워하지 않으므로 밸런스의 하한선으로만 본다.
    [RequireComponent(typeof(NavMeshAgent), typeof(MonsterTarget), typeof(PlayerHealth))]
    [RequireComponent(typeof(VoiceNoiseEmitter))]
    public sealed class PlayerBot : MonoBehaviour
    {
        private enum State
        {
            Travel,
            Work,
            Flee,
            Hide,
            Rest,
            Dead,
        }

        private enum Goal
        {
            Job,
            Phone,
            Item,
            Room,
            Companion,
            Escape,

            // 학습 트리가 "제자리"를 고른 경우. 잠시 쉬었다가 다시 고른다.
            Stay,
        }

        private const string MarkersPath = "GeneratedMap/SpawnMarkers";
        private const float ArriveDistance = 1f;
        private const float SightCheckInterval = 0.25f;
        private const float EyeHeight = 1.6f;

        // 실제 컨트롤러의 피격 모션 동안 입력이 막히는 시간(FirstPersonPlayerController).
        private const float HitStunSeconds = 0.45f;

        // 가장 긴 맵(132 m)을 걸어서 건너는 시간보다 넉넉하게. 넘기면 길이 막힌 것으로 본다.
        private const float TravelTimeoutSeconds = 120f;
        private const float PathRetrySeconds = 3f;

        // 엘리베이터를 부르고 타고 도착하기까지의 한도. 넘기면 길이 막힌 것으로 본다.
        private const float RideTimeoutSeconds = 90f;

        // 계단으로 못 가는 층은 층 이동 엘리베이터로 간다: 문 앞으로 → 부르고 기다림 → 타기 → 도착 → 원래 목적지.
        private enum RidePhase
        {
            None,
            ToCar,
            WaitCar,
            Boarding,
            Riding,
        }

        private static readonly List<PlayerBot> _active = new List<PlayerBot>();

        [SerializeField]
        private PlayerBotSettings _settings;

        // 층 계산 기준을 괴물과 맞추기 위해 같은 설정을 쓴다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        private readonly List<Vector3> _phones = new List<Vector3>();
        private readonly List<Transform> _items = new List<Transform>();
        private readonly Dictionary<Transform, Sighting> _sightings =
            new Dictionary<Transform, Sighting>();
        private readonly List<Transform> _figures = new List<Transform>();

        private NavMeshAgent _agent;
        private MonsterTarget _target;
        private PlayerHealth _health;
        private VoiceNoiseEmitter _voice;
        private NavMeshPath _path;
        private MonsterBrain _monster;
        private Transform _threat;

        private float _caution;
        private float _noisiness;
        private float _talkativeness;
        private float _flashlightUse;
        private float _companionship;

        private State _state;
        private Goal _goal;
        private bool _wantsRun;
        private float _stamina;
        private bool _exhausted;
        private float _staminaCap = 1f;
        private float _lastRunTime = float.NegativeInfinity;
        private bool _restOnArrival;
        private float _stateEndsAt;
        private Vector3 _lastPosition;
        private float _distanceSinceStep;
        private float _nextWorkNoiseAt;
        private int _ringsLeft;
        private bool _onCall;
        private float _talkEndsAt;
        private float _nextTalkAt;
        private float _nextSightCheckAt;
        private TrainingRole _role;
        private Vector3 _rolePosition;
        private float _roleWaitStart;
        private float _travelStartedAt;
        private float _travelDeadline;
        private float _pathBrokenSince = -1f;
        private float _lastMonsterSeenAt = float.NegativeInfinity;
        private float _nextFleeRepathAt;
        private ElevatorShaft _shaft;
        private RidePhase _ride;
        private int _rideFloor;
        private Vector3 _rideDestination;
        private bool _rideRun;
        private float _rideDeadline;
        private float _nextRideRetryAt;
        private float _nextLureAt;
        private Transform _itemTarget;
        private int _batteries;
        private int _cans;
        private float _flashlightCharge = 1f;
        private bool _wantsFlashlight;
        private float _recoverAt;
        private bool _crouching;
        private float _stunUntil;

        // 실제 판 로그로 학습한 목적지 선택(S15P31E107-511). null이면 설정 가중치로 고른다.
        private PlayerBotGoalModel _goalModel;
        private readonly float[] _goalFeatures = new float[PlayerBotGoalModel.FeatureCount];
        private float _lastChasedAt = float.NegativeInfinity;

        public static IReadOnlyList<PlayerBot> Active => _active;
        public PlayerBotSettings Settings => _settings;
        public MonsterSettings MonsterSettings => _monsterSettings;

        // 탈출한 봇은 꺼지므로 Active에서 빠진다. 죽은 봇은 시체로 남는다.
        public bool IsAlive => _state != State.Dead && !_health.IsDead;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _target = GetComponent<MonsterTarget>();
            _health = GetComponent<PlayerHealth>();
            _voice = GetComponent<VoiceNoiseEmitter>();
            // NavMeshPath는 생성자에서 만들 수 없어 Awake에서 만든다.
            _path = new NavMeshPath();
        }

        private void OnEnable()
        {
            _active.Add(this);
            _target.Attacked += OnAttacked;
            NoiseEvents.Emitted += OnNoise;
        }

        private void OnDisable()
        {
            _active.Remove(this);
            _target.Attacked -= OnAttacked;
            NoiseEvents.Emitted -= OnNoise;
        }

        // 가까운 목소리에는 끌린다. 동료가 부르는 것일 수도, 괴물의 흉내일 수도 있다. 미션 중이거나 탈출 중이면 무시한다.
        private void OnNoise(NoiseEvent noise)
        {
            if (
                noise.Type != NoiseType.Voice
                || Time.time < _nextLureAt
                || _goal == Goal.Job
                || _goal == Goal.Escape
                || (_state != State.Travel && _state != State.Work && _state != State.Rest)
            )
            {
                return;
            }

            float distance = Vector3.Distance(noise.Position, transform.position);
            if (
                distance < 1f
                || distance > _settings.VoiceHearDistance
                || _monsterSettings.FloorOf(noise.Position)
                    != _monsterSettings.FloorOf(transform.position)
                || Random.value > _settings.VoiceLureChance * (0.5f + _companionship)
            )
            {
                return;
            }

            _nextLureAt = Time.time + _settings.VoiceLureCooldown;
            if (TryTravel(noise.Position, false))
            {
                _goal = Goal.Companion;
                _restOnArrival = false;
            }
        }

        // 봇은 맵이 생긴 뒤에 만들어지므로 마커를 한 번만 모은다.
        private void Start()
        {
            _caution = Roll(_settings.Caution);
            _noisiness = Roll(_settings.Noisiness);
            _talkativeness = Roll(_settings.Talkativeness);
            _flashlightUse = Roll(_settings.FlashlightUse);
            _companionship = Roll(_settings.Companionship);
            _goalModel = _settings.UseGoalModel
                ? PlayerBotGoalModel.Load(_settings.GoalModel)
                : null;

            CollectMarkers();
            KnowStartingTeam();
            _stamina = _settings.MaximumStamina;
            _lastPosition = transform.position;
            _nextTalkAt = Time.time + Roll(_settings.TalkGapSeconds);
            PickGoal();
        }

        private void Update()
        {
            if (_state == State.Dead)
            {
                return;
            }

            if (_health.IsDead)
            {
                Die();
                return;
            }

            UpdateTalk();
            UpdateStamina();
            UpdateFlashlight();
            UpdateRecovery();
            if (IsChased())
            {
                _lastChasedAt = Time.time;
            }

            if (_state != State.Flee && Time.time >= _nextSightCheckAt)
            {
                _nextSightCheckAt = Time.time + SightCheckInterval;
                Transform threat = LookAround(SightCheckInterval);
                if (threat != null)
                {
                    StartFlee(threat);
                }
            }

            switch (_state)
            {
                case State.Travel:
                    if (_ride == RidePhase.WaitCar || _ride == RidePhase.Riding)
                    {
                        UpdateRide();
                        break;
                    }

                    EmitFootsteps();
                    if (IsTravelStuck())
                    {
                        if (_role != null)
                        {
                            TrainingMatch.Current?.LogStuck(_role, transform.position, "이동 중");
                        }

                        _ride = RidePhase.None;
                        ReleaseRole(ReleaseReason.Stuck);
                        StartRest();
                    }
                    else if (HasArrived())
                    {
                        if (_ride == RidePhase.ToCar)
                        {
                            BeginWaitCar();
                        }
                        else if (_ride == RidePhase.Boarding)
                        {
                            TryBoard();
                        }
                        else if (_restOnArrival)
                        {
                            StartRest();
                        }
                        else
                        {
                            StartWork();
                        }
                    }

                    break;
                case State.Work:
                    if (_goal == Goal.Job)
                    {
                        UpdateJob();
                    }
                    else if (_goal != Goal.Escape)
                    {
                        EmitWorkNoise();
                        if (Time.time >= _stateEndsAt)
                        {
                            _onCall = false;
                            PickGoal();
                        }
                    }

                    break;
                case State.Flee:
                    EmitFootsteps();
                    // 시야를 끊은 자리에 닿았거나 충분히 달렸으면 숨는다. 아직 보이면 다른 자리로 더 간다.
                    if (Time.time >= _stateEndsAt || HasArrived())
                    {
                        if (MonsterInSight())
                        {
                            RunAwayFromThreat();
                        }
                        else
                        {
                            StartHide();
                        }
                    }

                    break;
                case State.Hide:
                    // 가까이서 소리가 나면 더 숨고, 잠잠해지면 하던 일로 돌아간다. 보이면 LookAround가 도주로 바꾼다.
                    if (MonsterNearby())
                    {
                        _stateEndsAt = Mathf.Max(_stateEndsAt, Time.time + _settings.HideSeconds.x);
                    }
                    else if (Time.time >= _stateEndsAt)
                    {
                        PickGoal();
                    }

                    break;
                case State.Rest:
                    if (Time.time >= _stateEndsAt)
                    {
                        PickGoal();
                    }

                    break;
            }

            _lastPosition = transform.position;
        }

        private void CollectMarkers()
        {
            GameObject markers = GameObject.Find(MarkersPath);
            if (markers == null)
            {
                return;
            }

            foreach (Transform marker in markers.transform)
            {
                switch (marker.name)
                {
                    case "TelephoneSpawnPoint":
                        _phones.Add(marker.position);
                        break;
                    case ItemPickup.BatteryMarkerName:
                    case ItemPickup.RecoveryMarkerName:
                        _items.Add(marker);
                        break;
                }
            }
        }

        // 갈 수 없는 목표(다른 층이 끊긴 경우 등)는 다시 뽑는다. 계속 실패하면 잠깐 쉬고 다시 고른다.
        // 탈출 목표를 채웠으면 다른 일은 접고 엘리베이터로 간다.
        private void PickGoal()
        {
            _restOnArrival = false;
            _wantsFlashlight = Random.value < _flashlightUse;
            _target.IsFlashlightOn = _wantsFlashlight && _flashlightCharge > 0f;
            bool run = RollRun();
            TrainingMatch match = TrainingMatch.Current;

            if (match != null && match.GoalReached)
            {
                Vector3 spot = match.BoardingSpot(this);
                if (TryTravel(spot, run) || TryStartRide(spot, run))
                {
                    _goal = Goal.Escape;
                    return;
                }
            }

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Goal goal = _goalModel != null ? RollLearnedGoal(match) : RollGoal(match);
                if (goal == Goal.Stay)
                {
                    StartRest();
                    return;
                }

                if (goal == Goal.Job)
                {
                    if (TryClaimJob(match, run))
                    {
                        return;
                    }

                    continue;
                }

                if (TryGetGoalPosition(goal, out Vector3 position) && TryTravel(position, run))
                {
                    _goal = goal;
                    return;
                }
            }

            StartRest();
        }

        private bool TryClaimJob(TrainingMatch match, bool run)
        {
            if (!match.TryClaim(this, out TrainingRole role))
            {
                return false;
            }

            if (!TryTravel(role.Position, run) && !TryStartRide(role.Position, run))
            {
                match.LogStuck(role, transform.position, "출발");
                match.Release(role, ReleaseReason.Stuck);
                return false;
            }

            _role = role;
            _rolePosition = role.Position;
            _goal = Goal.Job;
            return true;
        }

        private Goal RollGoal(TrainingMatch match)
        {
            if (Random.value < _companionship && _active.Count > 1)
            {
                return Goal.Companion;
            }

            float mission = match != null && match.HasOpenRole(this) ? _settings.MissionWeight : 0f;
            float phone = _phones.Count > 0 ? _settings.PhoneWeight : 0f;
            float item = ItemWeight();
            float pick = Random.value * (mission + phone + item + _settings.RoomWeight);
            if (pick < mission)
            {
                return Goal.Job;
            }

            pick -= mission;
            if (pick < phone)
            {
                return Goal.Phone;
            }

            pick -= phone;
            return pick < item ? Goal.Item : Goal.Room;
        }

        // 학습 트리로 목적지를 뽑는다. 트리는 사람 로그의 분포를 따르므로 미션이 없는데 미션을 고르는 일도 있는데,
        // 그러면 PickGoal이 다시 뽑아 결국 로그처럼 "할 일이 없어도 돌아다니는" 봇이 된다.
        private Goal RollLearnedGoal(TrainingMatch match)
        {
            FillGoalFeatures(match);
            switch (_goalModel.Sample(_goalFeatures))
            {
                case PlayerBotGoalModel.Label.Item:
                    return Goal.Item;
                case PlayerBotGoalModel.Label.Mission:
                    return Goal.Job;
                case PlayerBotGoalModel.Label.Stay:
                    return Goal.Stay;
                case PlayerBotGoalModel.Label.Booth:
                    return Goal.Phone;
                case PlayerBotGoalModel.Label.Companion:
                    return Goal.Companion;
                default:
                    // 탈출은 PickGoal 앞에서 GoalReached일 때만 가므로 트리의 "탈출"은 돌아다니기로 본다.
                    return Goal.Room;
            }
        }

        // 트리 특징. 순서는 PlayerBotGoalModel.Feature. 로그에서 뽑은 값과 같은 뜻이어야 한다:
        // 거리는 xz 평면, 없으면 Missing, "마지막 시야"는 로그의 괴물이 본 순간 대신 봇이 괴물을 본 순간으로 대신한다.
        private void FillGoalFeatures(TrainingMatch match)
        {
            float missing = _goalModel.Missing;
            Vector3 here = transform.position;
            int floor = _monsterSettings.FloorOf(here);
            bool hasMonster = FindMonster();
            float monsterDistance = hasMonster
                ? FlatDistance(here, _monster.transform.position)
                : missing;

            float monsterSameFloor = missing;
            if (hasMonster)
            {
                monsterSameFloor = _monster.Floor == floor ? 1f : 0f;
            }

            Set(PlayerBotGoalModel.Feature.MonsterDistance, monsterDistance);
            Set(PlayerBotGoalModel.Feature.MonsterSameFloor, monsterSameFloor);
            Set(PlayerBotGoalModel.Feature.ChasedNow, IsChased() ? 1f : 0f);
            Set(PlayerBotGoalModel.Feature.SinceChase, SinceOrNever(_lastChasedAt));
            Set(PlayerBotGoalModel.Feature.SinceSeen, SinceOrNever(_lastMonsterSeenAt));
            Set(PlayerBotGoalModel.Feature.Hits, _health.Hits);
            Set(PlayerBotGoalModel.Feature.Batteries, _batteries);
            Set(PlayerBotGoalModel.Feature.Charge, _flashlightCharge * 100f);

            int missionsLeft = 0;
            float nearestMission = missing;
            float nearestMissionSameFloor = missing;
            if (match != null)
            {
                foreach (TrainingMission mission in match.Missions)
                {
                    if (mission.Completed)
                    {
                        continue;
                    }

                    missionsLeft++;
                    foreach (TrainingRole role in mission.Roles)
                    {
                        float distance = FlatDistance(here, role.Position);
                        if (distance < nearestMission)
                        {
                            nearestMission = distance;
                            nearestMissionSameFloor =
                                _monsterSettings.FloorOf(role.Position) == floor ? 1f : 0f;
                        }
                    }
                }
            }

            Set(PlayerBotGoalModel.Feature.MissionsLeft, missionsLeft);
            Set(PlayerBotGoalModel.Feature.NearestMissionDistance, nearestMission);
            Set(PlayerBotGoalModel.Feature.NearestMissionSameFloor, nearestMissionSameFloor);

            float nearestBooth = missing;
            foreach (Vector3 phone in _phones)
            {
                nearestBooth = Mathf.Min(nearestBooth, FlatDistance(here, phone));
            }

            Set(PlayerBotGoalModel.Feature.BoothDistance, nearestBooth);

            float nearestMate = missing;
            foreach (PlayerBot bot in _active)
            {
                if (bot != this && bot.IsAlive)
                {
                    nearestMate = Mathf.Min(
                        nearestMate,
                        FlatDistance(here, bot.transform.position)
                    );
                }
            }

            Set(PlayerBotGoalModel.Feature.MateDistance, nearestMate);
            Set(
                PlayerBotGoalModel.Feature.ElapsedSeconds,
                match != null ? Time.time - match.StartedAt : 0f
            );
            Set(PlayerBotGoalModel.Feature.Players, match != null ? match.BotCount : _active.Count);
        }

        private void Set(PlayerBotGoalModel.Feature feature, float value)
        {
            _goalFeatures[(int)feature] = value;
        }

        // 로그의 since_* 는 한 번도 없었으면 9999다.
        private static float SinceOrNever(float at)
        {
            return float.IsNegativeInfinity(at) ? 9999f : Time.time - at;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private bool IsChased()
        {
            return FindMonster()
                && _monster.State == MonsterState.Chase
                && _monster.Chased == _target;
        }

        // 구간마다 달릴지. 학습 표가 있으면 추격 중·괴물 거리별 실제 달린 시간 비율을 확률로 쓴다.
        private bool RollRun()
        {
            if (_goalModel == null)
            {
                return Random.value < _noisiness * (1f - 0.5f * _caution);
            }

            float monsterDistance = FindMonster()
                ? FlatDistance(transform.position, _monster.transform.position)
                : _goalModel.Missing;
            return Random.value < _goalModel.MovementFor(IsChased(), monsterDistance).RunRatioMean;
        }

        // 빈 칸이 있고 남은 아이템이 있을 때만 주우러 간다.
        // 다쳤는데 캔이 없으면 캔을, 손전등이 거의 닳았는데 배터리가 없으면 배터리를 급하게 찾는다.
        private float ItemWeight()
        {
            if (!HasFreeSlot())
            {
                return 0f;
            }

            ItemKind? need = NeededItem();
            if (FindItem(need) == null)
            {
                return 0f;
            }

            switch (need)
            {
                case ItemKind.Recovery:
                    return _settings.UrgentItemWeight;
                case ItemKind.Battery:
                    return _settings.UrgentItemWeight * _flashlightUse;
                default:
                    return _settings.BatteryWeight;
            }
        }

        private bool HasFreeSlot()
        {
            return _batteries + _cans < Inventories.SlotCount;
        }

        private ItemKind? NeededItem()
        {
            if (_health.IsWounded && _cans == 0)
            {
                return ItemKind.Recovery;
            }

            if (_batteries == 0 && _flashlightCharge < _settings.ReloadBelowCharge)
            {
                return ItemKind.Battery;
            }

            return null;
        }

        // 아직 아무도 안 주운 아이템 자리. 급한 종류가 있으면 그 종류 중 가장 가까운 것, 아니면 아무거나.
        private Transform FindItem(ItemKind? need)
        {
            Transform found = null;
            float best = float.MaxValue;
            foreach (Transform marker in _items)
            {
                if (marker == null || !marker.gameObject.activeSelf)
                {
                    continue;
                }

                bool can = marker.name == ItemPickup.RecoveryMarkerName;
                if (need == ItemKind.Recovery && !can || need == ItemKind.Battery && can)
                {
                    continue;
                }

                float score = need.HasValue
                    ? (marker.position - transform.position).sqrMagnitude
                    : Random.value;
                if (score < best)
                {
                    best = score;
                    found = marker;
                }
            }

            return found;
        }

        private bool TryGetGoalPosition(Goal goal, out Vector3 position)
        {
            position = default;
            switch (goal)
            {
                case Goal.Phone:
                    return TryPick(_phones, out position);
                case Goal.Item:
                    _itemTarget = FindItem(NeededItem());
                    position = _itemTarget != null ? _itemTarget.position : default;
                    return _itemTarget != null;
                case Goal.Companion:
                    PlayerBot friend = _active[Random.Range(0, _active.Count)];
                    if (friend == this || friend._state == State.Dead)
                    {
                        return false;
                    }

                    position = friend.transform.position;
                    return true;
                default:
                    IReadOnlyList<MonsterWaypoint> rooms = MonsterWaypoint.Active;
                    if (rooms.Count == 0)
                    {
                        return false;
                    }

                    position = rooms[Random.Range(0, rooms.Count)].Position;
                    return true;
            }
        }

        private bool TryTravel(Vector3 destination, bool run)
        {
            if (
                !NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                || !_agent.CalculatePath(hit.position, _path)
                || _path.status != NavMeshPathStatus.PathComplete
            )
            {
                return false;
            }

            _wantsRun = run;
            _agent.SetPath(_path);
            _distanceSinceStep = 0f;
            _travelStartedAt = Time.time;
            _travelDeadline = Time.time + TravelTimeoutSeconds;
            _pathBrokenSince = -1f;
            _state = State.Travel;
            return true;
        }

        // 출발할 땐 갈 수 있었어도 시체·닫힌 문이 길을 막으면 경로가 끊긴다. 그대로 두면 영원히 서 있는다.
        private bool IsTravelStuck()
        {
            // remainingDistance는 목적지가 멀면 무한대를 돌려주므로 막힘 판정에 쓰지 않는다.
            // 문이 닫히거나 시체가 길을 막으면 경로가 잠깐 끊기므로 다시 찾아보고, 몇 초 지나도 안 이어지면 포기한다.
            if (Time.time >= _travelDeadline)
            {
                return true;
            }

            // 엘리베이터 문이 닫혀 있으면 칸까지의 경로는 문 앞에서 끊기는 게 정상이다.
            if (
                Time.time - _travelStartedAt <= 1f
                || _agent.pathPending
                || _agent.pathStatus == NavMeshPathStatus.PathComplete
                || (_ride == RidePhase.ToCar && _agent.pathStatus == NavMeshPathStatus.PathPartial)
            )
            {
                _pathBrokenSince = -1f;
                return false;
            }

            if (_pathBrokenSince < 0f)
            {
                _pathBrokenSince = Time.time;
                _agent.SetDestination(_agent.destination);
                return false;
            }

            return Time.time - _pathBrokenSince > PathRetrySeconds;
        }

        // 목적지가 다른 층이고 걸어서 못 가면 엘리베이터 문 앞으로 간다. 문이 닫혀 있어 경로가 문 앞에서 끊겨도 출발한다.
        private bool TryStartRide(Vector3 destination, bool run)
        {
            int target = _monsterSettings.FloorOf(destination);
            int mine = _monsterSettings.FloorOf(transform.position);
            if (
                target == mine
                || !FindShaft()
                || target < 0
                || target >= _shaft.FloorCount
                || mine < 0
                || mine >= _shaft.FloorCount
            )
            {
                return false;
            }

            Vector3 car = _shaft.BoardingCenter(mine);
            if (
                !NavMesh.SamplePosition(car, out NavMeshHit hit, 3f, NavMesh.AllAreas)
                || !_agent.CalculatePath(hit.position, _path)
                || _path.status == NavMeshPathStatus.PathInvalid
            )
            {
                return false;
            }

            _wantsRun = run;
            _agent.SetPath(_path);
            _distanceSinceStep = 0f;
            _travelStartedAt = Time.time;
            _travelDeadline = Time.time + TravelTimeoutSeconds;
            _pathBrokenSince = -1f;
            _state = State.Travel;
            _ride = RidePhase.ToCar;
            _rideFloor = target;
            _rideDestination = destination;
            _rideRun = run;
            _rideDeadline = Time.time + RideTimeoutSeconds;
            return true;
        }

        private bool FindShaft()
        {
            if (_shaft == null)
            {
                _shaft = FindFirstObjectByType<ElevatorShaft>();
            }

            return _shaft != null;
        }

        private void BeginWaitCar()
        {
            _ride = RidePhase.WaitCar;
            _agent.ResetPath();
            _wantsRun = false;
            _shaft.RequestFloor(_monsterSettings.FloorOf(transform.position));
        }

        // 칸 중심 가까이 왔으면 탑승 범위 안으로 붙여 세운다. 문턱에서 경로가 끊겨 멀리서 멈췄으면 다시 걸어간다.
        private void TryBoard()
        {
            Vector3 center = _shaft.BoardingCenter(_monsterSettings.FloorOf(transform.position));
            if (Vector3.Distance(transform.position, center) <= 1.5f)
            {
                if (NavMesh.SamplePosition(center, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    _agent.Warp(hit.position);
                }

                BeginRiding();
                return;
            }

            if (Time.time >= _nextRideRetryAt)
            {
                _nextRideRetryAt = Time.time + 0.5f;
                TryTravel(center, false);
            }
        }

        private void BeginRiding()
        {
            _ride = RidePhase.Riding;
            _agent.ResetPath();
            _wantsRun = false;
            _shaft.RequestFloor(_rideFloor);
        }

        // 칸이 내 층에 서고 문이 열리면 탄다. 칸이 목적 층에 서면(ElevatorShaft가 옮겨 줌) 원래 목적지로 간다.
        private void UpdateRide()
        {
            if (Time.time >= _rideDeadline)
            {
                AbortRide();
                return;
            }

            int mine = _monsterSettings.FloorOf(transform.position);
            if (_ride == RidePhase.WaitCar)
            {
                if (
                    _shaft.IsMoving
                    || _shaft.CurrentFloor != mine
                    || !_shaft.IsDoorOpen(mine)
                    || Time.time < _nextRideRetryAt
                )
                {
                    return;
                }

                // 문이 열린 직후엔 문턱 장애물이 한 프레임 늦게 사라져 경로가 끊길 수 있다. 될 때까지 다시 시도한다.
                _nextRideRetryAt = Time.time + 0.5f;
                if (TryTravel(_shaft.BoardingCenter(mine), false))
                {
                    _ride = RidePhase.Boarding;
                }

                return;
            }

            if (_shaft.IsMoving || _shaft.CurrentFloor != _rideFloor || mine != _rideFloor)
            {
                return;
            }

            _ride = RidePhase.None;
            if (!TryTravel(_rideDestination, _rideRun))
            {
                ReleaseRole(ReleaseReason.Stuck);
                StartRest();
            }
        }

        private void AbortRide()
        {
            if (_role != null)
            {
                int mine = _monsterSettings.FloorOf(transform.position);
                TrainingMatch.Current?.LogStuck(
                    _role,
                    transform.position,
                    $"엘리베이터 {_ride} 칸 {_shaft.CurrentFloor + 1}층 이동중={_shaft.IsMoving} "
                        + $"문열림={_shaft.IsDoorOpen(mine)} 칸까지 {Vector3.Distance(transform.position, _shaft.BoardingCenter(mine)):F1} m"
                );
            }

            _ride = RidePhase.None;

            ReleaseRole(ReleaseReason.Stuck);
            StartRest();
        }

        private bool HasArrived()
        {
            return !_agent.pathPending && _agent.remainingDistance <= ArriveDistance;
        }

        // 미션 역할은 미션이 끝내 줄 때까지, 탈출은 출발할 때까지 머문다. 나머지는 정해진 시간만 머문다.
        private void StartWork()
        {
            if (_goal == Goal.Item)
            {
                TakeItem();
            }

            _state = State.Work;
            _stateEndsAt =
                Time.time
                + Roll(_goal == Goal.Phone ? _settings.WorkSeconds : _settings.LingerSeconds);
            _ringsLeft = _settings.PhoneRings;
            _nextWorkNoiseAt = Time.time;
            _roleWaitStart = Time.time;
        }

        // 역할의 지시대로 작업한다. 자리가 바뀌면 옮기고, 기다림이 길어지면 역할을 놓고 다른 일을 찾는다.
        private void UpdateJob()
        {
            _role.Advance(Time.deltaTime);
            if (_role.Done)
            {
                ReleaseRole(ReleaseReason.Done);
                PickGoal();
                return;
            }

            if (_role.Position != _rolePosition)
            {
                _rolePosition = _role.Position;
                _onCall = false;
                _ringsLeft = _settings.PhoneRings;
                if (!TryTravel(_rolePosition, false) && !TryStartRide(_rolePosition, false))
                {
                    TrainingMatch.Current?.LogStuck(_role, transform.position, "자리 이동");
                    ReleaseRole(ReleaseReason.Stuck);
                    StartRest();
                }

                return;
            }

            if (!_role.Waiting)
            {
                _roleWaitStart = Time.time;
            }
            else if (Time.time - _roleWaitStart >= _settings.RoleWaitSeconds)
            {
                ReleaseRole(ReleaseReason.Wait);
                PickGoal();
                return;
            }

            EmitRoleNoise();
        }

        private void EmitRoleNoise()
        {
            if (_role.Noise != RoleNoise.PhoneCall)
            {
                _onCall = false;
            }

            if (Time.time < _nextWorkNoiseAt)
            {
                return;
            }

            switch (_role.Noise)
            {
                case RoleNoise.Machine:
                    _nextWorkNoiseAt = Time.time + _settings.MachineInterval;
                    Emit(NoiseType.Machine);
                    break;
                case RoleNoise.PhoneRing:
                    _nextWorkNoiseAt = Time.time + _settings.PhoneRingInterval;
                    Emit(NoiseType.PhoneRing);
                    break;
                case RoleNoise.PhoneCall:
                    if (!_onCall)
                    {
                        _onCall = true;
                        Emit(NoiseType.PhoneCall);
                    }

                    break;
            }
        }

        // 실제 줍기(ItemPickup)와 같게 빈 칸이 있을 때만 줍고, 주운 모델은 숨겨 다른 봇이 또 못 줍게 한다.
        private void TakeItem()
        {
            if (_itemTarget == null || !_itemTarget.gameObject.activeSelf || !HasFreeSlot())
            {
                return;
            }

            bool can = _itemTarget.name == ItemPickup.RecoveryMarkerName;
            _itemTarget.gameObject.SetActive(false);
            if (can)
            {
                _cans++;
            }
            else
            {
                _batteries++;
            }

            TrainingMatch.Current?.CountPickup(can);
        }

        // 켠 시간만큼 닳고 다 닳으면 꺼진다(Flashlights와 같게). 잔량이 낮고 배터리가 있으면 갈아 끼운다. 도망칠 때는 못 한다.
        private void UpdateFlashlight()
        {
            if (_target.IsFlashlightOn)
            {
                _flashlightCharge -= Time.deltaTime / _settings.FlashlightDrainSeconds;
                if (_flashlightCharge <= 0f)
                {
                    _flashlightCharge = 0f;
                    _target.IsFlashlightOn = false;
                }
            }

            if (
                _batteries == 0
                || _flashlightCharge >= _settings.ReloadBelowCharge
                || _state == State.Flee
            )
            {
                return;
            }

            _batteries--;
            _flashlightCharge = 1f;
            TrainingMatch.Current?.CountReload();
            if (_wantsFlashlight && _state != State.Hide)
            {
                _target.IsFlashlightOn = true;
            }
        }

        // 다쳤고 캔이 있으면 도망이 끝나고 잠시 뒤 쓴다. 자동 회복은 없어서 캔을 쓰기 전까지 다친 채로 남는다.
        private void UpdateRecovery()
        {
            if (
                _cans == 0
                || !_health.IsWounded
                || _state == State.Flee
                || Time.time < _recoverAt
                || !_health.TryRecover()
            )
            {
                return;
            }

            _cans--;
            TrainingMatch.Current?.CountCanUsed();
        }

        private void ReleaseRole(ReleaseReason reason)
        {
            if (_role == null)
            {
                return;
            }

            TrainingMatch.Current?.Release(_role, reason);
            _role = null;
            _onCall = false;
        }

        // 전화는 벨이 몇 번 울린 뒤 통화로 넘어가고, 통화 중에는 말을 한다.
        private void EmitWorkNoise()
        {
            if (Time.time < _nextWorkNoiseAt)
            {
                return;
            }

            if (_goal == Goal.Phone && _ringsLeft > 0)
            {
                _nextWorkNoiseAt = Time.time + _settings.PhoneRingInterval;
                _ringsLeft--;
                Emit(NoiseType.PhoneRing);
            }
            else if (_goal == Goal.Phone && !_onCall)
            {
                _onCall = true;
                Emit(NoiseType.PhoneCall);
            }
        }

        // 걸음 소리는 실제 플레이어처럼 이동 거리마다 낸다. 웅크려 이동하면 내지 않는다.
        private void EmitFootsteps()
        {
            if (_crouching)
            {
                _distanceSinceStep = 0f;
                return;
            }

            Vector3 step = transform.position - _lastPosition;
            step.y = 0f;
            _distanceSinceStep += step.magnitude;

            bool running = _agent.speed > _settings.WalkSpeed;
            float interval = running ? _settings.RunNoiseDistance : _settings.WalkNoiseDistance;
            if (_distanceSinceStep < interval)
            {
                return;
            }

            _distanceSinceStep %= interval;
            Emit(running ? NoiseType.Run : NoiseType.Walk);
        }

        // 플레이어와 같은 규칙: 달리면 줄고, 바닥나면 걷다가 일정량이 차야 다시 달린다.
        // 탈진할 때마다 최대치가 깎여 쫓길수록 결국 잡히고, 한동안 달리지 않아야 천천히 돌아온다.
        private void UpdateStamina()
        {
            bool moving = _state == State.Travel || _state == State.Flee;
            _crouching = moving && ShouldSneak();
            _target.IsCrouching = _crouching;
            bool running = moving && _wantsRun && !_exhausted && !_crouching;
            if (running)
            {
                _lastRunTime = Time.time;
            }
            else if (Time.time - _lastRunTime >= _settings.CapRecoveryDelay)
            {
                _staminaCap = Mathf.Min(
                    1f,
                    _staminaCap + _settings.CapRecoveryPerSecond * Time.deltaTime
                );
            }

            float change = running
                ? -_settings.StaminaDrainPerSecond * Time.deltaTime
                : _settings.StaminaRecoveryPerSecond * Time.deltaTime;
            _stamina = Mathf.Clamp(_stamina + change, 0f, _settings.MaximumStamina * _staminaCap);

            if (running && _stamina <= 0f)
            {
                _exhausted = true;
                running = false;
                _staminaCap = Mathf.Max(
                    _settings.MinimumStaminaCap,
                    _staminaCap - _settings.ExhaustionCapPenalty
                );
                // 평소 이동 중 탈진하면 남은 길은 걷는다. 도망칠 때만 차는 대로 다시 달린다.
                if (_state != State.Flee)
                {
                    _wantsRun = false;
                }
            }
            else if (_exhausted && _stamina >= _settings.MinimumStaminaToResume)
            {
                _exhausted = false;
            }

            if (Time.time < _stunUntil)
            {
                _agent.speed = 0f;
            }
            else if (_crouching)
            {
                _agent.speed = _settings.CrouchSpeed;
            }
            else
            {
                _agent.speed = running ? _settings.RunSpeed : _settings.WalkSpeed;
            }
        }

        private void UpdateTalk()
        {
            if (_state == State.Hide)
            {
                _voice.IsSpeaking = false;
                return;
            }

            if (Time.time >= _nextTalkAt)
            {
                _nextTalkAt = Time.time + Roll(_settings.TalkGapSeconds);
                if (Random.value < _talkativeness)
                {
                    _talkEndsAt = Time.time + Roll(_settings.TalkSeconds);
                }
            }

            _voice.IsSpeaking = _onCall || Time.time < _talkEndsAt;
        }

        // 맞으면 보이든 말든 도망친다. 두 번째 공격이면 PlayerHealth가 먼저 사망 처리하고 에이전트를 끄므로 도망치지 않는다.
        // 맞으면 실제 플레이어처럼 잠깐 굳었다가 도망친다.
        private void OnAttacked()
        {
            _recoverAt = Time.time + Roll(_settings.RecoverDelaySeconds);
            _stunUntil = Time.time + HitStunSeconds;
            if (!_health.IsDead && FindMonster())
            {
                StartFlee(_monster.transform);
            }
        }

        private bool FindMonster()
        {
            if (_monster == null)
            {
                _monster = FindFirstObjectByType<MonsterBrain>();
            }

            return _monster != null;
        }

        // 괴물과 팀원은 같은 모델이라 멀리서는 정체를 모른다. 오래 볼수록 알아보고, 알아본 괴물이면 도망친다.
        // 모르는 사람 모양이 다가오면 겁먹고 먼저 도망칠 수 있는데, 상대가 팀원이면 그게 착각이다.
        private Transform LookAround(float deltaTime)
        {
            _figures.Clear();
            if (FindMonster() && !_monster.IsInVent)
            {
                _figures.Add(_monster.transform);
            }

            foreach (PlayerBot bot in _active)
            {
                if (bot != this && bot._state != State.Dead)
                {
                    _figures.Add(bot.transform);
                }
            }

            Transform panic = null;
            foreach (Transform figure in _figures)
            {
                if (!_sightings.TryGetValue(figure, out Sighting sighting))
                {
                    sighting = new Sighting();
                    _sightings.Add(figure, sighting);
                }

                if (!CanSee(figure, out float distance))
                {
                    sighting.Forget(_settings.ForgetPerSecond * deltaTime);
                    continue;
                }

                bool isMonster = _monster != null && figure == _monster.transform;
                // 말하는 사람 모양은 동료로 보인다. 괴물이 목소리를 흉내 내는 동안은 정체를 알아채지 못한다.
                if (isMonster && _monster.IsMimicking && !sighting.Identified)
                {
                    sighting.LastDistance = distance;
                    continue;
                }

                bool approaching =
                    distance < sighting.LastDistance - _settings.ApproachSpeed * deltaTime;
                sighting.LastDistance = distance;
                sighting.LookTime += deltaTime;
                if (!sighting.Identified)
                {
                    sighting.Identified =
                        (!isMonster && ShowsTeammateCue(figure))
                        || sighting.LookTime >= IdentifySeconds(distance);
                }

                if (sighting.Identified)
                {
                    if (isMonster)
                    {
                        _lastMonsterSeenAt = Time.time;
                        return figure;
                    }

                    continue;
                }

                if (
                    approaching
                    && panic == null
                    && Random.value < _settings.PanicChancePerSecond * _caution * deltaTime
                )
                {
                    panic = figure;
                }
            }

            return panic;
        }

        // 같은 엘리베이터에서 함께 출발한 팀원은 처음엔 알아본다. 한동안 안 보이면 다시 정체를 모르게 된다.
        private void KnowStartingTeam()
        {
            foreach (PlayerBot bot in _active)
            {
                if (bot != this)
                {
                    _sightings[bot.transform] = new Sighting
                    {
                        LookTime = _settings.IdentifySecondsFar,
                        Identified = true,
                    };
                }
            }
        }

        // 기획서의 구별 단서: 괴물은 손전등이 없고 말하지 않는다.
        private static bool ShowsTeammateCue(Transform figure)
        {
            PlayerBot bot = figure.GetComponent<PlayerBot>();
            return bot._target.IsFlashlightOn || bot._voice.IsSpeaking;
        }

        private float IdentifySeconds(float distance)
        {
            return Mathf.Lerp(
                _settings.IdentifySecondsNear,
                _settings.IdentifySecondsFar,
                distance / _settings.SightDistance
            );
        }

        // 정면 시야 안이거나 아주 가까우면, 가리는 것이 없을 때 보인다.
        private bool CanSee(Transform figure, out float distance)
        {
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            Vector3 body = figure.position + Vector3.up * EyeHeight;
            Vector3 toFigure = body - eye;
            distance = toFigure.magnitude;
            bool inView =
                distance <= _settings.SightDistance
                && Vector3.Angle(transform.forward, toFigure) <= _settings.SightAngle * 0.5f;
            if (!inView && distance > _settings.NearSenseDistance)
            {
                return false;
            }

            return !Physics.Linecast(
                    eye,
                    body,
                    out RaycastHit hit,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                ) || hit.transform.IsChildOf(figure);
        }

        private void StartFlee(Transform threat)
        {
            ReleaseRole(ReleaseReason.Flee);
            _ride = RidePhase.None;
            _threat = threat;
            _onCall = false;
            _state = State.Flee;
            // 조심성이 높을수록 오래 도망친다.
            _stateEndsAt = Time.time + _settings.FleeSeconds * (0.5f + _caution);
            RunAwayFromThreat();
        }

        // 사람처럼 괴물 시야가 닿지 않는 가까운 방으로 달린다. 그런 자리가 없으면 반대 방향으로 한 걸음 더.
        private void RunAwayFromThreat()
        {
            if (_threat == null)
            {
                StartRest();
                return;
            }

            if (Time.time < _nextFleeRepathAt)
            {
                return;
            }

            _nextFleeRepathAt = Time.time + 0.5f;
            _wantsRun = true;
            if (TryFindHidingSpot(out Vector3 spot))
            {
                _agent.SetDestination(spot);
                return;
            }

            Vector3 away = transform.position - _threat.position;
            away.y = 0f;
            Vector3 wanted = transform.position + away.normalized * _settings.FleeStep;
            if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        // 괴물보다 멀고, 괴물 눈에서 가려지고, 걸어갈 수 있는 방 중 가장 가까운 곳. 동행 성향만큼 동료 근처를 선호한다.
        private bool TryFindHidingSpot(out Vector3 spot)
        {
            spot = default;
            float bestScore = float.MaxValue;
            Vector3 threatEye = _threat.position + Vector3.up * _monsterSettings.EyeHeight;
            float currentThreat = (transform.position - _threat.position).sqrMagnitude;
            bool hasFriend = TryNearestTeammate(out Vector3 friend);

            foreach (MonsterWaypoint room in MonsterWaypoint.Active)
            {
                Vector3 candidate = room.Position;
                float fromBot = Vector3.Distance(candidate, transform.position);
                float fromThreat = Vector3.Distance(candidate, _threat.position);
                if (
                    fromBot < 2f
                    || fromBot > _settings.HideSearchRadius
                    || fromThreat < _settings.HideMinDistance
                    || fromThreat * fromThreat <= currentThreat
                    || !Physics.Linecast(
                        threatEye,
                        candidate + Vector3.up * EyeHeight,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    continue;
                }

                float score = fromBot;
                if (hasFriend)
                {
                    score += _companionship * Vector3.Distance(candidate, friend) * 0.5f;
                }

                if (
                    score < bestScore
                    && _agent.CalculatePath(candidate, _path)
                    && _path.status == NavMeshPathStatus.PathComplete
                )
                {
                    bestScore = score;
                    spot = candidate;
                }
            }

            return bestScore < float.MaxValue;
        }

        private bool TryNearestTeammate(out Vector3 position)
        {
            position = default;
            float best = float.MaxValue;
            foreach (PlayerBot bot in _active)
            {
                if (bot == this || !bot.IsAlive)
                {
                    continue;
                }

                float distance = (bot.transform.position - transform.position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    position = bot.transform.position;
                }
            }

            return best < float.MaxValue;
        }

        private bool MonsterInSight()
        {
            return FindMonster() && !_monster.IsInVent && CanSee(_monster.transform, out _);
        }

        // 듣기의 근사: 아주 가까우면 발소리·숨소리로 안다.
        private bool MonsterNearby()
        {
            return FindMonster()
                && !_monster.IsInVent
                && Vector3.Distance(transform.position, _monster.transform.position)
                    <= _settings.NearSenseDistance;
        }

        // 최근에 괴물을 봤고 아직 가까우면 웅크려 간다. 발소리를 없애 다시 들키지 않으려는 행동이다.
        private bool ShouldSneak()
        {
            return _state == State.Travel
                && Time.time - _lastMonsterSeenAt < _settings.SneakMemorySeconds
                && FindMonster()
                && Vector3.Distance(transform.position, _monster.transform.position)
                    < _settings.SneakDistance;
        }

        // 시야를 끊은 자리에서 손전등과 말을 끄고 가만히 있는다. 조심성이 높을수록 오래 숨는다.
        private void StartHide()
        {
            _agent.ResetPath();
            _wantsRun = false;
            _state = State.Hide;
            _onCall = false;
            _talkEndsAt = 0f;
            _target.IsFlashlightOn = false;
            _stateEndsAt = Time.time + Roll(_settings.HideSeconds) * (0.5f + _caution);
            _recoverAt = Mathf.Max(_recoverAt, Time.time + Roll(_settings.RecoverDelaySeconds));
        }

        private void StartRest()
        {
            _agent.ResetPath();
            _state = State.Rest;
            _stateEndsAt = Time.time + Roll(_settings.RestSeconds);
        }

        // MonsterTarget.IsAlive 끄기와 시체 장애물은 PlayerHealth가 한다. 봇은 소리만 끊는다.
        private void Die()
        {
            ReleaseRole(ReleaseReason.Dead);
            _state = State.Dead;
            _onCall = false;
            _talkEndsAt = 0f;
            _voice.IsSpeaking = false;
            _target.IsFlashlightOn = false;
        }

        // 엘리베이터가 출발했다. 판에서 빠지므로 괴물 대상에서도 빠진다.
        public void Escape()
        {
            ReleaseRole(ReleaseReason.Dead);
            _state = State.Dead;
            _target.IsAlive = false;
            gameObject.SetActive(false);
        }

        private void Emit(NoiseType type)
        {
            Vector3 position = transform.position;
            NoiseEvents.Emit(type, position, _monsterSettings.FloorOf(position));
        }

        // 사람 모양 하나를 얼마나 봤는지. 안 보이면 서서히 잊고, 다 잊으면 다시 정체를 모른다.
        private sealed class Sighting
        {
            public float LookTime;
            public float LastDistance = float.PositiveInfinity;
            public bool Identified;

            public void Forget(float amount)
            {
                LookTime = Mathf.Max(0f, LookTime - amount);
                LastDistance = float.PositiveInfinity;
                if (LookTime <= 0f)
                {
                    Identified = false;
                }
            }
        }

        private static bool TryPick(List<Vector3> spots, out Vector3 position)
        {
            position = spots.Count > 0 ? spots[Random.Range(0, spots.Count)] : default;
            return spots.Count > 0;
        }

        private static float Roll(Vector2 range)
        {
            return Random.Range(range.x, range.y);
        }
    }
}
