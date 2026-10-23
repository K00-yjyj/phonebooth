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
        private const float StareHold = 0.2f;

        // 이보다 느리면 서 있던 것으로 보고 도주 방향을 쓰지 않는다. 앞선 지점은 이 거리 안에서만 걸을 수 있는 곳을 찾는다.
        private const float MinLeadSpeed = 0.5f;
        private const float LeadSampleDistance = 2f;

        private enum VentTravel
        {
            None,
            WalkingToVent,
            Inside,
        }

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

        // 놓쳤을 때 어느 쪽으로 도망갔는지 짐작하는 데 쓴다. 직전 목격과의 위치 차이로 잰다.
        private Vector3 _lastSeenVelocity;
        private float _appearedTime;

        // 순찰·조사 중 다른 층으로 갈 때만 환풍구를 쓴다. 추격·수색은 계단(NavMesh)으로 간다.
        private VentTravel _ventTravel;
        private MonsterVent _entryVent;
        private MonsterVent _exitVent;
        private Vector3 _afterVent;
        private float _ventTimeLeft;
        private float _attackPauseLeft;

        // 알아채는 중에는 멈춰 서서 그쪽을 본다. 보고가 끊기면 잠시 뒤 하던 이동을 이어 간다.
        private Vector3 _starePoint;
        private float _stareTimeLeft;
        private Renderer[] _renderers;

        // 붙어 있으면 등장 초반 뒤의 순찰 방은 이쪽이 고른다. 고르는 동안 괴물은 제자리에서 기다린다.
        private IPatrolRoomChooser _roomChooser;
        private bool _awaitingRoom;

        // 공격 연출(애니메이션·소리)을 붙이는 곳.
        public event System.Action AttackStarted;

        // 학습 에이전트가 관측·보상에 쓴다. 소리가 난 방, 와서 확인한 방, 추격 시작.
        public event System.Action<MonsterWaypoint> NoiseHeard;
        public event System.Action<MonsterWaypoint> RoomChecked;
        public event System.Action ChaseStarted;

        // 환풍구에 들어갈 때·나올 때. 클라이언트 동기화(MonsterVentSync)가 받는다.
        public event System.Action<MonsterVent> VentEntered;
        public event System.Action<MonsterVent> VentExited;

        public MonsterState State { get; private set; }
        public MonsterTarget Chased => _chased;
        public int Floor => _settings.FloorOf(transform.position);
        public bool IsInVent => _ventTravel == VentTravel.Inside;
        public float AppearedTime => _appearedTime;
        public MonsterSettings Settings => _settings;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _renderers = GetComponentsInChildren<Renderer>();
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
            _roomChooser = GetComponent<IPatrolRoomChooser>();
            EnterPatrol();
        }

        // 들은 소리는 그 방의 관심도로 남긴다. 추격 중에는 소리보다 눈에 보이는 플레이어를 우선하되,
        // 놓친 직후 쫓던 플레이어 쪽에서 나는 소리는 계속 쫓는 근거가 된다. 환풍구 안에서는 듣지도 않고 나올 때까지 계획을 바꾸지 않는다.
        public void HearNoise(Vector3 position)
        {
            if (IsInVent)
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
                NoiseHeard?.Invoke(room);
            }

            if (State == MonsterState.Chase)
            {
                if (
                    _chased != null
                    && Time.time > _lastSeenTime
                    && (position - _chased.Position).sqrMagnitude
                        <= _settings.ChaseNoiseDistance * _settings.ChaseNoiseDistance
                )
                {
                    _lastSeenTime = Time.time;
                    _focus = position;
                }

                return;
            }

            // 벽 쪽 전화부스처럼 걸을 수 없는 위치의 소리는 가장 가까운 걸을 수 있는 지점을 조사한다.
            // 짐작한 지점 근처가 막혀 있으면 실제 소리 위치로, 거기도 없으면 갈 수 없는 소리로 보고 무시한다.
            if (
                !NavMesh.SamplePosition(
                    GuessNoisePosition(position),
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
        public void ReportTargetVisible(MonsterTarget target)
        {
            if (!target.IsAlive || IsInVent)
            {
                return;
            }

            _ventTravel = VentTravel.None;
            _lastSeenVelocity =
                _chased == target && Time.time > _lastSeenTime
                    ? (target.Position - _focus) / (Time.time - _lastSeenTime)
                    : Vector3.zero;
            _chased = target;
            _lastSeenTime = Time.time;
            _focus = target.Position;
            if (State != MonsterState.Chase)
            {
                State = MonsterState.Chase;
                _agent.speed = _settings.ChaseSpeed;
                _stareTimeLeft = 0f;
                _agent.isStopped = false;
                ChaseStarted?.Invoke();
            }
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
            if (UpdateStare())
            {
                return;
            }

            if (_ventTravel != VentTravel.None)
            {
                UpdateVentTravel();
                return;
            }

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

        private void EnterPatrol()
        {
            State = MonsterState.Patrol;
            _agent.speed = _settings.PatrolSpeed;
            _chased = null;
            MoveToNextWaypoint();
        }

        private void UpdatePatrol()
        {
            if (_awaitingRoom)
            {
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
                _patrolPauseLeft = _settings.PatrolPause;
                ForgetRoom(_patrolWaypoint);
            }
        }

        private void MoveToNextWaypoint()
        {
            _patrolPauseLeft = 0f;
            _awaitingRoom = false;
            if (
                _roomChooser != null
                && Time.time - _appearedTime >= _settings.EarlyEncounterDuration
            )
            {
                CollectPatrolRooms();
                if (_candidates.Count > 0)
                {
                    _awaitingRoom = true;
                    _agent.ResetPath();
                    _roomChooser.Choose(_candidates, OnRoomChosen);
                    return;
                }
            }

            _patrolWaypoint = PickPatrolWaypoint();
            if (_patrolWaypoint != null)
            {
                MoveTo(_patrolWaypoint.Position);
            }
        }

        // 고르는 사이에 소리를 듣거나 플레이어를 봐서 상태가 바뀌었으면 결과는 버린다.
        private void OnRoomChosen(MonsterWaypoint room)
        {
            if (!_awaitingRoom || State != MonsterState.Patrol)
            {
                return;
            }

            _awaitingRoom = false;
            _patrolWaypoint = room;
            if (room != null)
            {
                MoveTo(room.Position);
            }
        }

        private MonsterWaypoint PickPatrolWaypoint()
        {
            // 등장 초반에는 플레이어가 있는 방을 자주 골라 첫 조우를 만든다. 누구에게 갈지는 고정하지 않는다.
            if (
                Time.time - _appearedTime < _settings.EarlyEncounterDuration
                && Random.value < _settings.EarlyEncounterChance
            )
            {
                MonsterWaypoint playerRoom = WaypointNearRandomTarget();
                if (playerRoom != null && CanPatrolTo(playerRoom))
                {
                    return playerRoom;
                }
            }

            // 최근에 소리가 난 방일수록 자주 고른다. 가중치 = 1 + 관심도.
            CollectPatrolRooms();
            if (_candidates.Count == 0)
            {
                return null;
            }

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
            // 한 대 친 뒤 잠깐 멈춰 플레이어가 도망칠 틈을 준다. 없으면 붙은 채로 바로 두 번째 타격이 들어간다.
            if (_attackPauseLeft > 0f)
            {
                _attackPauseLeft -= Time.deltaTime;
                if (_attackPauseLeft > 0f)
                {
                    return;
                }

                _agent.isStopped = false;
            }

            if (
                _chased == null
                || !_chased.IsAlive
                || Time.time - _lastSeenTime > _settings.ChaseMemory
            )
            {
                _focus = LeadLastSeen();
                EnterSweep(MonsterState.Search, _settings.SearchSpeed);
                return;
            }

            if (IsInAttackRange(_chased))
            {
                _chased.ReceiveAttack();
                AttackStarted?.Invoke();
                _attackPauseLeft = _settings.AttackRecovery;
                _agent.isStopped = true;
                return;
            }

            // 시야에서 사라진 뒤 잠깐은 실제 위치를 계속 따라간다.
            _agent.SetDestination(_chased.Position);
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

        private bool IsInAttackRange(MonsterTarget target)
        {
            Vector3 offset = target.Position - transform.position;
            offset.y = 0f;
            return _settings.FloorOf(target.Position) == Floor
                && offset.sqrMagnitude <= _settings.AttackRange * _settings.AttackRange;
        }

        private void EnterSweep(MonsterState state, float speed)
        {
            _awaitingRoom = false;
            State = state;
            _agent.speed = speed;
            _chased = null;
            _reachedFocus = false;
            if (state == MonsterState.Investigate)
            {
                _sweepTimeLeft = _settings.InvestigateDuration;
                MoveTo(_focus);
            }
            else
            {
                _sweepTimeLeft = _settings.SearchDuration;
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
            _ventTravel = VentTravel.None;
            int targetFloor = _settings.FloorOf(destination);
            if (targetFloor != Floor)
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

        private void UpdateVentTravel()
        {
            if (_ventTravel == VentTravel.WalkingToVent)
            {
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
