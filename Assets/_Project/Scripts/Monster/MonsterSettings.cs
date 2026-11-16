using UnityEngine;

namespace FactoryEscape.Monster
{
    // 기본값은 docs/design/game-design.md의 괴물 섹션이다. 조정은 에셋에서 한다.
    [CreateAssetMenu(menuName = "FactoryEscape/Monster Settings", fileName = "MonsterSettings")]
    public sealed class MonsterSettings : ScriptableObject
    {
        [Header("속도 (m/s)")]
        [SerializeField]
        private float _patrolSpeed = 2f;

        [SerializeField]
        private float _investigateSpeed = 3f;

        [SerializeField]
        private float _chaseSpeed = 4.6f;

        [SerializeField]
        private float _searchSpeed = 3f;

        [Header(
            "추격 스태미너: 전속력으로 쫓는 동안 줄고, 바닥나면 지친 속도로 쫓다가 기준만큼 차면 다시 전속력"
        )]
        // 1단계 값. 단계별 강화로 5단계에 기획서의 100(플레이어 110과 10% 차이)이 된다. 괴물은 탈진 누적 페널티가 없다.
        [SerializeField]
        private float _chaseStamina = 80f;

        [SerializeField]
        private float _chaseStaminaDrainPerSecond = 20f;

        // 전속력 추격이 아닐 때(순찰·조사·수색·지친 추격) 초당 회복.
        [SerializeField]
        private float _chaseStaminaRecoveryPerSecond = 20f;

        [SerializeField]
        private float _chaseStaminaToResume = 30f;

        [SerializeField]
        private float _tiredChaseSpeed = 3f;

        [Header("순찰")]
        [SerializeField]
        private float _patrolPause = 2f;

        // 순찰할 다음 방으로 출발할 때마다 이 확률로 그 구간을 달린다. 늘 같은 걸음이면 발소리만으로 순찰인 것이 드러난다.
        [SerializeField, Range(0f, 1f)]
        private float _patrolRunChance = 0.3f;

        // MonsterSounds가 추격 발소리(보폭·크기)로 바꾸는 기준 4 m/s보다 빨라야 추격처럼 들린다.
        [SerializeField]
        private float _patrolRunSpeed = 4.6f;

        // 탈출이 열리면 순찰 방을 고를 때마다 이 확률로 탈출구(시작 엘리베이터)가 있는 층의 방 중에서 고른다.
        // 1이면 그 층에만 머물러 탈출이 너무 어려워지므로 나머지는 평소 순찰(학습 결정 포함)에 맡긴다.
        [SerializeField, Range(0f, 1f)]
        private float _exitPatrolChance = 0.58f;

        // 탈출구 층 안에서는 탈출구에서 걸어서 이 거리만큼 멀어질 때마다 뽑힐 비중이 1/2, 1/3로 준다.
        // 층 전체를 돌되 탈출구 근처를 더 자주 들른다.
        [SerializeField]
        private float _exitPatrolFalloff = 15f;

        // 게임에서 순찰 방을 고를 때 이 확률로 플레이어 목소리를 흉내 낸다. 한 번 흉내 내면 쿨다운 동안은 다시 하지 않는다.
        [SerializeField, Range(0f, 1f)]
        private float _mimicChance = 0.1f;

        [SerializeField]
        private float _mimicCooldown = 30f;

        // 같은 층에서 이 거리(m) 안에 살아 있는 플레이어가 있을 때만 흉내 낸다. 흉내 소리는 3 m부터 줄어 25 m에서 사라진다.
        [SerializeField]
        private float _mimicListenerDistance = 20f;

        // 추격하지 않는 동안 흉내를 시도하는 간격(초). 시도마다 거리 조건을 보고 확률(_mimicChance)을 굴린다.
        [SerializeField]
        private float _mimicCheckInterval = 5f;

        // 게임에서 순찰 방을 학습 모델로 고를지. 끄면 규칙으로 고른다. 학습 씬은 이 값과 상관없이 모델을 쓴다.
        // 모델이 같은 시드 비교에서 규칙보다 나을 때만 켠다(room-v005는 무작위 수준이었다).
        [SerializeField]
        private bool _useLearnedRoomChoice;

