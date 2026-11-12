using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 신규 괴물(작업자 외 6종)의 추격·공격 모션을 서버에서 고른다. 작업자 괴물은 MonsterChasePicker를 쓴다.
    // 고른 값은 Animator 정수 파라미터(ChaseKind·AttackKind)로 두고 NetworkAnimator가 클라이언트에 복사한다.
    // 공격 모션은 공격 트리거보다 먼저(추격 시작·지난 공격 직후) 정해 두어, 트리거와 값이 어긋난 순서로 도착하지 않게 한다.
    // 공격 범위·판정 시점·데미지·딜레이는 MonsterBrain 그대로이고, 여기서는 어떤 동작을 보여 줄지만 바꾼다.
    [RequireComponent(typeof(MonsterBrain), typeof(Animator))]
    public sealed class MonsterVariantMotion : MonoBehaviour
    {
        private static readonly int _chaseKindId = Animator.StringToHash("ChaseKind");
        private static readonly int _attackKindId = Animator.StringToHash("AttackKind");
        private static readonly System.Random _random = new();

        // 추격 시작 때 특수 추격을 고를 확률. 나머지는 일반 달리기다.
        [SerializeField, Range(0f, 1f)]
        private float _specialChaseChance = 0.4f;

        // 공격마다 특수 공격을 고를 확률. 나머지는 일반 공격이다.
        [SerializeField, Range(0f, 1f)]
        private float _specialAttackChance = 0.35f;

        // 이 괴물 Animator에 실제로 있는 특수 모션 수. 0이면 늘 일반 모션이고, 여러 개면 균등하게 고른다(값 1~N).
        [SerializeField, Min(0)]
        private int _specialChaseCount = 1;

        [SerializeField, Min(0)]
        private int _specialAttackCount = 1;

        // 공격 트리거가 Animator에 반영된 뒤 다음 공격 모션을 고르기까지의 시간.
        [SerializeField, Min(0.05f)]
        private float _nextAttackRollDelay = 0.5f;

        private MonsterBrain _brain;
        private Animator _animator;
        private float _nextAttackRollAt = -1f;

        public int ChaseKind => _animator.GetInteger(_chaseKindId);

        public int AttackKind => _animator.GetInteger(_attackKindId);

        // 확률 검증용. roll은 특수인지, pick은 여러 특수 중 무엇인지 고르는 0~1 난수다. 0은 일반, 1~count는 특수다.
        public static int Roll(float specialChance, int specialCount, double roll, double pick)
        {
            if (specialCount <= 0 || roll >= specialChance)
            {
                return 0;
            }

            return 1 + Mathf.Min(specialCount - 1, (int)(pick * specialCount));
        }

        private static bool IsAuthority
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network == null || !network.IsListening || network.IsServer;
            }
        }

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _animator = GetComponent<Animator>();
        }

        // ChaseStarted·AttackStarted는 서버의 MonsterBrain에서만 발생한다.
        private void OnEnable()
        {
            _brain.ChaseStarted += OnChaseStarted;
            _brain.AttackStarted += OnAttackStarted;
        }

        private void OnDisable()
        {
            _brain.ChaseStarted -= OnChaseStarted;
            _brain.AttackStarted -= OnAttackStarted;
        }

        private void Start()
        {
            if (IsAuthority)
            {
                RollAttack();
            }
        }

        private void Update()
        {
            if (!IsAuthority)
            {
                return;
            }

            if (_brain.State != MonsterState.Chase && _animator.GetInteger(_chaseKindId) != 0)
            {
                _animator.SetInteger(_chaseKindId, 0);
            }

            if (_nextAttackRollAt >= 0f && Time.time >= _nextAttackRollAt)
            {
                _nextAttackRollAt = -1f;
                RollAttack();
            }
        }

        private void OnChaseStarted()
        {
            _animator.SetInteger(
                _chaseKindId,
                Roll(
                    _specialChaseChance,
                    _specialChaseCount,
                    _random.NextDouble(),
                    _random.NextDouble()
                )
            );
        }

        private void OnAttackStarted()
        {
            _nextAttackRollAt = Time.time + _nextAttackRollDelay;
        }

        private void RollAttack()
        {
            _animator.SetInteger(
                _attackKindId,
                Roll(
                    _specialAttackChance,
                    _specialAttackCount,
                    _random.NextDouble(),
                    _random.NextDouble()
                )
            );
        }
    }
}
