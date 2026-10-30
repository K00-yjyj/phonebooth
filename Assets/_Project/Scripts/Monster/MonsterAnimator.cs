using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물의 실제 이동 속도와 공격을 Animator 파라미터로 넘긴다.
    // 속도는 위치 변화로 잰다. 멀티에서는 서버만 값을 쓰고 NetworkAnimator가 클라이언트에 그대로 복사한다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class MonsterAnimator : MonoBehaviour
    {
        private static readonly int _speedId = Animator.StringToHash("Speed");
        private static readonly int _attackId = Animator.StringToHash("Attack");
        private static readonly int _openDoorId = Animator.StringToHash("OpenDoor");

        // 순간이동(환풍구 출구, Warp) 같은 큰 이동은 걸음으로 치지 않는다.
        [SerializeField]
        private float _maxStepSpeed = 10f;

        [SerializeField]
        private float _speedSmoothing = 10f;

        private Animator _animator;
        private NetworkAnimator _networkAnimator;
        private MonsterBrain _brain;
        private Vector3 _lastPosition;
        private float _speed;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _networkAnimator = GetComponent<NetworkAnimator>();
            _brain = GetComponent<MonsterBrain>();
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            _brain.AttackStarted += PlayAttack;
            _brain.BoothDoorOpening += PlayOpenDoor;
        }

        private void OnDisable()
        {
            _brain.AttackStarted -= PlayAttack;
            _brain.BoothDoorOpening -= PlayOpenDoor;
        }

        private void Update()
        {
            // 클라이언트까지 값을 쓰면 서버에서 받은 값과 서로 덮어써 모션이 떨린다.
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.IsServer)
            {
                return;
            }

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

        // 공격·문 열기는 서버의 괴물 AI에서만 시작된다. 트리거는 NetworkAnimator로 보내야 클라이언트에도 보인다.
        private void PlayAttack()
        {
            SetTrigger(_attackId);
        }

        private void PlayOpenDoor()
        {
            SetTrigger(_openDoorId);
        }

        private void SetTrigger(int id)
        {
            if (_networkAnimator != null && _networkAnimator.IsSpawned)
            {
                _networkAnimator.SetTrigger(id);
                return;
            }

            _animator.SetTrigger(id);
        }
    }
}
