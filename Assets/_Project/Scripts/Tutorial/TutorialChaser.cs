using UnityEngine;

namespace FactoryEscape.Tutorial
{
    // 튜토리얼 추격 연출용 괴물. 실제 괴물 AI·피격 없이 플레이어를 향해 복도를 달려오다가 닫힌 문 앞에서 멈춘다.
    // 걷기(3 m/s)보다 빠르고 달리기(5 m/s)보다 느려야 달려서 도망치는 법을 배운다.
    public sealed class TutorialChaser : MonoBehaviour
    {
        private static readonly int _speedParameter = Animator.StringToHash("Speed");
        private static readonly int _attackParameter = Animator.StringToHash("Attack");

        [SerializeField]
        private Animator _animator;

        [SerializeField]
        private float _speed = 4f;

        // 플레이어와 이 거리 안으로는 다가가지 않는다. 연출용이라 잡지 않는다.
        [SerializeField]
        private float _keepDistance = 1.6f;

        // 문을 두드린 뒤 사라지기까지의 시간.
        [SerializeField]
        private float _vanishDelay = 2.5f;

        private Transform _target;
        private Transform _stopPoint;
        private bool _chasing;
        private bool _stopped;
        private float _vanishAt;

        // 씬에는 꺼진 채로 둔다. 나타나면 플레이어를 바라보고 서 있다가 Chase부터 달린다.
        public void Appear(Transform target)
        {
            _target = target;
            gameObject.SetActive(true);
        }

        // stopPoint는 문 바로 앞이다. 그 지점을 넘어 달리지 않는다.
        public void Chase(Transform stopPoint)
        {
            _stopPoint = stopPoint;
            _chasing = true;
        }

        private void Update()
        {
            if (!_chasing)
            {
                Vector3 look = _target.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(look);
                }

                _animator.SetFloat(_speedParameter, 0f);
                return;
            }

            if (_stopped)
            {
                if (Time.time >= _vanishAt)
                {
                    gameObject.SetActive(false);
                }

                return;
            }

            Vector3 goal = _target.position;
            goal.y = transform.position.y;
            Vector3 toStop = _stopPoint.position - transform.position;
            toStop.y = 0f;
            Vector3 toGoal = goal - transform.position;
            float run = Mathf.Min(
                toGoal.magnitude - _keepDistance,
                Vector3.Dot(toStop, _stopPoint.forward)
            );
            float step = Mathf.Clamp(run, 0f, _speed * Time.deltaTime);
            if (toGoal.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toGoal.normalized);
            }

            transform.position += toGoal.normalized * step;
            _animator.SetFloat(_speedParameter, step / Mathf.Max(Time.deltaTime, 0.0001f));

            if (Vector3.Dot(_stopPoint.position - transform.position, _stopPoint.forward) <= 0.05f)
            {
                _stopped = true;
                _vanishAt = Time.time + _vanishDelay;
                _animator.SetFloat(_speedParameter, 0f);
                _animator.SetTrigger(_attackParameter);
            }
        }
    }
}
