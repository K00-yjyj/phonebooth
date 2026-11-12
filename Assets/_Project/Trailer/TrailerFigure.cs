using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 연출용 괴물 모습. 실제 괴물 프리팹을 복사해 AI·네트워크·충돌을 떼고 모델과 애니메이션만 남긴다.
    // 게임 괴물이 바뀌면 같은 프리팹을 쓰므로 트레일러 모습도 따라 바뀐다. Timeline 활성화 트랙으로 켜고 끈다.
    public sealed class TrailerFigure : MonoBehaviour
    {
        // 게임 괴물 Animator의 기어가기(Creepy Crawl, Mixamo Running Crawl) 상태와 파라미터.
        private static readonly int _crawlState = Animator.StringToHash("Creepy Crawl");
        private static readonly int _crawlParameter = Animator.StringToHash("CreepyCrawl");

        // 게임 괴물 Animator Locomotion의 속도 파라미터(m/s). 0 서 있기, 2 걷기, 5 뛰기로 섞인다.
        private static readonly int _speedParameter = Animator.StringToHash("Speed");

        // Running Crawl 클립이 재생 속도 1에서 나아가는 거리(m/s). MonsterCreepyCrawl과 같은 값이다.
        private const float ClipMetersPerSecond = 2.02f;

        [SerializeField]
        private GameObject _prefab;

        // 켜면 켜지는 순간부터 바라보는 방향으로 기어온다. 끄면 제자리에 서 있다.
        [SerializeField]
        private bool _crawl;

        // 기어오는 속도(m/s). 게임 추격 속도는 5.5m/s다.
        [SerializeField, Min(0f)]
        private float _crawlSpeed = 4.5f;

        // 켜면 켜지는 순간부터 바라보는 방향으로 뛰어온다(추격). Crawl이 켜져 있으면 Crawl이 먼저다.
        [SerializeField]
        private bool _run;

        // 뛰는 속도(m/s). 게임 1단계 추격 속도는 4.6m/s, 플레이어 질주는 5m/s다.
        [SerializeField, Min(0f)]
        private float _runSpeed = 5f;

        private GameObject _visual;
        private Animator _animator;
        private Vector3 _startPosition;
        private bool _startSaved;

        private void OnEnable()
        {
            if (_visual == null)
            {
                _visual = TrailerVisual.Copy(_prefab, transform, keepLights: true);
                _animator = _visual.GetComponentInChildren<Animator>();
            }

            _visual.SetActive(true);
            if (!_crawl && !_run)
            {
                return;
            }

            // 컷을 다시 재생해도 같은 자리에서 출발하도록 처음 위치를 기억해 둔다.
            if (!_startSaved)
            {
                _startPosition = transform.position;
                _startSaved = true;
            }

            transform.position = _startPosition;
            if (_crawl)
            {
                _animator.SetBool(_crawlParameter, true);
                _animator.Play(_crawlState, 0, 0f);
                _animator.speed = _crawlSpeed / ClipMetersPerSecond;
                return;
            }

            _animator.SetFloat(_speedParameter, _runSpeed);
        }

        private void Update()
        {
            if (_crawl || _run)
            {
                float speed = _crawl ? _crawlSpeed : _runSpeed;
                transform.position += transform.forward * (speed * Time.deltaTime);
            }
        }

        private void OnDisable()
        {
            if (_visual != null)
            {
                _visual.SetActive(false);
            }
        }
    }
}