        // 순찰 방을 사람 판 로그로 학습한 "그 방에 사람이 있을 확률"로 고를지(S15P31E107-609). 끄면 관심도 가중치 규칙이다.
        // 위의 학습 모델 선택이 켜져 있으면 그쪽이 먼저다.
        [SerializeField]
        private bool _usePresencePatrol;

        [SerializeField]
        private TextAsset _presenceModel;

        // 방을 뽑는 비중 = 확률의 이 값 제곱. 0이면 고른 무작위, 클수록 확률 1등 방만 간다.
        // 로그 채점: 1이면 적중 8.9%, 3이면 11.1%, 1등만 가면 14.5%(지금 규칙 5.8%). 1등만 가면 동선이 읽힌다.
        [SerializeField, Min(0f)]
        private float _presenceSharpness = 3f;

        [Header(
            "소음 기억: 들은 소리마다 가까운 방의 관심도를 올리고, 순찰 때 관심도 높은 방을 더 자주 고른다"
        )]
        [SerializeField]
        private float _interestPerNoise = 1f;

        [SerializeField]
        private float _maxInterest = 10f;

        // 관심도가 초당 줄어드는 양. 방에 도착해 확인하면 바로 0이 된다.
        [SerializeField]
        private float _interestDecay = 0.1f;

        [Header("조사: 들은 소리 주변")]
        [SerializeField]
        private float _investigateRadius = 6f;

        [SerializeField]
        private float _investigateDuration = 6f;

        // 소리 위치에서 이 거리 안에 걸을 수 있는 곳이 있어야 조사하러 간다.
        [SerializeField]
        private float _noiseReachDistance = 3f;

        // 귀는 정확하지 않다. 괴물과 소리 사이 거리에 이 비율을 곱한 반경 안에서 조사 지점을 고른다.
        // 먼 소리일수록 대충 그쪽을 더듬게 되어, 소리 한 번에 플레이어 앞까지 직진하지 않는다.
        [SerializeField]
        private float _hearingErrorRatio = 0.3f;

        [SerializeField]
        private float _maxHearingError = 6f;

        [Header("추격·수색: 마지막 목격 위치 주변")]
        [SerializeField]
        private float _chaseMemory = 2f;

        // 놓친 뒤 마지막으로 보거나 들은 지점에서 이 거리 안의 소리는 쫓던 대상의 소리로 보고 추격 기억을 다시 센다.
        [SerializeField]
        private float _chaseNoiseDistance = 3f;

        [SerializeField]
        private float _searchRadius = 6f;

        [SerializeField]
        private float _searchDuration = 7f;

        // 놓친 플레이어가 달리던 방향으로 이만큼 앞선 지점부터 수색한다. 서 있었거나 그 지점이 걸을 수 없으면 마지막 목격 위치.
        [SerializeField]
        private float _searchLeadDistance = 8f;

        [Header(
            "공격: 추격 대상이 이 거리 안이면 멈춰 서서 휘두르고, 타격 순간에 타격 거리 안에 있으면 한 대 친 뒤 잠깐 멈춘다"
        )]
        [SerializeField]
        private float _attackRange = 1.3f;

        // 타격 순간 판정 거리. 시작 거리보다 넓어야 휘두르는 사이 한 걸음 물러난 플레이어도 맞는다.
        [SerializeField]
        private float _attackHitRange = 1.8f;

        // 휘두르기 시작부터 타격 판정까지. Monster.controller의 Attack 배속과 맞춘다. 이 사이 범위 밖으로 나가면 맞지 않는다.
        [SerializeField]
        private float _attackWindup = 0.25f;

        [SerializeField]
        private float _attackRecovery = 2f;

        [Header(
            "목 뻗기 공격(MonsterNeckLunge가 붙은 괴물만): 일반 공격 거리 밖이고 이 거리 안에서 쫓는 대상이 보이면 목을 뻗는다"
        )]
        [SerializeField]
        private float _lungeRange = 5f;

