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

        // 웅크려 이동하면 발소리를 내지 않는다(FirstPersonPlayerController와 같게).
        [SerializeField]
        private float _crouchSpeed = 1.5f;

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

        // 배터리·회복 캔 자리. 빈 칸이 있을 때만 고른다.
        [SerializeField]
        private float _batteryWeight = 1f;

        // 다쳤는데 캔이 없거나 손전등이 거의 닳았는데 배터리가 없을 때 그 아이템 자리를 고르는 가중치.
        // 배터리는 손전등 사용 성향을 곱한다.
        [SerializeField]
        private float _urgentItemWeight = 6f;

        [SerializeField]
        private float _roomWeight = 2f;

        [Header(
            "미션 작업: 사람이 실제 조작에 쓰는 시간 추정값. 실제 규칙 수치는 MissionSettings·프리팹을 따른다"
        )]
        // 다른 층 단말기·메모에서 정보를 읽는 시간.
        [SerializeField]
        private float _infoReadSeconds = 3f;

        // 전화가 연결된 뒤 정보를 불러 주는 시간.
        [SerializeField]
        private float _phoneCallSeconds = 3f;

        // 밸브 돌리기·확정(목표 차이 평균 35 ÷ 초당 12).
        [SerializeField]
        private float _valveWorkSeconds = 4f;

        // 키패드 4자리 + OK.
        [SerializeField]
        private float _keypadWorkSeconds = 4f;

        // 교환기 패널 전선 4개 꽂기.
        [SerializeField]
        private float _switchboardWorkSeconds = 8f;

        // 유리 미로 길 따라 걷고 버튼 누르기.
        [SerializeField]
        private float _mazeSeconds = 15f;

        // 동시 재가동 준비 단계 2개.
        [SerializeField]
        private float _syncPrepSeconds = 4f;

        // 발전기 부품 줍기·끼우기 한 번.
        [SerializeField]
        private float _partHandleSeconds = 1f;

        // 정보형 작업을 틀릴 확률(경보·잠김). 유리 미로는 초당 확률.
        [SerializeField, Range(0f, 1f)]
        private float _mistakeChance = 0.2f;

        // 동료·정보를 기다리다 이만큼 지나면 역할을 놓고 다른 일을 한다.
        [SerializeField]
        private float _roleWaitSeconds = 60f;

        // 탈출 때 첫 봇이 엘리베이터에 탄 뒤 나머지를 기다리는 최대 시간.
        [SerializeField]
        private float _departWaitSeconds = 20f;

        [Header("아이템·손전등 (Flashlights·RecoveryItemUse와 같게)")]
        // 완충 배터리가 켜진 채로 다 닳는 시간. 다 닳으면 꺼지고 켤 수 없다.
        [SerializeField]
        private float _flashlightDrainSeconds = 100f;

        // 이 잔량 아래면(HUD 배터리 부족 경고) 배터리가 있을 때 갈아 끼운다.
        [SerializeField, Range(0f, 1f)]
        private float _reloadBelowCharge = 0.2f;

        // 맞거나 숨은 뒤 회복 캔을 쓰기까지 머뭇거리는 시간.
        [SerializeField]
        private Vector2 _recoverDelaySeconds = new Vector2(2f, 10f);

        [Header("판 이어하기 (학습 난이도 2단계 이상)")]
        // 전 판 사망자는 체력 1칸으로 부활한다. 그 비율을 모르므로 봇마다 이 확률로 1칸 시작.
        [SerializeField, Range(0f, 1f)]
        private float _continuedWoundedChance = 0.5f;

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

        [Header("숨기: 괴물 시야가 닿지 않는 가까운 방으로 가서 가만히 있는다")]
        // 숨어 있는 시간. 가까이서 소리가 나면 늘어난다.
        [SerializeField]
        private Vector2 _hideSeconds = new Vector2(10f, 30f);

        // 숨을 자리를 찾는 반경.
        [SerializeField]
        private float _hideSearchRadius = 40f;

        // 괴물 수색 범위(마지막 목격 + 8 m 앞) 밖이어야 한다.
        [SerializeField]
        private float _hideMinDistance = 15f;

        // 최근에 본 괴물이 이 거리 안이면 달리지 않고 걷는다.
        [SerializeField]
        private float _sneakDistance = 20f;

        [SerializeField]
        private float _sneakMemorySeconds = 20f;

        [Header("목소리에 끌리기: 동료가 부르거나 괴물이 흉내 내면 가 본다")]
        [SerializeField]
        private float _voiceHearDistance = 12f;

        // 들었을 때 가 볼 확률. (0.5 + 동행 성향)을 곱한다.
        [SerializeField, Range(0f, 1f)]
        private float _voiceLureChance = 0.6f;

        [SerializeField]
        private float _voiceLureCooldown = 15f;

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

        [Header("학습한 목표 선택 (S15P31E107-511)")]
        // 실제 판 로그로 학습한 결정트리 JSON(notes/bot_goal_train.py). 켜져 있고 파일이 맞으면
        // 위 가중치 대신 이 트리로 목적지를 뽑고, 달리기·웅크림도 실제 비율을 쓴다.
        [SerializeField]
        private bool _useGoalModel = true;

        [SerializeField]
        private TextAsset _goalModel;

        public float WalkSpeed => _walkSpeed;
        public bool UseGoalModel => _useGoalModel;
        public TextAsset GoalModel => _goalModel;
        public float RunSpeed => _runSpeed;
        public float WalkNoiseDistance => _walkNoiseDistance;
        public float RunNoiseDistance => _runNoiseDistance;
        public float CrouchSpeed => _crouchSpeed;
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
        public float UrgentItemWeight => _urgentItemWeight;
        public float RoomWeight => _roomWeight;
        public float FlashlightDrainSeconds => _flashlightDrainSeconds;
        public float ReloadBelowCharge => _reloadBelowCharge;
        public Vector2 RecoverDelaySeconds => _recoverDelaySeconds;
        public float ContinuedWoundedChance => _continuedWoundedChance;
        public float InfoReadSeconds => _infoReadSeconds;
        public float PhoneCallSeconds => _phoneCallSeconds;
        public float ValveWorkSeconds => _valveWorkSeconds;
        public float KeypadWorkSeconds => _keypadWorkSeconds;
        public float SwitchboardWorkSeconds => _switchboardWorkSeconds;
        public float MazeSeconds => _mazeSeconds;
        public float SyncPrepSeconds => _syncPrepSeconds;
        public float PartHandleSeconds => _partHandleSeconds;
        public float MistakeChance => _mistakeChance;
        public float RoleWaitSeconds => _roleWaitSeconds;
        public float DepartWaitSeconds => _departWaitSeconds;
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
        public Vector2 HideSeconds => _hideSeconds;
        public float HideSearchRadius => _hideSearchRadius;
        public float HideMinDistance => _hideMinDistance;
        public float SneakDistance => _sneakDistance;
        public float SneakMemorySeconds => _sneakMemorySeconds;
        public float VoiceHearDistance => _voiceHearDistance;
        public float VoiceLureChance => _voiceLureChance;
        public float VoiceLureCooldown => _voiceLureCooldown;
        public Vector2 TalkSeconds => _talkSeconds;
        public Vector2 TalkGapSeconds => _talkGapSeconds;
        public Vector2 Caution => _caution;
        public Vector2 Noisiness => _noisiness;
        public Vector2 Talkativeness => _talkativeness;
        public Vector2 FlashlightUse => _flashlightUse;
        public Vector2 Companionship => _companionship;
    }
}
