using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물 단계(MonsterBrain.Stage) 3부터 추격이 시작될 때마다 서버가 기존 달리기(Run)와 HandCrawl 중 하나를 고른다.
    // HandCrawl: 서 있던 몸이 0.6초에 걸쳐 뒤로 뒤집히고, 허리를 활처럼 꺾고 거꾸로 매달린 머리로 추격 대상을 노려보며
    // 양손을 번갈아 짚고 기어온다. 이동(NavMeshAgent 5.5m/s)·회전·Animator는 그대로 두고 LateUpdate에서 뼈만 덮어쓴다.
    // 선택은 서버만 하고 NetworkVariable로 보낸다. 포즈는 모든 피어가 같은 규칙으로 각자 계산한다(중간 참가자 포함).
    // 공격·전화부스 문 열기·환풍구 진입·추격 종료 때 바로 끝내고 Animator 자세로 짧게 섞어 돌아간다.
    // 테스트 씬 MonsterCreepyCrawlTest 8번 HandCrawl의 포즈 수치를 옮긴 것이다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class MonsterHandCrawl : NetworkBehaviour
    {
        private const ulong NoTarget = ulong.MaxValue;

        // HumanTrait.MuscleName 순서.
        private const int SpineFrontBack = 0;
        private const int SpineLeftRight = 1;
        private const int SpineTwist = 2;
        private const int ChestFrontBack = 3;
        private const int ChestLeftRight = 4;
        private const int ChestTwist = 5;
        private const int UpperChestFrontBack = 6;
        private const int LeftUpperLegFrontBack = 21;
        private const int LeftLowerLegStretch = 24;
        private const int RightUpperLegFrontBack = 29;
        private const int RightLowerLegStretch = 32;
        private const int LeftForearmStretch = 42;
        private const int RightForearmStretch = 51;
        private const int LeftThumbStretched = 55;
        private const int RightThumbStretched = 75;
        private const int LeftIndexStretched = 59;
        private const int RightIndexStretched = 79;

        // 뒤집기: 몸 중심을 뒤로 70° 젖히고 돌려 배가 하늘을 보게 한다.
        private const float FlipSeconds = 0.6f;
        private const float FlipPitch = -70f;
        private const float LeanStart = 0.4f;
        private const float LeanRamp = 0.35f;

        // 뒤집힌 몸에서 양수가 가슴을 바닥 쪽으로 꺾는 아치다. 골반을 지지점으로 허리→가슴→윗가슴으로 갈수록 크게.
        private const float LeanSpine = 0.6f;
        private const float LeanChest = 0.85f;
        private const float LeanUpperChest = 1f;

        // 발목 뼈 높이 기준 접지(신발 메시가 5cm쯤 아래로 내려가는 것 포함)와, 아치로 낮아진 머리가 바닥을 뚫지 않도록 띄우는 높이.
        private const float FootBoneHeight = 0.08f;
        private const float BodyLift = 0.06f;

        // 기본 걸음 박자(회/초). 테스트 씬 기준 3.96회/초 × 1.15, 추격 속도가 훨씬 빨라 더 올린다.
        // 실제 박자는 이보다 느려지지 않고, 빠를 때는 손이 미끄러지지 않을 만큼 올린다(ApplyHandCrawl).
        private const float StepsPerSecond = 3.96f * 1.6f;

        // 손: 손목 뼈 높이, 드는 높이, 드는 손이 짚을 자리보다 더 앞으로 뻗는 거리.
        private const float HandWristHeight = 0.06f;
        private const float HandLiftHeight = 0.09f;
        private const float HandSwingReach = 0.08f;

        // 한 손이 딛는 동안 손이 중립 앞뒤로 움직일 수 있는 최대 거리. 팔 길이(0.5m) 안에서만 짚게 한다.
        private const float HandStanceRange = 0.16f;
        private const float FingerStretch = 0.6f;
        private const float FingerSpread = 0.35f;

        // 장갑 약지 끝·엄지가 손바닥보다 5~6cm 처져 있어 손끝을 수평에서 조금 든다.
        private const float FingerPitchUp = 15f;
        private const float WristTwistShare = 0.5f;

        // 머리: 몸처럼 거꾸로(정수리가 바닥 쪽) 뒤집힌 채 추격 대상(없거나 뒤쪽이면 진행 방향)을 노려본다.
        private const float HeadUpsideDownDegrees = 180f;

        // 목을 진행 방향으로 내밀고 이만큼 위로 든다(0=수평 앞, 1=수직 위). 머리가 가슴 밑에 숨어 얼굴이 가려지지 않게.
        private const float NeckRaise = 0.6f;
        private const float HeadBobDegrees = 10f;
        private const float LookTargetAngle = 60f;
        private const float LookFollow = 6f;
        private const float TargetEyeHeight = 1.5f;

        // 끝날 때 마지막 HandCrawl 자세에서 Animator 자세로 섞는 시간. 공격 선딜레이(0.25초)보다 짧아야 휘두르기가 보인다.
        private const float RecoverSeconds = 0.2f;

        private struct ArmSetup
        {
            public float Forward;
            public float ReachDegrees;
            public float FingerDegrees;
            public float Roll;
            public Vector3 Pole;
        }

        // 좌우를 조금 다르게 둬 대칭이 맞지 않게 한다. Forward: 어깨 바로 아래에서 머리 쪽으로 짚는 거리.
        // Pole: x 바깥, y 위, z 머리 쪽. 팔꿈치가 옆이 아니라 위·바깥으로 솟게 해 날개처럼 펼쳐지지 않게.
        private static readonly ArmSetup _leftArm = new ArmSetup
        {
            Forward = 0.12f,
            ReachDegrees = 6f,
            FingerDegrees = 15f,
            Roll = 0f,
            Pole = new Vector3(0.45f, 0.85f, -0.25f),
        };

        // 오른 장갑은 엄지가 3cm 더 처져 손가락 축으로 굴려 엄지 쪽을 든다.
        private static readonly ArmSetup _rightArm = new ArmSetup
        {
            Forward = 0.16f,
            ReachDegrees = 10f,
            FingerDegrees = 24f,
            Roll = -20f,
            Pole = new Vector3(0.55f, 0.8f, -0.4f),
        };

        private enum Phase
        {
            Off,
            Crawling,
            Recovering,
        }

        // 3단계부터 추격마다 HandCrawl을 고를 확률. 나머지는 기존 달리기.
        [SerializeField, Range(0f, 1f)]
        private float _handCrawlChance = 0.5f;

        // 괴물 단계(MonsterBrain.Stage, 강화와 같은 기준)가 이 값 이상이면 HandCrawl이 후보에 들어간다.
        // 직렬화 값을 지키려고 예전 이름(Round)을 그대로 둔다.
        [SerializeField, Min(1)]
        private int _firstHandCrawlRound = 3;

        private readonly NetworkVariable<bool> _active = new NetworkVariable<bool>();
        private readonly NetworkVariable<double> _startedAt = new NetworkVariable<double>();
        private readonly NetworkVariable<ulong> _targetClientId = new NetworkVariable<ulong>(
            NoTarget
        );

        private Animator _animator;
        private MonsterBrain _brain;
        private HumanPoseHandler _poseHandler;
        private HumanPose _pose;
        private Transform _hips;
        private Transform _upperChest;
        private Transform _neck;
        private Transform _head;
        private Transform[] _feet;
        private Transform[] _bones;

        private Phase _phase;
        private float _time;
        private float _stepPhase;
        private float _stepsPerSecond = StepsPerSecond;
        private float _speed;
        private Vector3 _lastRootPosition;
        private float[] _startMuscles;
        private Quaternion _startBody;
        private Vector3 _startBodyPosition;
        private Vector3 _startHipsLocal;
        private Vector3 _headFaceLocal;
        private Vector3 _headUpLocal;
        private bool _lookReady;
        private Quaternion _lookRotation;
        private Vector3 _leftHinge;
        private Vector3 _rightHinge;
        private bool _hingesReady;
        private readonly Vector3[] _handPlant = new Vector3[2];
        private readonly Vector3[] _handLiftFrom = new Vector3[2];
        private readonly bool[] _handSwinging = new bool[2];
        private bool _handsPlanted;
        private Quaternion[] _recoverRotations;
        private Vector3 _recoverHipsPosition;

        public bool IsHandCrawling => _active.Value;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _brain = GetComponent<MonsterBrain>();
            _poseHandler = new HumanPoseHandler(_animator.avatar, transform);
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            _upperChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _feet = new[]
            {
                _animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                _animator.GetBoneTransform(HumanBodyBones.RightFoot),
            };
            var bones = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = _animator.GetBoneTransform((HumanBodyBones)i);
                if (bone != null)
                {
                    bones.Add(bone);
                }
            }

            _bones = bones.ToArray();
            _recoverRotations = new Quaternion[_bones.Length];
        }

        public override void OnDestroy()
        {
            _poseHandler?.Dispose();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            _active.OnValueChanged += OnActiveChanged;
            if (IsServer)
            {
                _brain.ChaseStarted += OnChaseStarted;
                _brain.AttackStarted += StopHandCrawl;
                _brain.BoothDoorOpening += StopHandCrawl;
                _brain.VentEntered += OnVentEntered;
            }

            // 늦게 들어온 클라이언트는 이미 기어오는 중일 수 있다. 지난 시간만큼 뒤집기를 건너뛴다.
            if (_active.Value)
            {
                BeginHandCrawl();
            }
        }

        public override void OnNetworkDespawn()
        {
            _active.OnValueChanged -= OnActiveChanged;
            _brain.ChaseStarted -= OnChaseStarted;
            _brain.AttackStarted -= StopHandCrawl;
            _brain.BoothDoorOpening -= StopHandCrawl;
            _brain.VentEntered -= OnVentEntered;
        }

        private void OnChaseStarted()
        {
            bool handCrawl =
                _brain.Stage >= _firstHandCrawlRound && Random.value < _handCrawlChance;
            if (!handCrawl)
            {
                return;
            }

            _startedAt.Value = NetworkManager.ServerTime.Time;
            _active.Value = true;
        }

        private void OnVentEntered(MonsterVent vent)
        {
            StopHandCrawl();
        }

        private void StopHandCrawl()
        {
            if (IsServer && _active.Value)
            {
                _active.Value = false;
            }
        }

        private void OnActiveChanged(bool previous, bool current)
        {
            if (current)
            {
                BeginHandCrawl();
            }
            else
            {
                BeginRecover();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_active.Value && _brain.State != MonsterState.Chase)
            {
                StopHandCrawl();
            }

            ulong target = NoTarget;
            if (_brain.Chased != null && _brain.Chased.TryGetComponent(out NetworkObject player))
            {
                target = player.OwnerClientId;
            }

            if (_targetClientId.Value != target)
            {
                _targetClientId.Value = target;
            }
        }

        // 지금(서 있던) 자세에서 뒤집기를 시작한다. 이미 지난 시간이 있으면(중간 참가) 그만큼 진행된 상태로 시작한다.
        private void BeginHandCrawl()
        {
            _poseHandler.GetHumanPose(ref _pose);
            _startMuscles = (float[])_pose.muscles.Clone();
            _startBody = _pose.bodyRotation;
            _startBodyPosition = _pose.bodyPosition;
            _startHipsLocal = transform.InverseTransformPoint(_hips.position);
            _headFaceLocal = Quaternion.Inverse(_head.rotation) * transform.forward;
            _headUpLocal = Quaternion.Inverse(_head.rotation) * transform.up;
            double elapsed = NetworkManager.ServerTime.Time - _startedAt.Value;
            _time = Mathf.Max(0f, (float)elapsed);
            _stepPhase = 0f;
            _lookReady = false;
            _handsPlanted = false;
            _handSwinging[0] = false;
            _handSwinging[1] = false;
            _lastRootPosition = transform.position;
            _speed = 0f;
            _phase = Phase.Crawling;
        }

        // 마지막 HandCrawl 자세의 뼈 회전을 저장해 두고 Animator 자세로 섞는다.
        private void BeginRecover()
        {
            if (_phase != Phase.Crawling)
            {
                return;
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                _recoverRotations[i] = _bones[i].localRotation;
            }

            _recoverHipsPosition = _hips.localPosition;
            _time = 0f;
            _phase = Phase.Recovering;
        }

        // Animator가 뼈를 쓴 뒤 덮어써야 한다.
        private void LateUpdate()
        {
            if (_phase == Phase.Crawling)
            {
                ApplyHandCrawl();
            }
            else if (_phase == Phase.Recovering)
            {
                ApplyRecover();
            }
        }

        private void ApplyRecover()
        {
            _time += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, _time / RecoverSeconds);
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].localRotation = Quaternion.Slerp(
                    _recoverRotations[i],
                    _bones[i].localRotation,
                    blend
                );
            }

            _hips.localPosition = Vector3.Lerp(_recoverHipsPosition, _hips.localPosition, blend);
            if (blend >= 1f)
            {
                _phase = Phase.Off;
            }
        }

        private void ApplyHandCrawl()
        {
            float deltaTime = Time.deltaTime;
            _time += deltaTime;
            Vector3 rootStep = transform.position - _lastRootPosition;
            _lastRootPosition = transform.position;
            rootStep.y = 0f;
            if (deltaTime > 0f)
            {
                _speed = Mathf.Lerp(
                    _speed,
                    rootStep.magnitude / deltaTime,
                    1f - Mathf.Exp(-10f * deltaTime)
                );
            }

            float flip = Mathf.SmoothStep(0f, 1f, _time / FlipSeconds);
            float lean = Mathf.SmoothStep(0f, 1f, (_time - LeanStart) / LeanRamp);
            bool walking = flip >= 1f;
            // 딛는 반 박자 동안 몸이 나아가는 거리가 손이 짚는 앞뒤 범위(2 × HandStanceRange)를 넘으면
            // 손이 뒤쪽 한계에서 끌려간다. 추격(5.5m/s)처럼 빠를 때는 그 거리에 맞게 박자를 올린다.
            _stepsPerSecond = Mathf.Max(StepsPerSecond, _speed / (4f * HandStanceRange));
            if (walking)
            {
                _stepPhase += deltaTime * _stepsPerSecond * Mathf.PI * 2f;
            }

            _poseHandler.GetHumanPose(ref _pose);
            float[] muscles = _pose.muscles;
            for (int i = 0; i < muscles.Length; i++)
            {
                muscles[i] = Mathf.Lerp(_startMuscles[i], 0f, flip);
            }

            float stepA = walking ? Mathf.Sin(_stepPhase) : 0f;
            float stepB = walking ? Mathf.Sin(_stepPhase + Mathf.PI) : 0f;
            SetLeg(muscles, RightUpperLegFrontBack, RightLowerLegStretch, stepA, flip);
            SetLeg(muscles, LeftUpperLegFrontBack, LeftLowerLegStretch, stepB, flip);
            SetFingers(muscles, flip);

            float time = Time.time;
            float shake = walking ? 1f : 0f;
            muscles[SpineLeftRight] = (Mathf.PerlinNoise(time * 3.1f, 0.2f) - 0.5f) * 0.8f * shake;
            muscles[SpineTwist] = (Mathf.PerlinNoise(time * 2.3f, 4.4f) - 0.5f) * 0.6f * shake;
            muscles[ChestLeftRight] = Mathf.Sin(_stepPhase) * 0.25f * shake;
            muscles[ChestTwist] = (Mathf.PerlinNoise(time * 4.7f, 8.1f) - 0.5f) * 0.7f * shake;
            float roll = (Mathf.PerlinNoise(time * 2.6f, 1.9f) - 0.5f) * 16f * shake;
            float yaw = Mathf.Sin(_stepPhase * 0.5f) * 6f * shake;
            _pose.bodyRotation = Quaternion.Slerp(
                _startBody,
                Quaternion.Euler(FlipPitch, 180f + yaw, roll),
                flip
            );
            // 읽은 몸 위치를 다시 쓰면 오차가 쌓이므로 시작 값에 고정하고, 실제 위치는 아래에서 골반으로 맞춘다.
            _pose.bodyPosition = _startBodyPosition;
            CalibrateElbowHinges();
            _poseHandler.SetHumanPose(ref _pose);
            if (lean > 0f)
            {
                LeanAroundPelvis(lean);
            }

            PlaceOnGround(flip);
            PlantHands(flip, walking);
            AimHead(lean);
        }

        private static void SetLeg(
            float[] muscles,
            int upperLeg,
            int lowerLeg,
            float step,
            float blend
        )
        {
            float lift = Mathf.Max(0f, step);
            muscles[upperLeg] = Mathf.Lerp(muscles[upperLeg], step * 0.35f, blend);
            muscles[lowerLeg] = Mathf.Lerp(muscles[lowerLeg], -0.6f - lift * 0.35f, blend);
        }

        // 손바닥이 바닥에 붙도록 손가락을 펴고 벌린다. 엄지는 Spread를 끝까지 벌려야 손바닥 아래로 처지지 않는다.
        private static void SetFingers(float[] muscles, float weight)
        {
            for (int side = 0; side < 2; side++)
            {
                int thumb = side == 0 ? LeftThumbStretched : RightThumbStretched;
                for (int i = 0; i < 4; i++)
                {
                    muscles[thumb + i] = Mathf.Lerp(muscles[thumb + i], 1f, weight);
                }

                int first = side == 0 ? LeftIndexStretched : RightIndexStretched;
                // 검지·중지·약지·새끼 각 4칸(1 Stretched, Spread, 2 Stretched, 3 Stretched).
                for (int finger = 0; finger < 4; finger++)
                {
                    int baseIndex = first + finger * 4;
                    float spread = FingerSpread * (finger - 1.5f) / 1.5f;
                    muscles[baseIndex] = Mathf.Lerp(muscles[baseIndex], FingerStretch, weight);
                    muscles[baseIndex + 1] = Mathf.Lerp(muscles[baseIndex + 1], spread, weight);
                    muscles[baseIndex + 2] = Mathf.Lerp(
                        muscles[baseIndex + 2],
                        FingerStretch,
                        weight
                    );
                    muscles[baseIndex + 3] = Mathf.Lerp(
                        muscles[baseIndex + 3],
                        FingerStretch,
                        weight
                    );
                }
            }
        }

        // 팔꿈치가 실제로 접히는 축(위팔 기준)을 한 번 잰다. 바로 뒤의 실제 SetHumanPose가 덮어쓰므로 흔적이 남지 않는다.
        private void CalibrateElbowHinges()
        {
            if (_hingesReady)
            {
                return;
            }

            float[] muscles = _pose.muscles;
            float left = muscles[LeftForearmStretch];
            float right = muscles[RightForearmStretch];
            muscles[LeftForearmStretch] = -0.6f;
            muscles[RightForearmStretch] = -0.6f;
            _poseHandler.SetHumanPose(ref _pose);
            _leftHinge = MeasureHinge(
                HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand
            );
            _rightHinge = MeasureHinge(
                HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand
            );
            muscles[LeftForearmStretch] = left;
            muscles[RightForearmStretch] = right;
            _hingesReady = true;
        }

        private Vector3 MeasureHinge(
            HumanBodyBones upperBone,
            HumanBodyBones lowerBone,
            HumanBodyBones handBone
        )
        {
            Transform upper = _animator.GetBoneTransform(upperBone);
            Transform lower = _animator.GetBoneTransform(lowerBone);
            Transform hand = _animator.GetBoneTransform(handBone);
            Vector3 hinge = Vector3.Cross(
                lower.position - upper.position,
                hand.position - lower.position
            );
            return Quaternion.Inverse(upper.rotation) * hinge.normalized;
        }

        // 척추만 꺾으면 몸 중심을 축으로 돌아 골반·다리까지 움직이므로, 꺾은 뒤 골반의 회전·위치를 되돌려 골반을 지지점으로 가슴만 낮춘다.
        private void LeanAroundPelvis(float weight)
        {
            Quaternion hipsRotation = _hips.rotation;
            Vector3 hipsPosition = _hips.position;
            float[] muscles = _pose.muscles;
            muscles[SpineFrontBack] += LeanSpine * weight;
            muscles[ChestFrontBack] += LeanChest * weight;
            muscles[UpperChestFrontBack] += LeanUpperChest * weight;
            _poseHandler.SetHumanPose(ref _pose);

            Quaternion correction = hipsRotation * Quaternion.Inverse(_hips.rotation);
            _pose.bodyRotation =
                Quaternion.Inverse(transform.rotation)
                * correction
                * transform.rotation
                * _pose.bodyRotation;
            _poseHandler.SetHumanPose(ref _pose);
            _hips.position += hipsPosition - _hips.position;
        }

        // 루트(NavMeshAgent·NetworkTransform이 움직인다)는 건드리지 않고 골반을 옮긴다.
        // 수평은 루트 바로 위에, 높이는 낮은 발이 바닥(루트 높이)에 닿게. 매 프레임 포즈를 새로 쓰므로 쌓이지 않는다.
        private void PlaceOnGround(float weight)
        {
            // SetHumanPose 직후의 골반 높이는 맵 층 높이(2층 9m 등)가 섞여 있어 그대로 두면 안 된다.
            // 뒤집기 시작 때의 골반 위치(루트 기준)에서 기어가기 위치로 루트 기준으로 섞어 항상 루트에 붙어 있게 한다.
            Vector3 hipsLocal = transform.InverseTransformPoint(_hips.position);
            float feet = Mathf.Min(_feet[0].position.y, _feet[1].position.y);
            float crawlHeight =
                hipsLocal.y + transform.position.y + FootBoneHeight + BodyLift - feet;
            Vector3 crawlLocal = new Vector3(0f, crawlHeight, 0f);
            _hips.position = transform.TransformPoint(
                Vector3.Lerp(_startHipsLocal, crawlLocal, weight)
            );
        }

        private void PlantHands(float weight, bool walking)
        {
            Transform leftShoulder = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightShoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 headward = Vector3.ProjectOnPlane(
                _upperChest.position - _hips.position,
                Vector3.up
            );
            Vector3 rightward = Vector3.ProjectOnPlane(
                rightShoulder.position - leftShoulder.position,
                Vector3.up
            );
            if (headward.sqrMagnitude < 1e-4f || rightward.sqrMagnitude < 1e-4f)
            {
                return;
            }

            headward.Normalize();
            rightward.Normalize();
            float ground = transform.position.y;
            Vector3 leftNeutral = HandTarget(leftShoulder, _leftArm, -rightward, headward, ground);
            Vector3 rightNeutral = HandTarget(
                rightShoulder,
                _rightArm,
                rightward,
                headward,
                ground
            );
            Vector3 leftTarget = leftNeutral;
            Vector3 rightTarget = rightNeutral;
            if (walking)
            {
                if (!_handsPlanted)
                {
                    _handPlant[0] = leftNeutral;
                    _handPlant[1] = rightNeutral;
                    _handsPlanted = true;
                }

                // 다리와 같은 박자: 왼손은 sin φ, 오른손은 sin(φ+π)이 양수일 때 든다.
                leftTarget = StepHand(0, leftNeutral, headward, _stepPhase, ground);
                rightTarget = StepHand(1, rightNeutral, headward, _stepPhase + Mathf.PI, ground);
            }

            PlantHand(
                HumanBodyBones.LeftUpperArm,
                HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand,
                _leftHinge,
                _leftArm,
                -rightward,
                headward,
                leftTarget,
                weight,
                true
            );
            PlantHand(
                HumanBodyBones.RightUpperArm,
                HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand,
                _rightHinge,
                _rightArm,
                rightward,
                headward,
                rightTarget,
                weight,
                false
            );
        }

        private static Vector3 HandTarget(
            Transform upperArm,
            ArmSetup setup,
            Vector3 outward,
            Vector3 headward,
            float ground
        )
        {
            Vector3 shoulder = upperArm.position;
            float yaw = setup.ReachDegrees * Mathf.Deg2Rad;
            Vector3 direction = headward * Mathf.Cos(yaw) + outward * Mathf.Sin(yaw);
            return new Vector3(shoulder.x, ground + HandWristHeight, shoulder.z)
                + direction * setup.Forward;
        }

        // 딛는 동안(반 박자)은 월드에 고정하고, 드는 동안(반 박자)은 들었던 자리에서 다음 짚을 자리(중립 앞)로 호를 그리며 옮긴다.
        // 다음 자리는 딛는 반 박자 동안 몸이 나아갈 거리의 절반만큼 앞이다. 그 거리가 팔 범위를 넘으면 뒤쪽 한계에서 몸을 따라 미끄러진다.
        private Vector3 StepHand(
            int index,
            Vector3 neutral,
            Vector3 headward,
            float phase,
            float ground
        )
        {
            float cycle = Mathf.Repeat(phase, Mathf.PI * 2f);
            float halfStride = Mathf.Min(_speed / _stepsPerSecond * 0.25f, HandStanceRange);
            Vector3 next = neutral + headward * halfStride;
            if (cycle < Mathf.PI)
            {
                if (!_handSwinging[index])
                {
                    _handSwinging[index] = true;
                    _handLiftFrom[index] = _handPlant[index];
                }

                float progress = cycle / Mathf.PI;
                float arc = Mathf.Sin(progress * Mathf.PI);
                Vector3 swing = Vector3.Lerp(
                    _handLiftFrom[index],
                    next,
                    Mathf.SmoothStep(0f, 1f, progress)
                );
                swing += headward * (arc * HandSwingReach);
                swing.y = ground + HandWristHeight + arc * HandLiftHeight;
                return swing;
            }

            if (_handSwinging[index])
            {
                _handSwinging[index] = false;
                _handPlant[index] = next;
            }

            // 뒤쪽 한계를 넘으면 몸을 따라 끌려오고, 옆으로 많이 벗어나면(방향 전환) 중립 옆으로 다시 붙인다.
            Vector3 offset = _handPlant[index] - neutral;
            offset.y = 0f;
            float along = Vector3.Dot(offset, headward);
            Vector3 across = offset - headward * along;
            along = Mathf.Max(along, -HandStanceRange);
            across = Vector3.ClampMagnitude(across, HandStanceRange);
            _handPlant[index] = neutral + headward * along + across;
            _handPlant[index].y = ground + HandWristHeight;
            return _handPlant[index];
        }

        private void PlantHand(
            HumanBodyBones upperBone,
            HumanBodyBones lowerBone,
            HumanBodyBones handBone,
            Vector3 hingeLocal,
            ArmSetup setup,
            Vector3 outward,
            Vector3 headward,
            Vector3 target,
            float weight,
            bool isLeft
        )
        {
            Transform upper = _animator.GetBoneTransform(upperBone);
            Transform lower = _animator.GetBoneTransform(lowerBone);
            Transform hand = _animator.GetBoneTransform(handBone);
            Quaternion upperBefore = upper.rotation;
            Quaternion lowerBefore = lower.rotation;
            Quaternion handBefore = hand.rotation;

            Vector3 shoulder = upper.position;
            float upperLength = Vector3.Distance(shoulder, lower.position);
            float lowerLength = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - shoulder;
            float distance = Mathf.Clamp(
                toTarget.magnitude,
                Mathf.Abs(upperLength - lowerLength) + 0.001f,
                (upperLength + lowerLength) * 0.999f
            );
            Vector3 axis = toTarget.normalized;
            target = shoulder + axis * distance;
            Vector3 pole =
                outward * setup.Pole.x + Vector3.up * setup.Pole.y + headward * setup.Pole.z;
            Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            float along =
                (upperLength * upperLength - lowerLength * lowerLength + distance * distance)
                / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 elbowPosition = shoulder + axis * along + bend * height;

            // 위팔: 방향을 맞춘 뒤 자기 축으로 돌려 팔꿈치 접히는 축을 IK 평면에 맞춘다(관절이 옆으로 꺾이지 않게).
            Vector3 upperDirection = (elbowPosition - shoulder).normalized;
            upper.rotation =
                Quaternion.FromToRotation(lower.position - shoulder, upperDirection)
                * upper.rotation;
            Vector3 wantedHinge = Vector3.Cross(upperDirection, target - elbowPosition);
            Vector3 currentHinge = upper.rotation * hingeLocal;
            float twist = Vector3.SignedAngle(
                Vector3.ProjectOnPlane(currentHinge, upperDirection),
                Vector3.ProjectOnPlane(wantedHinge, upperDirection),
                upperDirection
            );
            upper.rotation = Quaternion.AngleAxis(twist, upperDirection) * upper.rotation;

            // 아래팔: 접히는 축으로만 굽혀 손목을 목표에 둔다.
            lower.rotation =
                Quaternion.FromToRotation(hand.position - lower.position, target - lower.position)
                * lower.rotation;

            // 손: 손바닥이 바닥, 손가락이 머리·바깥쪽. 비틀림 절반은 아래팔이 나눠 가져 손목 메시가 꼬이지 않게 한다.
            Quaternion handTarget = PalmDownRotation(hand, headward, outward, setup, isLeft);
            Vector3 forearmAxis = (hand.position - lower.position).normalized;
            Quaternion delta = handTarget * Quaternion.Inverse(hand.rotation);
            lower.rotation =
                Quaternion.Slerp(
                    Quaternion.identity,
                    TwistAround(delta, forearmAxis),
                    WristTwistShare
                ) * lower.rotation;
            hand.rotation = handTarget;

            if (weight < 1f)
            {
                Quaternion upperIk = upper.rotation;
                Quaternion lowerIk = lower.rotation;
                Quaternion handIk = hand.rotation;
                upper.rotation = Quaternion.Slerp(upperBefore, upperIk, weight);
                lower.rotation = Quaternion.Slerp(lowerBefore, lowerIk, weight);
                hand.rotation = Quaternion.Slerp(handBefore, handIk, weight);
            }
        }

        // 엄지가 붙은 쪽이 손바닥이다(바인드 포즈 기준 확인). 왼손은 cross 방향이 반대로 나온다.
        private Quaternion PalmDownRotation(
            Transform hand,
            Vector3 headward,
            Vector3 outward,
            ArmSetup setup,
            bool isLeft
        )
        {
            Transform index = _animator.GetBoneTransform(
                isLeft ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal
            );
            Transform ring = _animator.GetBoneTransform(
                isLeft ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal
            );
            Transform indexTip = _animator.GetBoneTransform(
                isLeft ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal
            );
            Transform ringTip = _animator.GetBoneTransform(
                isLeft ? HumanBodyBones.LeftRingDistal : HumanBodyBones.RightRingDistal
            );
            // 손가락 끝 기준 방향을 눕혀야 손바닥과 손끝이 함께 바닥에 닿는다.
            Vector3 fingers = (
                (indexTip.position + ringTip.position) * 0.5f - hand.position
            ).normalized;
            Vector3 palm = Vector3.Cross(fingers, index.position - ring.position).normalized;
            if (isLeft)
            {
                palm = -palm;
            }

            float yaw = setup.FingerDegrees * Mathf.Deg2Rad;
            float pitch = FingerPitchUp * Mathf.Deg2Rad;
            Vector3 wantedFingers =
                (headward * Mathf.Cos(yaw) + outward * Mathf.Sin(yaw)) * Mathf.Cos(pitch)
                + Vector3.up * Mathf.Sin(pitch);
            Quaternion current = Quaternion.LookRotation(fingers, -palm);
            Quaternion wanted = Quaternion.LookRotation(wantedFingers, Vector3.up);
            return Quaternion.AngleAxis(setup.Roll, wantedFingers)
                * wanted
                * Quaternion.Inverse(current)
                * hand.rotation;
        }

        private static Quaternion TwistAround(Quaternion rotation, Vector3 axis)
        {
            Vector3 projected = Vector3.Project(
                new Vector3(rotation.x, rotation.y, rotation.z),
                axis
            );
            Quaternion twist = new Quaternion(projected.x, projected.y, projected.z, rotation.w);
            float length = Mathf.Sqrt(
                twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w
            );
            if (length < 1e-6f)
            {
                return Quaternion.identity;
            }

            return new Quaternion(
                twist.x / length,
                twist.y / length,
                twist.z / length,
                twist.w / length
            );
        }

        // 목을 앞으로 내민 뒤, 얼굴(추격 대상, 없거나 뒤쪽이면 진행 방향)과 정수리(거꾸로) 방향으로 머리 회전을 통째로 정한다.
        // 목표 회전은 부드럽게 따라가 180° 뒤집힘·떨림을 막고, 걸음 흔들림은 그 위에 바로 얹는다.
        private void AimHead(float weight)
        {
            if (weight <= 0f || _neck == null || _head == null)
            {
                return;
            }

            if (!_lookReady)
            {
                _lookRotation = _head.rotation;
                _lookReady = true;
            }

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 neckWanted = Vector3.Slerp(forward, Vector3.up, NeckRaise);
            Quaternion neckSwing = Quaternion.FromToRotation(
                _head.position - _neck.position,
                neckWanted
            );
            _neck.rotation =
                Quaternion.Slerp(Quaternion.identity, neckSwing, weight) * _neck.rotation;

            Vector3 face = forward;
            if (TryGetTargetEye(out Vector3 eye))
            {
                Vector3 toTarget = eye - _head.position;
                if (
                    Vector3.Angle(Vector3.ProjectOnPlane(toTarget, Vector3.up), forward)
                    < LookTargetAngle
                )
                {
                    face = toTarget.normalized;
                }
            }

            Vector3 crown =
                Quaternion.AngleAxis(HeadUpsideDownDegrees, face)
                * Vector3.ProjectOnPlane(Vector3.up, face).normalized;
            Quaternion wanted =
                Quaternion.LookRotation(face, crown)
                * Quaternion.Inverse(Quaternion.LookRotation(_headFaceLocal, _headUpLocal));
            _lookRotation = Quaternion.Slerp(
                _lookRotation,
                wanted,
                1f - Mathf.Exp(-LookFollow * Time.deltaTime)
            );
            Vector3 side = Vector3.Cross(Vector3.up, face).normalized;
            Quaternion bob =
                Quaternion.AngleAxis(Mathf.Sin(_stepPhase) * HeadBobDegrees, face)
                * Quaternion.AngleAxis(Mathf.Sin(_stepPhase * 2f) * HeadBobDegrees * 0.5f, side);
            _head.rotation = Quaternion.Slerp(_head.rotation, bob * _lookRotation, weight);
        }

        // 서버가 보낸 추격 대상 클라이언트의 플레이어 눈높이. 모든 피어에 있는 플레이어 오브젝트로 찾는다.
        private bool TryGetTargetEye(out Vector3 eye)
        {
            eye = default;
            ulong clientId = _targetClientId.Value;
            if (
                clientId == NoTarget
                || NetworkManager == null
                || NetworkManager.SpawnManager == null
            )
            {
                return false;
            }

            NetworkObject player = NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId);
            if (player == null)
            {
                return false;
            }

            eye = player.transform.position + Vector3.up * TargetEyeHeight;
            return true;
        }
    }
}