        // 타격 순간 판정 거리. 이때도 대상이 가려지지 않고 보여야 맞는다.
        [SerializeField]
        private float _lungeHitRange = 6f;

        // 목을 뒤로 당겼다가 다 뻗을 때까지. LongNeck 특수 공격 모션 배속이 이 값에 맞춰진다(값을 바꾸면 변종 괴물을 다시 빌드).
        [SerializeField]
        private float _lungeWindup = 0.6f;

        // 일반 공격 후딜레이의 2배.
        [SerializeField]
        private float _lungeRecovery = 4f;

        // 추격을 시작하고(알아채고) 첫 목 뻗기까지 그 자리에 서서 대상을 보는 시간. 마주친 사람이 반응할 틈이다.
        [SerializeField]
        private float _lungeSightDelay = 0.5f;

        [Header(
            "전화부스: 쫓던 플레이어가 문을 닫고 숨으면 문 앞에서 응시하다가 문을 열고 공격한다"
        )]
        [SerializeField]
        private float _boothStareSeconds = 2f;

        // 쫓은 적 없는 사람이 숨은 곳 근처에서 소리가 이만큼 이어지면 그곳을 포위한다.
        [SerializeField]
        private float _hideoutNoiseSeconds = 3f;

        // 숨는 버릇이 있는 사람을 놓쳤을 때 마지막 목격 지점에서 이 거리 안의 숨는 곳을 이만큼까지 확인한다.
        [SerializeField]
        private float _hideoutCheckRadius = 12f;

        [SerializeField]
        private int _hideoutCheckCount = 2;

        // 숨는 곳 앞에 서서 살피는 시간과, 한 곳까지 가는 데 쓰는 최대 시간(길이 막혀 못 가면 다음 곳으로).
        [SerializeField]
        private float _hideoutCheckSeconds = 1f;

        [SerializeField]
        private float _hideoutCheckTimeout = 8f;

        // 문 여는 동작 길이와 그중 문이 실제로 열리는 시점. Monster.controller의 OpenDoor 배속·구간과 맞춘다.
        [SerializeField]
        private float _boothDoorMotion = 1.8f;

        [SerializeField]
        private float _boothDoorPull = 1.1f;

        // 부스 중심에서 문 쪽(앞)으로 이만큼 나간 자리에 선다. 문을 열면 공격 거리 안에 들어오도록 잡았다.
        [SerializeField]
        private float _boothStandDistance = 1.15f;

        [Header("시야")]
        [SerializeField]
        private float _viewAngle = 110f;

        [SerializeField]
        private float _viewDistance = 14f;

        [SerializeField]
        private float _eyeHeight = 2.1f;

        // 플레이어 발밑에서 이 높이 지점이 보이면 본 것으로 친다.
        [SerializeField]
        private float _targetHeight = 1.5f;

        // 웅크린 플레이어(키 1.1 m)는 이 높이를 본다.
        [SerializeField]
        private float _crouchTargetHeight = 0.9f;

        [Header(
            "알아채기: 시야 안에 머문 시간이 거리별 시간을 채우면 추격한다. 추격·수색 중에는 바로 반응한다"
        )]
        [SerializeField]
        private float _noticeTimeNear = 0.2f;

        // 시야 거리 끝에서 알아채는 데 걸리는 시간. 그 사이 거리는 선형 보간한다.
        [SerializeField]
        private float _noticeTimeFar = 3.7f;

        // 놓친 뒤 수색 중에는 이미 경계 중이라 알아채는 시간을 이만큼 줄인다. 추격 중에는 바로 반응한다.
        [SerializeField, Range(0f, 1f)]
        private float _searchNoticeScale = 0.5f;

        // 보이지 않는 동안 게이지가 초당 줄어드는 양.
        [SerializeField]
        private float _awarenessDecay = 0.5f;

        // 알아채는 동안 멈춰 서서 플레이어 쪽으로 몸을 돌리는 속도 (도/초).
        [SerializeField]
        private float _stareTurnSpeed = 120f;

