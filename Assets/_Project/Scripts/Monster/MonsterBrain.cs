using System.Collections.Generic;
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

        [SerializeField]
        private MonsterSettings _settings;

        private readonly List<MonsterWaypoint> _candidates = new List<MonsterWaypoint>();

        private NavMeshAgent _agent;
        private MonsterWaypoint _patrolWaypoint;
        private float _patrolPauseLeft;

        // 조사는 들은 소리 위치, 수색은 마지막 목격 위치.
        private Vector3 _focus;
        private bool _reachedFocus;
        private float _sweepTimeLeft;

        private MonsterTarget _chased;
        private float _lastSeenTime;
        private float _appearedTime;

        public MonsterState State { get; private set; }
        public MonsterTarget Chased => _chased;
        public int Floor => _settings.FloorOf(transform.position);

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
        }

        private void Start()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.IsServer)
            {
                _agent.enabled = false;
                enabled = false;
                return;
            }

            _appearedTime = Time.time;
            EnterPatrol();
        }

        // 추격 중에는 소리보다 눈에 보이는 플레이어를 우선한다.
        public void HearNoise(Vector3 position)
        {
            if (State == MonsterState.Chase)
            {
                return;
            }

            _focus = position;
            EnterSweep(MonsterState.Investigate, _settings.InvestigateSpeed);
        }

        // 시각 감지가 플레이어를 보고 있는 동안 매 프레임 호출한다.
        public void ReportTargetVisible(MonsterTarget target)
        {
            if (!target.IsAlive)
            {
                return;
            }

            _chased = target;
            _lastSeenTime = Time.time;
            _focus = target.Position;
            if (State != MonsterState.Chase)
            {
                State = MonsterState.Chase;
                _agent.speed = _settings.ChaseSpeed;
            }
        }

        private void Update()
        {
            switch (State)
            {
                case MonsterState.Patrol:
                    UpdatePatrol();
                    break;
                case MonsterState.Investigate:
                    UpdateSweep(_settings.InvestigateRadius);
                    break;
                case MonsterState.Chase:
                    UpdateChase();
                    break;
                case MonsterState.Search:
                    UpdateSweep(_settings.SearchRadius);
                    break;
            }
        }

        private void EnterPatrol()
        {
            State = MonsterState.Patrol;
            _agent.speed = _settings.PatrolSpeed;
            _chased = null;
            MoveToNextWaypoint();
        }

        private void UpdatePatrol()
        {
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
                _patrolPauseLeft = _settings.PatrolPause;
            }
        }

        private void MoveToNextWaypoint()
        {
            _patrolPauseLeft = 0f;
            _patrolWaypoint = PickPatrolWaypoint();
            if (_patrolWaypoint != null)
            {
                _agent.SetDestination(_patrolWaypoint.Position);
            }
        }

        private MonsterWaypoint PickPatrolWaypoint()
        {
            int floor = Floor;

            // 등장 초반에는 플레이어가 있는 방을 자주 골라 첫 조우를 만든다. 누구에게 갈지는 고정하지 않는다.
            if (
                Time.time - _appearedTime < _settings.EarlyEncounterDuration
                && Random.value < _settings.EarlyEncounterChance
            )
            {
                MonsterWaypoint playerRoom = WaypointNearRandomTarget();
                if (playerRoom != null && _settings.FloorOf(playerRoom.Position) == floor)
                {
                    return playerRoom;
                }
            }

            _candidates.Clear();
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                if (waypoint != _patrolWaypoint && _settings.FloorOf(waypoint.Position) == floor)
                {
                    _candidates.Add(waypoint);
                }
            }

            if (_candidates.Count == 0)
            {
                return null;
            }

            return _candidates[Random.Range(0, _candidates.Count)];
        }

        private MonsterWaypoint WaypointNearRandomTarget()
        {
            int aliveCount = 0;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (target.IsAlive)
                {
                    aliveCount++;
                }
            }

            if (aliveCount == 0)
            {
                return null;
            }

            int pick = Random.Range(0, aliveCount);
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (target.IsAlive && pick-- == 0)
                {
                    return NearestWaypoint(target.Position);
                }
            }

            return null;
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

        private void UpdateChase()
        {
            if (
                _chased == null
                || !_chased.IsAlive
                || Time.time - _lastSeenTime > _settings.ChaseMemory
            )
            {
                EnterSweep(MonsterState.Search, _settings.SearchSpeed);
                return;
            }

            // 시야에서 사라진 뒤 잠깐은 실제 위치를 계속 따라간다.
            _agent.SetDestination(_chased.Position);
        }

        private void EnterSweep(MonsterState state, float speed)
        {
            State = state;
            _agent.speed = speed;
            _chased = null;
            _reachedFocus = false;
            _sweepTimeLeft =
                state == MonsterState.Investigate
                    ? _settings.InvestigateDuration
                    : _settings.SearchDuration;
            _agent.SetDestination(_focus);
        }

        // 목표 위치에 도착한 뒤부터 정해진 시간 동안 주변을 돌아다닌다.
        private void UpdateSweep(float radius)
        {
            if (!_reachedFocus)
            {
                if (HasArrived())
                {
                    _reachedFocus = true;
                    WanderAround(_focus, radius);
                }

                return;
            }

            _sweepTimeLeft -= Time.deltaTime;
            if (_sweepTimeLeft <= 0f)
            {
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

        private bool HasArrived()
        {
            return !_agent.pathPending
                && _agent.remainingDistance <= _agent.stoppingDistance + ArrivalTolerance;
        }
    }
}
