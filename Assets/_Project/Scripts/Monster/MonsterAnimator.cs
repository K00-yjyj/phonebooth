using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물의 실제 이동 속도와 공격을 Animator 파라미터로 넘긴다.
    // 속도는 위치 변화로 재서, 위치만 동기화받는 클라이언트에서도 같은 걸음이 나온다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class MonsterAnimator : MonoBehaviour
    {
        private static readonly int _speedId = Animator.StringToHash("Speed");
        private static readonly int _attackId = Animator.StringToHash("Attack");

        // 순간이동(환풍구 출구, Warp) 같은 큰 이동은 걸음으로 치지 않는다.
        [SerializeField]
        private float _maxStepSpeed = 10f;

        [SerializeField]
        private float _speedSmoothing = 10f;

        private Animator _animator;
        private MonsterBrain _brain;
        private Vector3 _lastPosition;
        private float _speed;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _brain = GetComponent<MonsterBrain>();
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            _brain.AttackStarted += PlayAttack;
        }

        private void OnDisable()
        {
            _brain.AttackStarted -= PlayAttack;
        }

        private void Update()
        {
            Vector3 step = transform.position - _lastPosition;
            _lastPosition = transform.position;
            step.y = 0f;

            float measured = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;
            if (measured > _maxStepSpeed)
            {
                measured = 0f;
            }

            _speed = Mathf.Lerp(
                _speed,
                measured,
                1f - Mathf.Exp(-_speedSmoothing * Time.deltaTime)
            );
            _animator.SetFloat(_speedId, _speed);
        }

        private void PlayAttack()
        {
            _animator.SetTrigger(_attackId);
        }
    }
}