        [Header(
            "손전등: 켠 플레이어는 이 거리까지 보이고, 불빛이 괴물에 닿으면 시야 밖이어도 알아챈다"
        )]
        [SerializeField]
        private float _litViewDistance = 30f;

        // 기획서 손전등 값(거리 18 m, 각도 55°)과 같게 둔다. 손전등 수치가 바뀌면 함께 바꾼다.
        [SerializeField]
        private float _flashlightReach = 18f;

        [SerializeField]
        private float _flashlightAngle = 55f;

        [Header("층")]
        [SerializeField]
        private float _floorHeight = 9f;

        // 환풍구에 들어가서 다른 층 환풍구로 나올 때까지 걸리는 시간.
        [SerializeField]
        private float _ventTravelTime = 6f;

        [Header(
            "단계별 강화: 위 값은 1단계고, 이 단계부터 단계마다 아래 양만큼 더한다. 5단계가 기획서 기준 괴물이다. 상한 없음"
        )]
        [SerializeField, Min(1)]
        private int _strengthenFromStage = 2;

        // 플레이어 전력 질주는 110/20 = 5.5초라 체력 스텝이 크면 직선 도망이 바로 막힌다.
        [SerializeField]
        private float _chaseStaminaPerStage = 5f;

        // 1단계는 플레이어 질주(5.5)보다 느려 뛰기만 하면 떨어진다. 4단계에 5.5, 상한에서 멈춘다.
        [SerializeField]
        private float _chaseSpeedPerStage = 0.3f;

        [SerializeField]
        private float _chaseSpeedMax = 6.4f;

        [SerializeField]
        private float _viewDistancePerStage = 1f;

        // 시야 끝에서 알아채는 시간이 이만큼 줄어든다. 최소값 아래로는 줄지 않는다(복도 끝에서 스치는 정도는 남겨 둔다).
        [SerializeField]
        private float _noticeTimeFarCutPerStage = 0.3f;

        [SerializeField]
        private float _noticeTimeFarMin = 0.6f;

        [SerializeField]
        private float _searchDurationPerStage = 2f;

        // 탈출구 순찰은 최대값에서 멈춘다. 1이면 탈출구 층만 돌아 탈출이 막힌다.
        [SerializeField]
        private float _exitPatrolChancePerStage = 0.03f;

        [SerializeField, Range(0f, 1f)]
        private float _exitPatrolChanceMax = 0.9f;

        // 흉내 확률은 1을 넘지 않는다.
        [SerializeField]
        private float _mimicChancePerStage = 0.05f;

