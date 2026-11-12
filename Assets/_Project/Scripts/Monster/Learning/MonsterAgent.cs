using System;
using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Missions;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    // 괴물이 순찰할 다음 방을 고르는 학습 에이전트(v1). 조사·추격·수색·공격은 MonsterBrain 규칙 그대로다.
    // 맵마다 방 수가 달라서 후보를 고정 8칸으로 줄여 넣는다. 설계: docs/development/monster-learning.md
    // Behavior Parameters: 이름 MonsterRoomChoice, 관측 77(후보 8칸 × 9 + 공통 5), 이산 행동 가지 [8, 3, 2, 3].
    // 관측 크기는 Awake에서 ObservationSize로 맞춘다. 괴물 프리팹이 여러 개라 프리팹마다 손으로 맞추지 않는다.
    // Monster.prefab에 붙어 학습 씬(트레이너 연결)과 게임(서버에서 .onnx 추론)에 같이 쓰인다. 클라이언트에서는 꺼진다.
    // 보상 값은 학습 서버의 환경 파라미터(mission_penalty, hit_reward, kill_reward, escape_penalty, mission_obs)로 덮어쓸 수 있다.
    [RequireComponent(typeof(MonsterBrain), typeof(MonsterHearing))]
    public sealed class MonsterAgent : Agent, IPatrolRoomChooser
    {
        public const int Slots = 8;
        private const int SlotObservations = 9;
        private const int CommonObservations = 5;
        public const int ObservationSize = Slots * SlotObservations + CommonObservations;
        private const int ByInterest = 4;
        private const int RecentPickMemory = 3;

        // 관측 정규화 기준. 넘으면 1로 자른다.
        private const float MaxPathLength = 120f;
        private const float NoiseWindow = 60f;
        private const float NoiseCountScale = 10f;
        private const float VisitScale = 300f;
        private const float ChaseScale = 300f;

        // 부트스트랩의 판 길이와 같게 둔다.
        private const float EpisodeScale = 1200f;
        private const float PlayerCount = 4f;

        // 괴물이 최근 이 시간 안에 미션 자리 근처(이 거리)에서 작업 소리를 들었으면 "작업 중"으로 본다.
        // 플레이어 위치를 직접 보지 않고 괴물이 실제로 들은 것만 쓴다. 기계 소리 간격(1.5초)보다 넉넉히 둔다.
        private const float WorkNoiseWindow = 10f;
        private const float WorkNoiseRadius = 5f;

        [SerializeField]
        private float _chaseReward = 1f;

        // 결정 하나에서 다음 결정까지 걸린 시간에 곱한다. 멀리만 돌아다니지 않게 한다.
        [SerializeField]
        private float _timePenaltyPerSecond = 0.002f;

        // 직전 몇 번 안에 고른 방을 또 고르면 깎는다. 같은 방만 맴도는 것을 막는다.
        [SerializeField]
        private float _repeatPenalty = 0.2f;

        // 등장 뒤 이 시간 안의 첫 추격에 한 번 더 준다. 위치 치트였던 초반 조우 규칙 대신 첫 조우를 유도한다.
        [SerializeField]
        private float _earlyChaseReward = 0.5f;

        [SerializeField]
        private float _earlyChaseWindow = 180f;

        // 봇이 탈출하면 한 명마다 깎는다. 추격만 쫓다가 미션 방을 비우면 손해라는 신호다.
        [SerializeField]
        private float _escapePenalty = 1f;

        // 미션이 하나 완료될 때마다 깎는다. 탈출(10판에 1번)보다 훨씬 자주 와서 "미션 방을 지켜라"를 빨리 배운다.
        [SerializeField]
        private float _missionPenalty = 0.25f;

        // 쫓기만 하는 것과 잡는 것을 구분한다. 크면 한 명만 집요하게 쫓으니 작게 둔다.
        [SerializeField]
        private float _hitReward = 0.5f;

        [SerializeField]
        private float _killReward = 1f;

        // 고른 방이 맞았을 때 준다: 그 방에 순찰로 도착했거나 가는 길에 추격이 시작된 순간, 고른 방과 같은 층 이 거리 안에
        // 산 플레이어가 있으면 한 번. 방에 사람이 있으면 대개 도착 전에 먼저 보고 쫓으므로 추격 시작도 함께 본다.
        // 추격·타격 보상은 방을 고른 뒤의 규칙에서 나와 무작위로 골라도 비슷하게 받는다(room-v005).
        // 이 보상만 "어느 방을 골랐나"에 바로 달려 있다. 플레이어 위치는 보상 계산에만 쓰고 관측에는 넣지 않는다.
        [SerializeField]
        private float _roomHitReward = 0.5f;

        [SerializeField]
        private float _roomHitRadius = 10f;

        // 끄면 미션 관측 자리를 0으로 채운다(관측 크기는 그대로). 관측 유무의 효과를 비교할 때 쓴다.
        [SerializeField]
        private bool _useMissionObservations = true;

        private readonly bool[] _slotHasMission = new bool[Slots];
        private readonly bool[] _slotMissionActive = new bool[Slots];
        private readonly List<Vector3> _missionSpots = new List<Vector3>();
        private readonly Queue<(Vector3 Position, float Time)> _workNoises =
            new Queue<(Vector3 Position, float Time)>();

        [Header("행동 확장(S15P31E107-356). 끄면 행동 마스크로 막아 1차 모델과 같은 행동만 한다")]
        [SerializeField]
        private bool _useAmbush = true;

        // 두 번째 행동 가지의 선택지. 0이면 평소처럼 잠깐 둘러보고 떠난다.
        [SerializeField]
        private float[] _ambushSeconds = { 0f, 30f, 60f };

        [SerializeField]
        private bool _useMimic = true;

        // 흉내는 공짜가 아니다. 남발을 막는 비용과, 흉내 뒤 이 시간 안에 추격이 시작되면 주는 보너스.
        [SerializeField]
        private float _mimicCost = 0.1f;

        [SerializeField]
        private float _mimicChaseBonus = 0.5f;

        [SerializeField]
        private float _mimicWindow = 60f;

        private float _lastMimicTime = float.NegativeInfinity;

        [Header("재추격. 같은 대상을 놓쳤다 곧 다시 쫓는 건 새 조우가 아니므로 추격 보상을 줄인다")]
        [SerializeField]
        private float _rechaseWindow = 30f;

        [SerializeField, Range(0f, 1f)]
        private float _rechaseScale = 0.25f;

        private MonsterTarget _lastChased;

        [Header("환풍구 선택(S15P31E107-357). 끄면 규칙(Rule)만 허용한다")]
        [SerializeField]
        private bool _useVentChoice = true;

        private readonly float[] _ventRouteLengths = new float[Slots];
        private readonly bool[] _slotWalkable = new bool[Slots];

        // 씬 확인용. 켜면 Heuristic이 매복·흉내·환풍구를 무작위로 섞어 동작을 볼 수 있다. 학습에는 쓰지 않는다.
        [SerializeField]
        private bool _heuristicExplores;

        private readonly MonsterWaypoint[] _slots = new MonsterWaypoint[Slots];
        private readonly float[] _pathLengths = new float[Slots];
        private readonly List<MonsterWaypoint> _sorted = new List<MonsterWaypoint>();
        private readonly Dictionary<MonsterWaypoint, Queue<float>> _noiseTimes =
            new Dictionary<MonsterWaypoint, Queue<float>>();
        private readonly Dictionary<MonsterWaypoint, float> _lastVisit =
            new Dictionary<MonsterWaypoint, float>();
        private readonly Queue<MonsterWaypoint> _recentPicks = new Queue<MonsterWaypoint>();

        private MonsterBrain _brain;
        private NavMeshPath _path;
        private bool _initialized;
        private Action<PatrolChoice> _chosen;
        private MonsterWaypoint _pickedRoom;
        private float _lastDecisionTime = -1f;
        private float _lastChaseTime = -1f;
        private bool _hadEarlyChase;

        // 판 종료 로그용. 괴물은 판마다 새로 만들어지므로 따로 초기화하지 않는다.
        public int DecisionCount { get; private set; }
        public int ChaseCount { get; private set; }
        public int HitCount { get; private set; }
        public int KillCount { get; private set; }
        public int MissionPenaltyCount { get; private set; }
        public int MimicCount { get; private set; }
        public int AmbushCount { get; private set; }
        public int VentChoiceCount { get; private set; }
        public int WalkChoiceCount { get; private set; }
        public int RechaseCount { get; private set; }
        public int RoomHitCount { get; private set; }

        public override void Initialize()
        {
            _initialized = true;
            _brain = GetComponent<MonsterBrain>();
            _path = new NavMeshPath();

            // 학습 서버에서 yaml의 environment_parameters로 보상을 바꿔 가며 비교한다. 없으면 Inspector 값.
            EnvironmentParameters parameters = Academy.Instance.EnvironmentParameters;
            _missionPenalty = parameters.GetWithDefault("mission_penalty", _missionPenalty);
            _hitReward = parameters.GetWithDefault("hit_reward", _hitReward);
            _killReward = parameters.GetWithDefault("kill_reward", _killReward);
            _escapePenalty = parameters.GetWithDefault("escape_penalty", _escapePenalty);
            _useMissionObservations =
                parameters.GetWithDefault("mission_obs", _useMissionObservations ? 1f : 0f) > 0.5f;
            _useAmbush = parameters.GetWithDefault("ambush", _useAmbush ? 1f : 0f) > 0.5f;
            _useMimic = parameters.GetWithDefault("mimic", _useMimic ? 1f : 0f) > 0.5f;
            _mimicCost = parameters.GetWithDefault("mimic_cost", _mimicCost);
            _mimicChaseBonus = parameters.GetWithDefault("mimic_chase_bonus", _mimicChaseBonus);
            _useVentChoice =
                parameters.GetWithDefault("vent_choice", _useVentChoice ? 1f : 0f) > 0.5f;
            _rechaseScale = parameters.GetWithDefault("rechase_scale", _rechaseScale);
            _roomHitReward = parameters.GetWithDefault("room_hit_reward", _roomHitReward);

            NetworkManager network = NetworkManager.Singleton;

            // 게임에서는 방 고르기만 맡긴다. 매복·환풍구는 1단계 모델이 배우지 않아 아무렇게나 고르고(방에서 30·60초 서 있기),
            // 흉내는 MonsterVoiceMimic이 규칙(확률·쿨다운)으로 낸다. 해당 단계를 학습한 모델로 비교한 뒤에 켠다.
            if (network != null && network.IsListening)
            {
                _useAmbush = false;
                _useMimic = false;
                _useVentChoice = false;
            }

            BehaviorParameters behavior = GetComponent<BehaviorParameters>();
            Debug.Log(
                $"[MonsterAgent] 모델 {(behavior.Model != null ? behavior.Model.name : "없음(Heuristic)")}, "
                    + $"동작 {behavior.BehaviorType}, 관측 {behavior.BrainParameters.VectorObservationSize}"
            );
        }

        // 괴물 판단은 서버에서만 돌고, 게임에서 규칙 순찰을 쓰면 에이전트는 할 일이 없다.
        // OnEnable 전에 꺼야 ML-Agents 초기화가 시작되지 않는다. Initialize() 안에서 끄면
        // 관측 센서가 생기기 전에 OnDisable이 마지막 관측을 모으다 NullReferenceException이 난다.
        // Unity는 여기서 꺼도 OnDisable을 한 번 부르므로 OnDisable 쪽에서 초기화 여부를 본다.
        protected override void Awake()
        {
            base.Awake();
            GetComponent<BehaviorParameters>().BrainParameters.VectorObservationSize =
                ObservationSize;

            NetworkManager network = NetworkManager.Singleton;
            bool client = network != null && network.IsListening && !network.IsServer;
            if (client || !GetComponent<MonsterBrain>().UsesLearnedRoomChoice)
            {
                enabled = false;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            GetComponent<MonsterHearing>().Heard += OnHeard;
            MonsterBrain brain = GetComponent<MonsterBrain>();
            brain.NoiseHeard += OnNoiseHeard;
            brain.RoomChecked += OnRoomChecked;
            brain.ChaseStarted += OnChaseStarted;
            brain.TargetHit += OnTargetHit;
            brain.TargetKilled += OnTargetKilled;
        }

        protected override void OnDisable()
        {
            // Awake에서 꺼진 에이전트는 ML-Agents 초기화가 없었다. base.OnDisable은 센서 목록이 null이라 터진다.
            if (!_initialized)
            {
                return;
            }

            GetComponent<MonsterHearing>().Heard -= OnHeard;
            MonsterBrain brain = GetComponent<MonsterBrain>();
            brain.TargetHit -= OnTargetHit;
            brain.TargetKilled -= OnTargetKilled;
            brain.NoiseHeard -= OnNoiseHeard;
            brain.RoomChecked -= OnRoomChecked;
            brain.ChaseStarted -= OnChaseStarted;
            base.OnDisable();
        }

        public void Choose(IReadOnlyList<MonsterWaypoint> rooms, Action<PatrolChoice> chosen)
        {
            FillSlots(rooms);
            _chosen = chosen;
            if (_lastDecisionTime >= 0f)
            {
                AddReward(-_timePenaltyPerSecond * (Time.time - _lastDecisionTime));
            }

            _lastDecisionTime = Time.time;
            RequestDecision();
        }

        // 관심도 높은 방 4개, 나머지 중 경로가 짧은 방 4개. 모자라면 빈 칸으로 두고 행동 마스크로 막는다.
        private void FillSlots(IReadOnlyList<MonsterWaypoint> rooms)
        {
            Array.Clear(_slots, 0, Slots);
            _sorted.Clear();
            _sorted.AddRange(rooms);
            _sorted.Sort((a, b) => b.Interest.CompareTo(a.Interest));

            int filled = 0;
            for (int i = 0; i < _sorted.Count && filled < ByInterest; i++)
            {
                if (_sorted[i].Interest > 0f)
                {
                    _slots[filled++] = _sorted[i];
                }
            }

            _sorted.RemoveAll(room => Array.IndexOf(_slots, room) >= 0);
            _sorted.Sort((a, b) => PathLength(a).CompareTo(PathLength(b)));
            for (int i = 0; i < _sorted.Count && filled < Slots; i++)
            {
                _slots[filled++] = _sorted[i];
            }

            for (int i = 0; i < Slots; i++)
            {
                _pathLengths[i] = _slots[i] != null ? PathLength(_slots[i]) : MaxPathLength;
                _slotWalkable[i] = _slots[i] != null && IsWalkable(_slots[i]);
                _ventRouteLengths[i] =
                    _slots[i] != null ? _brain.VentRouteLength(_slots[i].Position) : -1f;
            }

            FillMissionSlots(rooms);
        }

        private bool IsWalkable(MonsterWaypoint room)
        {
            return NavMesh.CalculatePath(transform.position, room.Position, NavMesh.AllAreas, _path)
                && _path.status == NavMeshPathStatus.PathComplete;
        }

        // 후보 방마다 미션 자리가 있는지, 괴물이 그 자리에서 작업 소리를 최근 들었는지. 미션 자리는 가장 가까운 방에 속한 것으로 본다.
        // 자리 목록은 학습 씬이면 TrainingMatch의 역할 자리, 게임이면 스폰된 Mission의 위치다. 두 쪽이 같은 규칙으로 계산해야
        // 학습 때 본 입력과 게임에서 받는 입력이 같다.
        private void FillMissionSlots(IReadOnlyList<MonsterWaypoint> rooms)
        {
            Array.Clear(_slotHasMission, 0, Slots);
            Array.Clear(_slotMissionActive, 0, Slots);
            if (!_useMissionObservations)
            {
                return;
            }

            CollectMissionSpots();
            foreach (Vector3 spot in _missionSpots)
            {
                int slot = Array.IndexOf(_slots, NearestRoom(rooms, spot));
                if (slot < 0)
                {
                    continue;
                }

                _slotHasMission[slot] = true;
                if (HeardWorkNear(spot))
                {
                    _slotMissionActive[slot] = true;
                }
            }
        }

        private void CollectMissionSpots()
        {
            _missionSpots.Clear();
            TrainingMatch match = TrainingMatch.Current;
            if (match != null)
            {
                foreach (TrainingMission mission in match.Missions)
                {
                    if (mission.Completed)
                    {
                        continue;
                    }

                    foreach (TrainingRole role in mission.Roles)
                    {
                        if (!role.Done)
                        {
                            _missionSpots.Add(role.Position);
                        }
                    }
                }

                return;
            }

            foreach (Mission mission in Mission.All)
            {
                if (mission != null && !mission.IsCompleted)
                {
                    _missionSpots.Add(mission.transform.position);
                }
            }
        }

        private bool HeardWorkNear(Vector3 spot)
        {
            while (_workNoises.Count > 0 && Time.time - _workNoises.Peek().Time > WorkNoiseWindow)
            {
                _workNoises.Dequeue();
            }

            foreach ((Vector3 position, float _) in _workNoises)
            {
                if ((position - spot).sqrMagnitude <= WorkNoiseRadius * WorkNoiseRadius)
                {
                    return true;
                }
            }

            return false;
        }

        // 발소리·목소리는 미션 작업 소리가 아니다. 기계·전화·경보만 남긴다.
        private void OnHeard(NoiseEvent noise)
        {
            if (
                noise.Type == NoiseType.Machine
                || noise.Type == NoiseType.PhoneRing
                || noise.Type == NoiseType.PhoneCall
                || noise.Type == NoiseType.Alarm
            )
            {
                _workNoises.Enqueue((noise.Position, Time.time));
            }
        }

        private static MonsterWaypoint NearestRoom(
            IReadOnlyList<MonsterWaypoint> rooms,
            Vector3 position
        )
        {
            MonsterWaypoint nearest = null;
            float best = float.MaxValue;
            foreach (MonsterWaypoint room in rooms)
            {
                float distance = (room.Position - position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = room;
                }
            }

            return nearest;
        }

        // 다른 층처럼 NavMesh 경로가 끊긴 방은 직선거리로 대신한다.
        private float PathLength(MonsterWaypoint room)
        {
            if (
                !NavMesh.CalculatePath(transform.position, room.Position, NavMesh.AllAreas, _path)
                || _path.status != NavMeshPathStatus.PathComplete
            )
            {
                return Vector3.Distance(transform.position, room.Position);
            }

            float length = 0f;
            Vector3[] corners = _path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return length;
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            // 후보 칸마다 9개 × 8칸 = 72
            for (int i = 0; i < Slots; i++)
            {
                MonsterWaypoint room = _slots[i];
                if (room == null)
                {
                    sensor.AddObservation(new float[SlotObservations]);
                    continue;
                }

                sensor.AddObservation(Mathf.Clamp01(_pathLengths[i] / MaxPathLength));
                sensor.AddObservation(
                    _brain.Settings.FloorOf(room.Position) == _brain.Floor ? 1f : 0f
                );
                sensor.AddObservation(room.Interest / _brain.Settings.MaxInterest);
                sensor.AddObservation(Mathf.Clamp01(RecentNoiseCount(room) / NoiseCountScale));
                sensor.AddObservation(
                    _lastVisit.TryGetValue(room, out float visited)
                        ? Mathf.Clamp01((Time.time - visited) / VisitScale)
                        : 1f
                );
                sensor.AddObservation(_slotHasMission[i] ? 1f : 0f);
                sensor.AddObservation(_slotMissionActive[i] ? 1f : 0f);
                // 환풍구로 가는 길이(없으면 1)와 걸어서 갈 수 있는지.
                sensor.AddObservation(
                    _ventRouteLengths[i] >= 0f
                        ? Mathf.Clamp01(_ventRouteLengths[i] / MaxPathLength)
                        : 1f
                );
                sensor.AddObservation(_slotWalkable[i] ? 1f : 0f);
            }

            // 공통 5개. 달리는 구간이면 같은 거리도 빨리 닿고 환풍구 6초가 상대적으로 비싸다.
            sensor.AddObservation(_brain.IsPatrolRunning ? 1f : 0f);
            sensor.AddObservation(Mathf.Clamp01((Time.time - _brain.AppearedTime) / EpisodeScale));
            sensor.AddObservation(AliveTargets() / PlayerCount);
            sensor.AddObservation(
                _lastChaseTime >= 0f ? Mathf.Clamp01((Time.time - _lastChaseTime) / ChaseScale) : 1f
            );
            sensor.AddObservation(MissionProgress());
        }

        // 완료/목표. 학습 씬은 TrainingMatch, 게임은 MissionDirector에서 읽는다.
        private float MissionProgress()
        {
            if (!_useMissionObservations)
            {
                return 0f;
            }

            TrainingMatch match = TrainingMatch.Current;
            if (match != null)
            {
                return match.Target > 0
                    ? Mathf.Clamp01(match.CompletedCount / (float)match.Target)
                    : 0f;
            }

            MissionDirector director = MissionDirector.Instance;
            if (director == null || director.Target <= 0)
            {
                return 0f;
            }

            return Mathf.Clamp01(director.Completed / (float)director.Target);
        }

        // 학습 씬 진행자가 미션이 완료될 때 부른다.
        public void OnMissionCompleted()
        {
            MissionPenaltyCount++;
            AddReward(-_missionPenalty);
        }

        private void OnTargetHit()
        {
            HitCount++;
            AddReward(_hitReward);
        }

        private void OnTargetKilled()
        {
            KillCount++;
            AddReward(_killReward);
        }

        public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_slots[i] == null)
                {
                    actionMask.SetActionEnabled(0, i, false);
                }
            }

            // 꺼진 행동은 0(안 함)만 남긴다. 관측·행동 크기는 그대로라 같은 빌드로 비교할 수 있다.
            if (!_useAmbush)
            {
                for (int i = 1; i < _ambushSeconds.Length; i++)
                {
                    actionMask.SetActionEnabled(1, i, false);
                }
            }

            if (!_useMimic)
            {
                actionMask.SetActionEnabled(2, 1, false);
            }

            // 환풍구 가지는 방 가지와 독립이라 "어느 방이든 환풍구 경로가 있을 때"만 연다. 없는 방을 고르면 규칙대로 간다.
            bool anyVent = false;
            bool anyWalk = false;
            for (int i = 0; i < Slots; i++)
            {
                anyVent |= _slots[i] != null && _ventRouteLengths[i] >= 0f;
                anyWalk |= _slotWalkable[i];
            }

            actionMask.SetActionEnabled(3, 1, _useVentChoice && anyWalk);
            actionMask.SetActionEnabled(3, 2, _useVentChoice && anyVent);
        }

        // 시간 초과나 추격 시작으로 괴물이 이미 접은 결정은 실행되지 않으므로 세지도, 보상·벌점을 주지도 않는다.
        public override void OnActionReceived(ActionBuffers actions)
        {
            if (!_brain.IsAwaitingRoomChoice)
            {
                _chosen = null;
                return;
            }

            DecisionCount++;
            MonsterWaypoint room = _slots[actions.DiscreteActions[0]];
            if (room != null && _recentPicks.Contains(room))
            {
                AddReward(-_repeatPenalty);
            }

            _pickedRoom = room;
            _recentPicks.Enqueue(room);
            if (_recentPicks.Count > RecentPickMemory)
            {
                _recentPicks.Dequeue();
            }

            float ambush = _ambushSeconds[
                Mathf.Clamp(actions.DiscreteActions[1], 0, _ambushSeconds.Length - 1)
            ];
            bool mimic = actions.DiscreteActions[2] == 1;
            VentPreference vent = VentChoiceFor(actions.DiscreteActions[3], room);
            if (ambush > 0f)
            {
                AmbushCount++;
            }

            if (mimic)
            {
                MimicCount++;
                _lastMimicTime = Time.time;
                AddReward(-_mimicCost);
            }

            Action<PatrolChoice> chosen = _chosen;
            _chosen = null;
            chosen?.Invoke(
                new PatrolChoice
                {
                    Room = room,
                    AmbushSeconds = ambush,
                    MimicVoice = mimic,
                    Vent = vent,
                }
            );
        }

        // 고른 방에 그 선택이 불가능하면(걸어갈 수 없음·환풍구 없음) 규칙대로 간다.
        private VentPreference VentChoiceFor(int action, MonsterWaypoint room)
        {
            int slot = Array.IndexOf(_slots, room);
            if (action == 1 && slot >= 0 && _slotWalkable[slot])
            {
                WalkChoiceCount++;
                return VentPreference.Walk;
            }

            if (action == 2 && slot >= 0 && _ventRouteLengths[slot] >= 0f)
            {
                VentChoiceCount++;
                return VentPreference.Vent;
            }

            return VentPreference.Rule;
        }

        // 학습 없이 씬을 확인할 때: 관심도가 가장 높은 칸, 없으면 무작위 칸.
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            ActionSegment<int> discrete = actionsOut.DiscreteActions;
            int best = -1;
            for (int i = 0; i < Slots; i++)
            {
                if (
                    _slots[i] != null
                    && _slots[i].Interest > 0f
                    && (best < 0 || _slots[i].Interest > _slots[best].Interest)
                )
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                int count = 0;
                while (count < Slots && _slots[count] != null)
                {
                    count++;
                }

                best = UnityEngine.Random.Range(0, Mathf.Max(1, count));
            }

            discrete[0] = best;
            discrete[1] = _heuristicExplores
                ? UnityEngine.Random.Range(0, _ambushSeconds.Length)
                : 0;
            discrete[2] = _heuristicExplores && UnityEngine.Random.value < 0.3f ? 1 : 0;
            discrete[3] = _heuristicExplores ? UnityEngine.Random.Range(0, 3) : 0;
        }

        // 판이 탈출로 끝날 때 진행자가 부른다. 그 뒤 EndEpisode가 온다.
        public void OnBotsEscaped(int count)
        {
            AddReward(-_escapePenalty * count);
        }

        private void OnChaseStarted()
        {
            ChaseCount++;
            MonsterTarget target = _brain.Chased;
            float reward = _chaseReward;
            if (
                target != null
                && target == _lastChased
                && Time.time - _brain.ChaseEndedTime <= _rechaseWindow
            )
            {
                RechaseCount++;
                reward *= _rechaseScale;
            }

            _lastChased = target;
            AddReward(reward);
            RewardPickedRoom();
            // 흉내 뒤 곧 추격이 시작되면 흉내가 먹힌 것으로 본다. 한 번만 준다.
            if (Time.time - _lastMimicTime <= _mimicWindow)
            {
                AddReward(_mimicChaseBonus);
                _lastMimicTime = float.NegativeInfinity;
            }

            if (!_hadEarlyChase && Time.time - _brain.AppearedTime <= _earlyChaseWindow)
            {
                _hadEarlyChase = true;
                AddReward(_earlyChaseReward);
            }

            _lastChaseTime = Time.time;
        }

        private void OnNoiseHeard(MonsterWaypoint room)
        {
            if (!_noiseTimes.TryGetValue(room, out Queue<float> times))
            {
                times = new Queue<float>();
                _noiseTimes.Add(room, times);
            }

            times.Enqueue(Time.time);
        }

        private void OnRoomChecked(MonsterWaypoint room)
        {
            _lastVisit[room] = Time.time;

            // 조사·수색으로 들른 방은 고른 방이 아니다. 순찰로 도착한 고른 방만 본다.
            if (room == _pickedRoom && _brain.State == MonsterState.Patrol)
            {
                RewardPickedRoom();
            }
        }

        // 고른 방 하나에 한 번만 판정한다. 추격이 먼 곳에서 시작됐으면 그 방은 틀린 것으로 끝난다.
        private void RewardPickedRoom()
        {
            if (_pickedRoom == null)
            {
                return;
            }

            if (HasAliveTargetNear(_pickedRoom.Position))
            {
                RoomHitCount++;
                AddReward(_roomHitReward);
            }

            _pickedRoom = null;
        }

        private bool HasAliveTargetNear(Vector3 position)
        {
            int floor = _brain.Settings.FloorOf(position);
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                Vector3 offset = target.Position - position;
                offset.y = 0f;
                if (
                    target.IsAlive
                    && _brain.Settings.FloorOf(target.Position) == floor
                    && offset.sqrMagnitude <= _roomHitRadius * _roomHitRadius
                )
                {
                    return true;
                }
            }

            return false;
        }

        private int RecentNoiseCount(MonsterWaypoint room)
        {
            if (!_noiseTimes.TryGetValue(room, out Queue<float> times))
            {
                return 0;
            }

            while (times.Count > 0 && Time.time - times.Peek() > NoiseWindow)
            {
                times.Dequeue();
            }

            return times.Count;
        }

        private static int AliveTargets()
        {
            int alive = 0;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (target.IsAlive)
                {
                    alive++;
                }
            }

            return alive;
        }
    }
}
