using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 추격 모션 3번 Creepy Crawl·4번 Fast Creepy Crawl(MonsterCreepyCrawlTest의 같은 번호 모션).
    // Animator의 Creepy Crawl 상태(Mixamo Running Crawl)에 불규칙한 박자·멈칫·몰아 기기·고개 꺾기·머리 떨림·팔 지연을 덧씌운다.
    // 이동은 NavMeshAgent(추격 5.5m/s, 지치면 3m/s)가 그대로 맡고, 여기서는 팔다리 재생 속도만 실제 이동 속도에 맞춰 바꾼다.
    // 그래서 원본의 '완전히 멈춤'은 0.1~0.2초 몸이 굳는 연출로 줄였다(몸은 계속 움직인다).
    // 시작은 서버만(MonsterChasePicker), 박자·고개 꺾기 시각은 시작 시각·시드로 모든 피어가 같게 계산한다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class MonsterCreepyCrawl : NetworkBehaviour
    {
        private enum Mode : byte
        {
            Off,
            Creepy,
            Fast,
        }

        private static readonly int _crawlParameter = Animator.StringToHash("CreepyCrawl");
        private static readonly int _snapState = Animator.StringToHash("Snap");
        private const string HeadLayerName = "Head Snap";

        // 원본 3번: 팔다리 재생 2.2배, 1.8~3.5초마다 멈칫 뒤 0.35~0.8초 1.9배로 몰아 기기, 재생 속도 ±30% 흔들림.
        private const float LimbSpeed = 2.2f;
        private const float BurstScale = 1.9f;
        private const float FrozenAnimationSpeed = 0.04f;

        // 게임에서는 몸이 멈추지 않으므로 멈칫을 짧게 한다(원본 0.25~0.7초).
        private const float FreezeMin = 0.1f;
        private const float FreezeMax = 0.2f;

        // 원본 4번: 처음 1.5초는 3번 박자, 이후 팔다리 2.2 × 1.3배, ±25% 흔들림.
        private const float FastAfterSeconds = 1.5f;
        private const float FastLimbScale = 1.3f;

        // 원본 고개 꺾기 간격과 고개를 대상 쪽으로 돌리는 최대 각도.
        private const float LookLimitDegrees = 60f;
        private const float TargetEyeHeight = 1.5f;

        // 손·무릎·발이 이보다 바닥에 가까우면 골반을 올린다.
        private const float GroundClearance = 0.03f;

        // Running Crawl 클립이 재생 속도 1에서 나아가는 거리(m/s, 클립 averageSpeed). 실제 이동이 더 빠르면 팔다리를 그만큼 빨리 돌려 덜 미끄러지게 한다.
        [SerializeField, Min(0.1f)]
        private float _clipMetersPerSecond = 2.02f;

        private readonly NetworkVariable<Mode> _mode = new NetworkVariable<Mode>();
        private readonly NetworkVariable<double> _startedAt = new NetworkVariable<double>();
        private readonly NetworkVariable<int> _seed = new NetworkVariable<int>();

        private Animator _animator;
        private MonsterBrain _brain;
        private MonsterHandCrawl _handCrawl;
        private int _headLayer = -1;
        private Transform _head;
        private Transform _neck;
        private Transform _hips;
        private Transform _leftUpperArm;
        private Transform _rightLowerArm;
        private Transform[] _contacts;
        private Vector3 _faceLocal;
        private Vector3 _lastRoot;
        private float _rootSpeed;
        private float _hipsLift;

        // 시드로 만든 박자 일정. 지난 시간이 늘어날 때마다 앞으로만 넘긴다.
        private System.Random _schedule;
        private float _nextFreezeAt;
        private float _freezeUntil;
        private float _burstUntil;
        private System.Random _snaps;
        private float _nextSnapAt;

        public bool IsCrawling => _mode.Value != Mode.Off;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _brain = GetComponent<MonsterBrain>();
            _handCrawl = GetComponent<MonsterHandCrawl>();
            _headLayer = _animator.GetLayerIndex(HeadLayerName);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _contacts = new[]
            {
                _animator.GetBoneTransform(HumanBodyBones.LeftHand),
                _animator.GetBoneTransform(HumanBodyBones.RightHand),
                _animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                _animator.GetBoneTransform(HumanBodyBones.RightFoot),
                _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                _hips,
                _head,
            };
        }

        public override void OnNetworkSpawn()
        {
            _mode.OnValueChanged += OnModeChanged;
            if (IsServer)
            {
                _brain.AttackStarted += Stop;
                _brain.BoothDoorOpening += Stop;
                _brain.VentEntered += OnVentEntered;
            }

            // 늦게 들어온 클라이언트는 이미 기는 중일 수 있다.
            if (_mode.Value != Mode.Off)
            {
                Begin();
            }
        }

        public override void OnNetworkDespawn()
        {
            _mode.OnValueChanged -= OnModeChanged;
            _brain.AttackStarted -= Stop;
            _brain.BoothDoorOpening -= Stop;
            _brain.VentEntered -= OnVentEntered;
        }

        // MonsterChasePicker가 추격 시작 때 서버에서 부른다.
        public void ServerBegin(bool fast)
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }

            _seed.Value = Random.Range(1, int.MaxValue);
            _startedAt.Value = NetworkManager.ServerTime.Time;
            _mode.Value = fast ? Mode.Fast : Mode.Creepy;
        }

        private void OnVentEntered(MonsterVent vent)
        {
            Stop();
        }

        private void Stop()
        {
            if (IsServer && _mode.Value != Mode.Off)
            {
                _mode.Value = Mode.Off;
            }
        }

        private void OnModeChanged(Mode previous, Mode current)
        {
            if (current != Mode.Off)
            {
                Begin();
            }
            else
            {
                End();
            }
        }

        private void Begin()
        {
            _schedule = new System.Random(_seed.Value);
            _snaps = new System.Random(_seed.Value ^ 0x5f3759df);
            _nextFreezeAt = Range(_schedule, 1.2f, 2.5f);
            _freezeUntil = 0f;
            _burstUntil = 0f;
            _nextSnapAt = Range(_snaps, 0.8f, 1.8f);
            // 믹사모 머리 뼈의 forward는 얼굴 방향이 아니라서, 시작 자세의 얼굴 방향을 뼈 기준으로 저장한다.
            _faceLocal = Quaternion.Inverse(_head.rotation) * transform.forward;
            _lastRoot = transform.position;
            _rootSpeed = 0f;
            _hipsLift = 0f;
            if (_headLayer >= 0)
            {
                _animator.SetLayerWeight(_headLayer, 1f);
            }
        }

        private void End()
        {
            _animator.speed = 1f;
            if (_headLayer >= 0)
            {
                _animator.SetLayerWeight(_headLayer, 0f);
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                if (_mode.Value != Mode.Off && _brain.State != MonsterState.Chase)
                {
                    Stop();
                }

                // NetworkAnimator가 이 값을 클라이언트에 복사해 모든 피어가 Creepy Crawl 상태로 넘어간다.
                _animator.SetBool(_crawlParameter, _mode.Value != Mode.Off);
            }

            if (_mode.Value == Mode.Off)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector3 step = transform.position - _lastRoot;
            _lastRoot = transform.position;
            step.y = 0f;
            if (deltaTime > 0f)
            {
                _rootSpeed = Mathf.Lerp(
                    _rootSpeed,
                    step.magnitude / deltaTime,
                    1f - Mathf.Exp(-10f * deltaTime)
                );
            }

            float elapsed = (float)(NetworkManager.ServerTime.Time - _startedAt.Value);
            _animator.speed = Tempo(elapsed);
            UpdateHeadSnap(elapsed);
        }

        // 팔다리 재생 속도. 바닥을 짚는 손발이 실제 이동보다 느리게 돌지 않게, 원본 배율과 이동 속도 중 큰 쪽을 기준으로 한다.
        private float Tempo(float elapsed)
        {
            float stride = Mathf.Max(LimbSpeed, _rootSpeed / _clipMetersPerSecond);
            if (_mode.Value == Mode.Fast && elapsed >= FastAfterSeconds)
            {
                float jitter = 1f + (Mathf.PerlinNoise(elapsed * 3f, 7.3f) - 0.5f) * 0.5f;
                return stride * FastLimbScale * jitter;
            }

            // 불규칙한 박자로 멈칫했다가, 멈춘 뒤에는 짧게 몰아서 기어 나온다.
            if (elapsed >= _nextFreezeAt && elapsed >= _freezeUntil && elapsed >= _burstUntil)
            {
                _freezeUntil = elapsed + Range(_schedule, FreezeMin, FreezeMax);
                _burstUntil = _freezeUntil + Range(_schedule, 0.35f, 0.8f);
                _nextFreezeAt = elapsed + Range(_schedule, 1.8f, 3.5f);
            }

            if (elapsed < _freezeUntil)
            {
                return FrozenAnimationSpeed;
            }

            float wobble = 1f + (Mathf.PerlinNoise(elapsed * 1.7f, 2.1f) - 0.5f) * 0.6f;
            float burst = elapsed < _burstUntil ? BurstScale : 1f;
            return stride * wobble * burst;
        }

        // 기는 동안 불규칙한 간격으로 고개만 옆으로 확 꺾인다(머리 전용 레이어).
        private void UpdateHeadSnap(float elapsed)
        {
            if (_headLayer < 0 || elapsed < _nextSnapAt)
            {
                return;
            }

            _animator.Play(_snapState, _headLayer, 0.12f);
            _nextSnapAt = elapsed + Range(_snaps, 1.4f, 3.2f);
        }

        // Animator가 뼈를 쓴 뒤 덮어써야 고개 흔들림·비대칭이 매 프레임 유지된다.
        private void LateUpdate()
        {
            if (!IsSpawned || _mode.Value == Mode.Off)
            {
                return;
            }

            float time = (float)(NetworkManager.ServerTime.Time - _startedAt.Value);
            if (_handCrawl != null && _handCrawl.TryGetChasedEye(out Vector3 eye))
            {
                // 쫓는 플레이어 눈높이를 향해 고개를 들되 최대 60°까지만 돌린다.
                Vector3 toTarget = eye - _head.position;
                Vector3 face = _head.rotation * _faceLocal;
                Quaternion look = Quaternion.FromToRotation(face, toTarget.normalized);
                look = Quaternion.RotateTowards(Quaternion.identity, look, LookLimitDegrees);
                _neck.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.5f) * _neck.rotation;
                _head.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.4f) * _head.rotation;
            }

            float twitch = Mathf.PerlinNoise(time * 9f, 0.4f) - 0.5f;
            float roll = Mathf.PerlinNoise(time * 2.3f, 5.1f) - 0.5f;
            _head.localRotation *= Quaternion.Euler(twitch * 16f, twitch * 10f, roll * 30f);

            float lag = Mathf.PerlinNoise(time * 1.3f, 9.7f) - 0.5f;
            _leftUpperArm.localRotation *= Quaternion.Euler(0f, lag * 16f, lag * 12f);
            float bend = Mathf.PerlinNoise(time * 4.1f, 3.3f) - 0.5f;
            _rightLowerArm.localRotation *= Quaternion.Euler(0f, bend * 14f, 0f);

            KeepAboveGround();
        }

        // 루트(NavMeshAgent·NetworkTransform)는 건드리지 않고, 손·무릎·발이 바닥 아래로 내려가면 골반만 그만큼 올린다.
        private void KeepAboveGround()
        {
            float lowest = float.PositiveInfinity;
            foreach (Transform bone in _contacts)
            {
                lowest = Mathf.Min(lowest, bone.position.y);
            }

            // Animator가 매 프레임 골반을 다시 쓰므로 lowest는 올리기 전 높이다.
            float below = transform.position.y + GroundClearance - lowest;
            // 파고드는 쪽은 바로 올리고, 내려갈 때만 부드럽게 따라간다.
            float target = Mathf.Max(0f, below);
            _hipsLift =
                target > _hipsLift ? target : Mathf.Lerp(_hipsLift, target, 10f * Time.deltaTime);
            _hips.position += Vector3.up * _hipsLift;
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