        public float PatrolSpeed => _patrolSpeed;
        public float InvestigateSpeed => _investigateSpeed;
        public float ChaseStaminaDrainPerSecond => _chaseStaminaDrainPerSecond;
        public float ChaseStaminaRecoveryPerSecond => _chaseStaminaRecoveryPerSecond;
        public float ChaseStaminaToResume => _chaseStaminaToResume;
        public float TiredChaseSpeed => _tiredChaseSpeed;
        public float SearchSpeed => _searchSpeed;
        public float PatrolPause => _patrolPause;
        public float PatrolRunChance => _patrolRunChance;
        public float PatrolRunSpeed => _patrolRunSpeed;
        public float ExitPatrolFalloff => _exitPatrolFalloff;
        public float MimicCooldown => _mimicCooldown;
        public float MimicListenerDistance => _mimicListenerDistance;
        public float MimicCheckInterval => _mimicCheckInterval;
        public bool UseLearnedRoomChoice => _useLearnedRoomChoice;
        public bool UsePresencePatrol => _usePresencePatrol;
        public TextAsset PresenceModel => _presenceModel;
        public float PresenceSharpness => _presenceSharpness;
        public float InterestPerNoise => _interestPerNoise;
        public float MaxInterest => _maxInterest;
        public float InterestDecay => _interestDecay;
        public float InvestigateRadius => _investigateRadius;
        public float InvestigateDuration => _investigateDuration;
        public float NoiseReachDistance => _noiseReachDistance;
        public float HearingErrorRatio => _hearingErrorRatio;
        public float MaxHearingError => _maxHearingError;
        public float ChaseMemory => _chaseMemory;
        public float ChaseNoiseDistance => _chaseNoiseDistance;
        public float SearchRadius => _searchRadius;
        public float SearchLeadDistance => _searchLeadDistance;
        public float AttackRange => _attackRange;
        public float AttackHitRange => _attackHitRange;
        public float AttackWindup => _attackWindup;
        public float AttackRecovery => _attackRecovery;
        public float LungeRange => _lungeRange;
        public float LungeHitRange => _lungeHitRange;
        public float LungeWindup => _lungeWindup;
        public float LungeRecovery => _lungeRecovery;
        public float LungeSightDelay => _lungeSightDelay;
        public float BoothStareSeconds => _boothStareSeconds;
        public float HideoutNoiseSeconds => _hideoutNoiseSeconds;
        public float HideoutCheckRadius => _hideoutCheckRadius;
        public int HideoutCheckCount => _hideoutCheckCount;
        public float HideoutCheckSeconds => _hideoutCheckSeconds;
        public float HideoutCheckTimeout => _hideoutCheckTimeout;
        public float BoothDoorMotion => _boothDoorMotion;
        public float BoothDoorPull => _boothDoorPull;
        public float BoothStandDistance => _boothStandDistance;
        public float ViewAngle => _viewAngle;
        public float EyeHeight => _eyeHeight;
        public float TargetHeight => _targetHeight;
        public float CrouchTargetHeight => _crouchTargetHeight;
        public float NoticeTimeNear => _noticeTimeNear;
        public float SearchNoticeScale => _searchNoticeScale;
        public float AwarenessDecay => _awarenessDecay;
        public float StareTurnSpeed => _stareTurnSpeed;
        public float LitViewDistance => _litViewDistance;
        public float FlashlightReach => _flashlightReach;
        public float FlashlightAngle => _flashlightAngle;
        public float VentTravelTime => _ventTravelTime;

        // 단계에 따라 달라지는 값. 강화 시작 단계 전에는 기본값이고 그 뒤 단계마다 더한다(MonsterBrain.Stage).
        public float ChaseStaminaAt(int stage)
        {
            return _chaseStamina + _chaseStaminaPerStage * StrengthSteps(stage);
        }

        public float ChaseSpeedAt(int stage)
        {
            return Mathf.Min(
                _chaseSpeed + _chaseSpeedPerStage * StrengthSteps(stage),
                _chaseSpeedMax
            );
        }

        public float ViewDistanceAt(int stage)
        {
            return _viewDistance + _viewDistancePerStage * StrengthSteps(stage);
        }

        public float NoticeTimeFarAt(int stage)
        {
            return Mathf.Max(
                _noticeTimeFar - _noticeTimeFarCutPerStage * StrengthSteps(stage),
                _noticeTimeFarMin
            );
        }

        public float SearchDurationAt(int stage)
        {
            return _searchDuration + _searchDurationPerStage * StrengthSteps(stage);
        }

        public float ExitPatrolChanceAt(int stage)
        {
            return Mathf.Min(
                _exitPatrolChance + _exitPatrolChancePerStage * StrengthSteps(stage),
                _exitPatrolChanceMax
            );
        }

        public float MimicChanceAt(int stage)
        {
            return Mathf.Min(_mimicChance + _mimicChancePerStage * StrengthSteps(stage), 1f);
        }

        private int StrengthSteps(int stage)
        {
            return Mathf.Max(stage - _strengthenFromStage + 1, 0);
        }

        // 맵 생성이 층 번호를 제공하기 전까지 1층 바닥 y = 0 기준 높이로 층을 나눈다.
        // 층 높이는 맵 생성기(TempMapGenerator)와 같은 9 m다. 기획서의 5 m가 아니다.
        public int FloorOf(Vector3 position)
        {
            return Mathf.FloorToInt((position.y + 0.5f) / _floorHeight);
        }
    }
}
