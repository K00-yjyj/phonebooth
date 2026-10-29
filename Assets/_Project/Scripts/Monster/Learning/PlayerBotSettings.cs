using UnityEngine;

namespace FactoryEscape.Monster.Learning
{
    // 학습 씬 봇의 수치. 범위 값은 x~y 사이에서 뽑는다. 기준은 docs/development/monster-learning.md의 "플레이어 봇".
    [CreateAssetMenu(
        menuName = "FactoryEscape/Monster/Player Bot Settings",
        fileName = "PlayerBotSettings"
    )]
    public sealed class PlayerBotSettings : ScriptableObject
    {
        [Header("이동 (실제 플레이어와 같게)")]
        [SerializeField]
        private float _walkSpeed = 3f;

        [SerializeField]
        private float _runSpeed = 5.5f;

        [SerializeField]
        private float _walkNoiseDistance = 1.6f;

        [SerializeField]
        private float _runNoiseDistance = 2.2f;

        [Header("스태미너 (NetworkPlayer.prefab과 같게)")]
        [SerializeField]
        private float _maximumStamina = 100f;

        [SerializeField]
        private float _staminaDrainPerSecond = 20f;

        [SerializeField]
        private float _staminaRecoveryPerSecond = 20f;

        [SerializeField]
        private float _minimumStaminaToResume = 30f;

        [Header("탈진 누적 페널티 (NetworkPlayer.prefab과 같게)")]
        // 탈진할 때마다 최대치 비율이 깎이고, 달리지 않고 버틴 뒤에만 천천히 돌아온다.
        [SerializeField]
        private float _exhaustionCapPenalty = 0.1f;

        [SerializeField]
        private float _minimumStaminaCap = 0.5f;

        [SerializeField]
        private float _capRecoveryDelay = 30f;

        [SerializeField]
        private float _capRecoveryPerSecond = 0.01f;

        [Header("목표 고르기 가중치")]
        [SerializeField]
        private float _missionWeight = 4f;

        [SerializeField]
        private float _phoneWeight = 2f;

        [SerializeField]
        private float _batteryWeight = 1f;

        [SerializeField]
        private float _roomWeight = 2f;

        [Header("작업")]
        [SerializeField]
        private Vector2 _workSeconds = new Vector2(10f, 40f);

        // 미션·전화가 아닌 목표(배터리·빈 방·동료 곁)에서 머무는 시간.
        [SerializeField]
        private Vector2 _lingerSeconds = new Vector2(3f, 10f);

        [SerializeField]
        private float _machineInterval = 1.5f;

        [SerializeField]
        private float _phoneRingInterval = 2f;

        [SerializeField]
        private int _phoneRings = 5;

        [Header("도주")]
        [SerializeField]
        private float _sightDistance = 15f;

        [SerializeField]
        private float _sightAngle = 110f;

        // 이 거리 안이면 등 뒤라도 알아챈다. 사람은 가까운 괴물의 발소리·숨소리를 듣고 돌아본다.
        [SerializeField]
        private float _nearSenseDistance = 6f;

        [Header("알아보기 (괴물과 팀원은 같은 모델)")]
        // 사람 모양을 보고 정체를 아는 데 걸리는 시간. 바로 앞과 시야 끝 사이는 선형이다.
        [SerializeField]
        private float _identifySecondsNear = 0.3f;

        [SerializeField]
        private float _identifySecondsFar = 2f;

        [SerializeField]
        private float _forgetPerSecond = 0.5f;

        // 정체를 모르는 사람 모양이 이 속도보다 빨리 다가오면 겁먹을 수 있다.
        [SerializeField]
        private float _approachSpeed = 0.5f;

        // 다가오는 모르는 사람 모양 앞에서 초당 도망칠 확률. 조심성을 곱한다. 상대가 팀원이면 착각이 된다.
        [SerializeField]
        private float _panicChancePerSecond = 0.6f;

        [SerializeField]
        private float _fleeSeconds = 8f;

        [SerializeField]
        private float _fleeStep = 12f;

        [SerializeField]
        private Vector2 _restSeconds = new Vector2(10f, 20f);

        [Header("말하기")]
        [SerializeField]
        private Vector2 _talkSeconds = new Vector2(3f, 8f);

        [SerializeField]
        private Vector2 _talkGapSeconds = new Vector2(10f, 30f);

        [Header("성격 범위 (판마다 봇별로 뽑음)")]
        [SerializeField]
        private Vector2 _caution = new Vector2(0.2f, 0.9f);

        [SerializeField]
        private Vector2 _noisiness = new Vector2(0.1f, 0.8f);

        [SerializeField]
        private Vector2 _talkativeness = new Vector2(0f, 0.6f);

        [SerializeField]
        private Vector2 _flashlightUse = new Vector2(0f, 1f);

        [SerializeField]
        private Vector2 _companionship = new Vector2(0f, 0.5f);

        public float WalkSpeed => _walkSpeed;
        public float RunSpeed => _runSpeed;
        public float WalkNoiseDistance => _walkNoiseDistance;
        public float RunNoiseDistance => _runNoiseDistance;
        public float MaximumStamina => _maximumStamina;
        public float StaminaDrainPerSecond => _staminaDrainPerSecond;
        public float StaminaRecoveryPerSecond => _staminaRecoveryPerSecond;
        public float MinimumStaminaToResume => _minimumStaminaToResume;
        public float ExhaustionCapPenalty => _exhaustionCapPenalty;
        public float MinimumStaminaCap => _minimumStaminaCap;
        public float CapRecoveryDelay => _capRecoveryDelay;
        public float CapRecoveryPerSecond => _capRecoveryPerSecond;
        public float MissionWeight => _missionWeight;
        public float PhoneWeight => _phoneWeight;
        public float BatteryWeight => _batteryWeight;
        public float RoomWeight => _roomWeight;
        public Vector2 WorkSeconds => _workSeconds;
        public Vector2 LingerSeconds => _lingerSeconds;
        public float MachineInterval => _machineInterval;
        public float PhoneRingInterval => _phoneRingInterval;
        public int PhoneRings => _phoneRings;
        public float SightDistance => _sightDistance;
        public float SightAngle => _sightAngle;
        public float NearSenseDistance => _nearSenseDistance;
        public float IdentifySecondsNear => _identifySecondsNear;
        public float IdentifySecondsFar => _identifySecondsFar;
        public float ForgetPerSecond => _forgetPerSecond;
        public float ApproachSpeed => _approachSpeed;
        public float PanicChancePerSecond => _panicChancePerSecond;
        public float FleeSeconds => _fleeSeconds;
        public float FleeStep => _fleeStep;
        public Vector2 RestSeconds => _restSeconds;
        public Vector2 TalkSeconds => _talkSeconds;
        public Vector2 TalkGapSeconds => _talkGapSeconds;
        public Vector2 Caution => _caution;
        public Vector2 Noisiness => _noisiness;
        public Vector2 Talkativeness => _talkativeness;
        public Vector2 FlashlightUse => _flashlightUse;
        public Vector2 Companionship => _companionship;
    }
}
