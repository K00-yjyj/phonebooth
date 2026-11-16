using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 정해진 시각에 나타나 바라보는 방향으로 다가오고, 멈춘 뒤 공격 모션을 하는 연출용 괴물.
    // 게임 괴물 프리팹을 받고, 컨트롤러·텍스처를 따로 쓰는 모델도 받는다.
    // 시각은 모두 컷이 켜진 순간부터 잰 초다. 상태 이름은 모델 Animator 컨트롤러의 Base Layer 상태다.
    public sealed class TrailerMonster : MonoBehaviour
    {
        // 게임 괴물 Locomotion의 속도 파라미터. 없는 컨트롤러에서는 무시된다.
        private static readonly int _speedParameter = Animator.StringToHash("Speed");

        [SerializeField]
        private GameObject _prefab;

        // 비우면 모델에 있는 컨트롤러를 그대로 쓴다.
        [SerializeField]
        private RuntimeAnimatorController _controller;

        // 텍스처가 머티리얼에 연결되지 않은 모델(신규 괴물 FBX)에 입힌다.
        [SerializeField]
        private Texture2D _albedo;

        [SerializeField, Min(0f)]
        private float _appearAt;

        [SerializeField]
        private string _moveState = "Walk";

        [SerializeField, Min(0f)]
        private float _moveSpeed = 1.5f;

        // 다 오면 멈춰 Idle State로 선다.
        [SerializeField, Min(0f)]
        private float _moveDistance = 3f;

        [SerializeField]
        private string _idleState = "Idle";

        // 0이면 공격하지 않는다. 공격을 시작하면 그 자리에서 멈춘다.
        [SerializeField, Min(0f)]
        private float _attackAt;

        [SerializeField]
        private string _attackState = "SpecialAttack";

        // 0이면 컷 끝까지 남는다. 손전등이 꺼진 사이 사라지게 할 때 쓴다.
        [SerializeField, Min(0f)]
        private float _hideAt;

        // 0이 아니면 다가와 선 뒤 이 시각부터 바라보는 방향으로 Rush Speed로 뛰어온다(Move State, 게임 추격).
        // 공격보다 먼저 확인하지 않으므로 공격과 같이 쓰려면 Attack At을 더 늦게 둔다.
        [SerializeField, Min(0f)]
        private float _rushAt;

        [SerializeField, Min(0f)]
        private float _rushSpeed = 5.5f;

        private GameObject _visual;
        private Animator _animator;
        private Vector3 _startPosition;
        private float _enabledAt;
        private string _playingState;

        private void Awake()
        {
            _startPosition = transform.position;
            // 목 뻗기 컷은 게임의 목 뻗기 연출 스크립트를 꺼진 채로 남겨 TrailerNeckLunge가 쓴다.
            var keep = TryGetComponent<TrailerNeckLunge>(out _)
                ? TrailerNeckLunge.KeptScript
                : null;
            _visual = TrailerVisual.Copy(_prefab, transform, keepLights: true, keep);
            _animator = _visual.GetComponentInChildren<Animator>();
            if (_controller != null)
            {
                _animator.runtimeAnimatorController = _controller;
            }

            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (_albedo != null)
            {
                ApplyAlbedo();
            }

            // 손전등은 처음 닿는 곳이 멀면 세기를 키운다(FlashlightModel). 몸에 닿지 않으면 가까이 와도
            // 복도 끝 기준으로 밝혀 하얗게 타므로, 게임 괴물처럼 몸통 충돌체를 둔다. 모습과 함께 켜지고 꺼진다.
            var body = _visual.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 1f, 0f);
            body.height = 2f;
            body.radius = 0.4f;
        }

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _playingState = null;
            transform.position = _startPosition;
            _visual.SetActive(false);
        }

        private void Update()
        {
            float elapsed = Time.time - _enabledAt;
            bool visible = elapsed >= _appearAt && (_hideAt <= 0f || elapsed < _hideAt);
            if (_visual.activeSelf != visible)
            {
                _visual.SetActive(visible);
                _playingState = null;
            }

            if (!visible)
            {
                return;
            }

            if (_attackAt > 0f && elapsed >= _attackAt)
            {
                Play(_attackState, 0f);
                return;
            }

            float walked = _moveSpeed * (elapsed - _appearAt);
            if (walked < _moveDistance)
            {
                transform.position = _startPosition + transform.forward * walked;
                Play(_moveState, _moveSpeed);
                return;
            }

            transform.position = _startPosition + transform.forward * _moveDistance;
            if (_rushAt > 0f && elapsed >= _rushAt)
            {
                transform.position += transform.forward * (_rushSpeed * (elapsed - _rushAt));
                Play(_moveState, _rushSpeed);
                return;
            }

            Play(_idleState, 0f);
        }

        // 능력 연출(목 뻗기·눈맞춤 등)이 뼈를 움직일 때 쓴다. 모습이 아직 없으면 null이다.
        public Animator Animator => _animator;

        // 같은 상태를 매 프레임 다시 틀면 첫 프레임에 멈춰 있으므로 바뀔 때만 튼다.
        private void Play(string state, float speed)
        {
            _animator.SetFloat(_speedParameter, speed);
            if (_playingState == state)
            {
                return;
            }

            _playingState = state;
            _animator.Play(state, 0, 0f);
        }

        private void ApplyAlbedo()
        {
            foreach (var part in _visual.GetComponentsInChildren<Renderer>(true))
            {
                var materials = part.materials;
                foreach (var material in materials)
                {
                    material.mainTexture = _albedo;
                    material.color = Color.white;
                }

                part.materials = materials;
            }
        }
    }
}
