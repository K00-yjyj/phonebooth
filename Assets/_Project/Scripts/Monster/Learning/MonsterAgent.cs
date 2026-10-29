using System;
using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    // 괴물이 순찰할 다음 방을 고르는 학습 에이전트(v1). 조사·추격·수색·공격은 MonsterBrain 규칙 그대로다.
    // 맵마다 방 수가 달라서 후보를 고정 8칸으로 줄여 넣는다. 설계: docs/development/monster-learning.md
    // Behavior Parameters: 이름 MonsterRoomChoice, 관측 43, 이산 행동 1개(크기 8).
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterAgent : Agent, IPatrolRoomChooser
    {
        public const int Slots = 8;
        private const int ByInterest = 4;
        private const int RecentPickMemory = 3;

        // 관측 정규화 기준. 넘으면 1로 자른다.
        private const float MaxPathLength = 120f;
        private const float NoiseWindow = 60f;
        private const float NoiseCountScale = 10f;
        private const float VisitScale = 300f;
        private const float ChaseScale = 300f;
        private const float EpisodeScale = 600f;
        private const float PlayerCount = 4f;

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

        // 봇이 탈출하면 한 명마다 깎는다. 추격만 쫓다가 미션 방을 비우면 손해라는 유일한 신호다.
        [SerializeField]
        private float _escapePenalty = 1f;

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
        private Action<MonsterWaypoint> _chosen;
        private float _lastDecisionTime = -1f;
        private float _lastChaseTime = -1f;
        private bool _hadEarlyChase;

        // 판 종료 로그용. 괴물은 판마다 새로 만들어지므로 따로 초기화하지 않는다.
        public int DecisionCount { get; private set; }
        public int ChaseCount { get; private set; }

        public override void Initialize()
        {
            _brain = GetComponent<MonsterBrain>();
            _path = new NavMeshPath();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            MonsterBrain brain = GetComponent<MonsterBrain>();
            brain.NoiseHeard += OnNoiseHeard;
            brain.RoomChecked += OnRoomChecked;
            brain.ChaseStarted += OnChaseStarted;
        }

        protected override void OnDisable()
        {
            MonsterBrain brain = GetComponent<MonsterBrain>();
            brain.NoiseHeard -= OnNoiseHeard;
            brain.RoomChecked -= OnRoomChecked;
            brain.ChaseStarted -= OnChaseStarted;
            base.OnDisable();
        }

        public void Choose(IReadOnlyList<MonsterWaypoint> rooms, Action<MonsterWaypoint> chosen)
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
            }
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
            // 후보 칸마다 5개 × 8칸 = 40
            for (int i = 0; i < Slots; i++)
            {
                MonsterWaypoint room = _slots[i];
                if (room == null)
                {
                    sensor.AddObservation(new float[5]);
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
            }

            // 공통 3개
            sensor.AddObservation(Mathf.Clamp01((Time.time - _brain.AppearedTime) / EpisodeScale));
            sensor.AddObservation(AliveTargets() / PlayerCount);
            sensor.AddObservation(
                _lastChaseTime >= 0f ? Mathf.Clamp01((Time.time - _lastChaseTime) / ChaseScale) : 1f
            );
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
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            DecisionCount++;
            MonsterWaypoint room = _slots[actions.DiscreteActions[0]];
            if (room != null && _recentPicks.Contains(room))
            {
                AddReward(-_repeatPenalty);
            }

            _recentPicks.Enqueue(room);
            if (_recentPicks.Count > RecentPickMemory)
            {
                _recentPicks.Dequeue();
            }

            Action<MonsterWaypoint> chosen = _chosen;
            _chosen = null;
            chosen?.Invoke(room);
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
        }

        // 판이 탈출로 끝날 때 진행자가 부른다. 그 뒤 EndEpisode가 온다.
        public void OnBotsEscaped(int count)
        {
            AddReward(-_escapePenalty * count);
        }

        private void OnChaseStarted()
        {
            ChaseCount++;
            AddReward(_chaseReward);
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
