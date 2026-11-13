using FactoryEscape.Audio;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    public enum StalkerMode
    {
        Idle,
        Stalk,
        Listen,
        Lunge,
        Rest,
    }

    // FacilityStalker 전용. 소리를 낸 플레이어를 들린 발소리 지점만 따라 거리를 두고 미행하다가,
    // 큰 소리가 가까이서 나면 멈칫한 뒤 짧게 돌진한다. 돌진이 끝나면 지쳐 잠시 듣지 못한다.
    // MonsterBrain은 고치지 않는다. 미행·돌진 동안만 꺼 두고 직접 움직이며, 붙잡을 거리에 들어오면 다시 켜서 기존 추격·공격에 넘긴다.
    // 서버에서만 동작한다.
    [RequireComponent(typeof(MonsterBrain), typeof(MonsterVision), typeof(NavMeshAgent))]
    public sealed class MonsterStalker : MonoBehaviour
    {
        private const float RepathDistance = 0.5f;
        private const float RepathInterval = 0.2f;
        private const float TurnSpeed = 360f;
        private const float MinFollowBand = 1f;

        [SerializeField]
        private StalkerSettings _settings;

        // 이 괴물의 MonsterHearing과 같은 에셋을 넣는다. 미행 중에는 MonsterBrain이 꺼져 MonsterHearing이 듣지 않으므로 직접 판정한다.
        [SerializeField]
        private NoiseSettings _noiseSettings;

        private MonsterBrain _brain;
        private MonsterVision _vision;
        private NavMeshAgent _agent;

        private MonsterTarget _target;
        private Vector3 _trail;
        private float _lastHeardTime;
        private float _stalkStartTime;
        private float _modeTimeLeft;
        private float _deafUntil;
        private bool _following;

        private float _savedSpeed;
        private float _savedAcceleration;

        private Vector3 _destination;
        private float _nextRepathTime;

        public StalkerMode Mode { get; private set; }

        // 미행·멈칫·돌진 중인 표적. 지침·평소 상태에서는 없다.
        public MonsterTarget Target =>
            Mode == StalkerMode.Idle || Mode == StalkerMode.Rest ? null : _target;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _vision = GetComponent<MonsterVision>();
            _agent = GetComponent<NavMeshAgent>();
        }

        private void Start()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.IsServer)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            NoiseEvents.Emitted += OnNoise;
            _brain.TargetHit += OnTargetHit;
        }

        private void OnDisable()
        {
            NoiseEvents.Emitted -= OnNoise;
            _brain.TargetHit -= OnTargetHit;
        }

        // 때린 뒤에는 MonsterBrain이 평소처럼 쫓되, 맞고 달아나는 발소리로 다시 미행·돌진하지 않게 잠시 귀를 닫는다.
        private void OnTargetHit()
        {
            _deafUntil = Time.time + _settings.RestSeconds;
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (Time.time < _deafUntil || Mode == StalkerMode.Listen || Mode == StalkerMode.Rest)
            {
                return;
            }

            // 평소 상태에서는 MonsterBrain이 쫓는 중이거나 환풍구 안이면 끼어들지 않는다.
            if (
                Mode == StalkerMode.Idle
                && (!_brain.enabled || _brain.IsInVent || _brain.State == MonsterState.Chase)
            )
            {
                return;
            }

            if (!_noiseSettings.CanHear(noise, transform.position, _brain.Floor))
            {
                return;
            }

            // 플레이어가 내지 않은 소리(빈 부스 벨 등)는 MonsterHearing을 거쳐 평소처럼 조사한다.
            MonsterTarget source = FindSource(noise.Position, noise.Floor);
            if (source == null)
            {
                return;
            }

            if (Mode == StalkerMode.Idle)
            {
                BeginStalk(source);
            }
            else if (source != _target)
            {
                return;
            }

            _trail = noise.Position;
            _lastHeardTime = Time.time;
            if (
                Mode == StalkerMode.Stalk
                && _settings.IsLungeNoise(noise.Type)
                && HorizontalDistance(transform.position, noise.Position) <= _settings.LungeRange
            )
            {
                BeginListen();
            }
        }

        // 소리 위치 가까이 있던 산 플레이어를 그 소리를 낸 사람으로 본다. 이후 따라가는 곳은 소리 위치뿐이다.
        private MonsterTarget FindSource(Vector3 position, int floor)
        {
            MonsterTarget nearest = null;
            float nearestDistance = _settings.SourceRadius;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive || _brain.Settings.FloorOf(target.Position) != floor)
                {
                    continue;
                }

                float distance = HorizontalDistance(target.Position, position);
                if (distance <= nearestDistance)
                {
                    nearest = target;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        private void Update()
        {
            switch (Mode)
            {
                case StalkerMode.Stalk:
                    UpdateStalk();
                    break;
                case StalkerMode.Listen:
                    UpdateListen();
                    break;
                case StalkerMode.Lunge:
                    UpdateLunge();
                    break;
                case StalkerMode.Rest:
                    UpdateRest();
                    break;
            }
        }

        private void BeginStalk(MonsterTarget target)
        {
            _savedSpeed = _agent.speed;
            _savedAcceleration = _agent.acceleration;
            _brain.enabled = false;
            _target = target;
            _stalkStartTime = Time.time;
            _following = true;
            _agent.isStopped = false;
            _agent.speed = _settings.StalkSpeed;
            _nextRepathTime = 0f;
            Mode = StalkerMode.Stalk;
            Debug.Log($"[MonsterStalker] 미행 시작: {target.name}");
        }

        // 들린 발소리 지점에서 멀어지면 다가가고 가까워지면 멈춘다. 표적이 멈추면 소리가 끊겨 괴물도 그 자리에 선다.
        private void UpdateStalk()
        {
            if (!_target.IsAlive || Time.time - _lastHeardTime > _settings.LoseSeconds)
            {
                // 마지막 발소리 지점을 조사하면 숨죽이고 선 표적을 바로 찾아내므로, 선 자리 주변만 둘러본다.
                Debug.Log("[MonsterStalker] 표적 소리를 놓쳐 미행 종료");
                ReleaseAndLookAround();
                return;
            }

            if (TryHandOffVisible())
            {
                return;
            }

            // 오래 따라올수록 점점 가까이 붙는다. 소리를 끊어 놓치게 하지 않으면 결국 시야에 들어와 공격으로 넘어간다.
            float closeIn = Mathf.Clamp01((Time.time - _stalkStartTime) / _settings.CloseInSeconds);
            float near = Mathf.Lerp(_settings.FollowNear, _settings.ClosestFollowNear, closeIn);
            // 다시 걷기 시작하는 간격도 함께 좁혀 멈췄다 한 번에 붙지 않고 조금씩 다가오게 한다.
            float far =
                near
                + Mathf.Lerp(_settings.FollowFar - _settings.FollowNear, MinFollowBand, closeIn);
            float distance = HorizontalDistance(transform.position, _trail);

            // 발소리는 걸음마다 띄엄띄엄 나서 끝까지 붙어도 시야(3.5 m) 밖에 머문다. 다 따라붙었으면 멈칫한 뒤 덮친다.
            if (closeIn >= 1f && distance <= far)
            {
                BeginListen();
                return;
            }

            if (distance > far)
            {
                _following = true;
            }
            else if (distance <= near)
            {
                _following = false;
            }

            if (_following)
            {
                _agent.isStopped = false;
                MoveTo(_trail);
            }
            else
            {
                _agent.isStopped = true;
                FaceTowards(_trail);
            }
        }

        private void BeginListen()
        {
            Mode = StalkerMode.Listen;
            _modeTimeLeft = _settings.ListenSeconds;
            _agent.isStopped = true;
            Debug.Log($"[MonsterStalker] 멈칫 뒤 돌진 준비: {_trail}");
        }

        private void UpdateListen()
        {
            FaceTowards(_trail);
            _modeTimeLeft -= Time.deltaTime;
            if (_modeTimeLeft > 0f)
            {
                return;
            }

            Mode = StalkerMode.Lunge;
            _modeTimeLeft = _settings.LungeSeconds;
            _agent.isStopped = false;
            _agent.speed = _settings.LungeSpeed;
            _agent.acceleration = _settings.LungeAcceleration;
            _nextRepathTime = 0f;
            Debug.Log($"[MonsterStalker] 돌진 시작: {_settings.LungeSpeed:F1} m/s");
        }

        // 돌진 중 눈앞(짧은 시야)에 들어온 사람은 직접 쫓고, 붙잡을 거리면 기존 공격에 넘긴다.
        // 빠르게 달려 옆을 스치면 시야각 밖이 되므로, 붙잡을 거리 안이면 방향과 상관없이 넘긴다.
        private void UpdateLunge()
        {
            MonsterTarget touching = FindTouching();
            if (touching != null)
            {
                HandOff(touching);
                return;
            }

            MonsterTarget seen = _vision.FindVisibleTarget(out _);
            MoveTo(seen != null ? seen.Position : _trail);
            _modeTimeLeft -= Time.deltaTime;
            if (_modeTimeLeft > 0f)
            {
                return;
            }

            Mode = StalkerMode.Rest;
            _modeTimeLeft = _settings.RestSeconds;
            _agent.isStopped = true;
            Debug.Log("[MonsterStalker] 돌진 끝, 지쳐서 멈춤");
        }

        private void UpdateRest()
        {
            _modeTimeLeft -= Time.deltaTime;
            if (_modeTimeLeft <= 0f)
            {
                ReleaseAndLookAround();
            }
        }

        // 미행 중 짧은 시야에 들어온 사람은 바로 기존 추격에 넘긴다.
        private bool TryHandOffVisible()
        {
            MonsterTarget seen = _vision.FindVisibleTarget(out _);
            if (seen == null)
            {
                return false;
            }

            HandOff(seen);
            return true;
        }

        private MonsterTarget FindTouching()
        {
            int floor = _brain.Floor;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (
                    target.IsAlive
                    && _brain.Settings.FloorOf(target.Position) == floor
                    && HorizontalDistance(transform.position, target.Position)
                        <= _brain.Settings.AttackRange
                )
                {
                    return target;
                }
            }

            return null;
        }

        // MonsterBrain을 다시 켜고 그 사람을 본 것으로 알린다. 공격은 기존 추격이 한다.
        private void HandOff(MonsterTarget target)
        {
            Debug.Log($"[MonsterStalker] {target.name}을 기존 추격에 넘김");
            Release();
            _brain.ReportTargetVisible(target);
        }

        // 미행을 접은 자리 주변을 MonsterBrain의 평소 조사로 둘러보게 한다. 꺼 두기 전 상태(조사 목적지 등)가 남아 있으므로 새로 잡아 준다.
        private void ReleaseAndLookAround()
        {
            Release();
            _brain.HearNoise(transform.position);
        }

        private void Release()
        {
            _agent.speed = _savedSpeed;
            _agent.acceleration = _savedAcceleration;
            _agent.isStopped = false;
            _target = null;
            Mode = StalkerMode.Idle;
            _brain.enabled = true;
        }

        private void MoveTo(Vector3 destination)
        {
            if (
                Time.time < _nextRepathTime
                && (destination - _destination).sqrMagnitude < RepathDistance * RepathDistance
            )
            {
                return;
            }

            _destination = destination;
            _nextRepathTime = Time.time + RepathInterval;
            _agent.SetDestination(destination);
        }

        private void FaceTowards(Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                Quaternion.LookRotation(direction),
                TurnSpeed * Time.deltaTime
            );
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
