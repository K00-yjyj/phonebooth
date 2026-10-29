using System.Collections.Generic;
using FactoryEscape.Audio;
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
            Rest,
            Dead,
        }

        private enum Goal
        {
            Mission,
            Phone,
            Battery,
            Room,
            Companion,
        }

        private const string MarkersPath = "GeneratedMap/SpawnMarkers";
        private const float ArriveDistance = 1f;
        private const float SightCheckInterval = 0.25f;
        private const float EyeHeight = 1.6f;

        private static readonly List<PlayerBot> _active = new List<PlayerBot>();

        [SerializeField]
        private PlayerBotSettings _settings;

        // 층 계산 기준을 괴물과 맞추기 위해 같은 설정을 쓴다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        private readonly List<Vector3> _missions = new List<Vector3>();
        private readonly List<Vector3> _phones = new List<Vector3>();
        private readonly List<Vector3> _batteries = new List<Vector3>();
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
        }

        private void OnDisable()
        {
            _active.Remove(this);
            _target.Attacked -= OnAttacked;
        }

        // 봇은 맵이 생긴 뒤에 만들어지므로 마커를 한 번만 모은다.
        private void Start()
        {
            _caution = Roll(_settings.Caution);
            _noisiness = Roll(_settings.Noisiness);
            _talkativeness = Roll(_settings.Talkativeness);
            _flashlightUse = Roll(_settings.FlashlightUse);
            _companionship = Roll(_settings.Companionship);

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
                    EmitFootsteps();
                    if (HasArrived())
                    {
                        if (_restOnArrival)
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
                    EmitWorkNoise();
                    if (Time.time >= _stateEndsAt)
                    {
                        _onCall = false;
                        PickGoal();
                    }

                    break;
                case State.Flee:
                    EmitFootsteps();
                    if (Time.time >= _stateEndsAt)
                    {
                        RunToFarthestRoom();
                    }
                    else if (HasArrived())
                    {
                        RunAwayFromThreat();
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
                    case "MissionSpawnPoint":
                        _missions.Add(marker.position);
                        break;
                    case "TelephoneSpawnPoint":
                        _phones.Add(marker.position);
                        break;
                    case "BatterySpawnPoint":
                    case "ItemSpawnPoint":
                        _batteries.Add(marker.position);
                        break;
                }
            }
        }

        // 갈 수 없는 목표(다른 층이 끊긴 경우 등)는 다시 뽑는다. 계속 실패하면 잠깐 쉬고 다시 고른다.
        private void PickGoal()
        {
            _restOnArrival = false;
            _target.IsFlashlightOn = Random.value < _flashlightUse;
            bool run = Random.value < _noisiness * (1f - 0.5f * _caution);

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Goal goal = RollGoal();
                if (TryGetGoalPosition(goal, out Vector3 position) && TryTravel(position, run))
                {
                    _goal = goal;
                    return;
                }
            }

            StartRest();
        }

        private Goal RollGoal()
        {
            if (Random.value < _companionship && _active.Count > 1)
            {
                return Goal.Companion;
            }

            float mission = _missions.Count > 0 ? _settings.MissionWeight : 0f;
            float phone = _phones.Count > 0 ? _settings.PhoneWeight : 0f;
            float battery = _batteries.Count > 0 ? _settings.BatteryWeight : 0f;
            float pick = Random.value * (mission + phone + battery + _settings.RoomWeight);
            if (pick < mission)
            {
                return Goal.Mission;
            }

            pick -= mission;
            if (pick < phone)
            {
                return Goal.Phone;
            }

            pick -= phone;
            return pick < battery ? Goal.Battery : Goal.Room;
        }

        private bool TryGetGoalPosition(Goal goal, out Vector3 position)
        {
            position = default;
            switch (goal)
            {
                case Goal.Mission:
                    return TryPick(_missions, out position);
                case Goal.Phone:
                    return TryPick(_phones, out position);
                case Goal.Battery:
                    return TryPick(_batteries, out position);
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
            _state = State.Travel;
            return true;
        }

        private bool HasArrived()
        {
            return !_agent.pathPending && _agent.remainingDistance <= ArriveDistance;
        }

        private void StartWork()
        {
            bool busy = _goal == Goal.Mission || _goal == Goal.Phone;
            _state = State.Work;
            _stateEndsAt = Time.time + Roll(busy ? _settings.WorkSeconds : _settings.LingerSeconds);
            _ringsLeft = _settings.PhoneRings;
            _nextWorkNoiseAt = Time.time;
        }

        // 미션은 기계 소리를 반복한다. 전화는 벨이 몇 번 울린 뒤 통화로 넘어가고, 통화 중에는 말을 한다.
        private void EmitWorkNoise()
        {
            if (Time.time < _nextWorkNoiseAt)
            {
                return;
            }

            if (_goal == Goal.Mission)
            {
                _nextWorkNoiseAt = Time.time + _settings.MachineInterval;
                Emit(NoiseType.Machine);
            }
            else if (_goal == Goal.Phone && _ringsLeft > 0)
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

        // 걸음 소리는 실제 플레이어처럼 이동 거리마다 낸다.
        private void EmitFootsteps()
        {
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
            bool running = moving && _wantsRun && !_exhausted;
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

            _agent.speed = running ? _settings.RunSpeed : _settings.WalkSpeed;
        }

        private void UpdateTalk()
        {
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
        private void OnAttacked()
        {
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
            _threat = threat;
            _onCall = false;
            _state = State.Flee;
            // 조심성이 높을수록 오래 도망친다.
            _stateEndsAt = Time.time + _settings.FleeSeconds * (0.5f + _caution);
            RunAwayFromThreat();
        }

        private void RunAwayFromThreat()
        {
            if (_threat == null)
            {
                StartRest();
                return;
            }

            Vector3 away = transform.position - _threat.position;
            away.y = 0f;
            Vector3 wanted = transform.position + away.normalized * _settings.FleeStep;
            if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                _wantsRun = true;
                _agent.SetDestination(hit.position);
            }
        }

        private void RunToFarthestRoom()
        {
            if (_threat == null)
            {
                StartRest();
                return;
            }

            Vector3 from = _threat.position;
            MonsterWaypoint farthest = null;
            float best = -1f;
            foreach (MonsterWaypoint room in MonsterWaypoint.Active)
            {
                float distance = (room.Position - from).sqrMagnitude;
                if (distance > best)
                {
                    best = distance;
                    farthest = room;
                }
            }

            if (farthest == null || !TryTravel(farthest.Position, true))
            {
                StartRest();
                return;
            }

            _goal = Goal.Room;
            _restOnArrival = true;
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
            _state = State.Dead;
            _onCall = false;
            _talkEndsAt = 0f;
            _voice.IsSpeaking = false;
            _target.IsFlashlightOn = false;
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
