using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // TwistedHead 능력 컷용. TrailerMonster와 같은 오브젝트에 붙여 Split At에 둘로 갈라진다.
    // 게임 TwistedHeadSplit처럼 본체는 0.8배로 작아지고, 옆(오른쪽 1.2m)에 같은 크기의 쌍둥이가 번개 효과와 함께 나타난다.
    // 쌍둥이는 Twin Turn만큼 돌아서 걸어가 다른 방을 살피러 간다. 효과·소리·쌍둥이 모습은 게임 에셋을 그대로 쓴다.
    public sealed class TrailerTwinSplit : MonoBehaviour
    {
        private static readonly int _speedParameter = Animator.StringToHash("Speed");

        // 게임 쌍둥이 프리팹(Monster_TwistedHeadTwin).
        [SerializeField]
        private GameObject _twinPrefab;

        // 게임 TwistedHeadSplit과 같은 효과 머티리얼(TwistedHeadSplitSpark)·소리.
        [SerializeField]
        private Material _effectMaterial;

        [SerializeField]
        private AudioClip _splitClip;

        // 긴 원본 소리에서 쓰는 구간(시작 초, 길이 초). 게임과 같다.
        [SerializeField]
        private Vector2 _splitSegment = new Vector2(0f, 2.5f);

        [SerializeField, Min(0f)]
        private float _splitAt = 1.5f;

        // 갈라진 뒤 쌍둥이가 걷기 시작하기까지(게임 본체 멈춤 1.2초).
        [SerializeField, Min(0f)]
        private float _twinWalkDelay = 1.2f;

        // 쌍둥이가 걸어가는 방향. 본체 정면에서 도는 각도(도).
        [SerializeField]
        private float _twinTurn = 90f;

        [SerializeField, Min(0f)]
        private float _twinSpeed = 2f;

        private const float SplitScale = 0.8f;
        private const float EffectHeight = 2.2f;
        private const float SideOffset = 1.2f;

        private GameObject _twin;
        private Animator _twinAnimator;
        private AudioSource _source;
        private float _enabledAt;
        private float _splitTime = -1f;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _twin = TrailerVisual.Copy(_twinPrefab, null, keepLights: true);
            _twinAnimator = _twin.GetComponentInChildren<Animator>();
            _twinAnimator.applyRootMotion = false;
            _twin.SetActive(false);
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.minDistance = 3f;
            _source.maxDistance = 45f;
            _source.rolloffMode = AudioRolloffMode.Linear;
        }

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _splitTime = -1f;
            transform.localScale = _baseScale;
            _twin.SetActive(false);
        }

        private void OnDisable()
        {
            transform.localScale = _baseScale;
            if (_twin != null)
            {
                _twin.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            Destroy(_twin);
        }

        private void Update()
        {
            float elapsed = Time.time - _enabledAt;
            if (_splitTime < 0f && elapsed >= _splitAt)
            {
                Split();
            }

            if (_splitTime < 0f)
            {
                return;
            }

            float walking = Time.time - _splitTime - _twinWalkDelay;
            _twinAnimator.SetFloat(_speedParameter, walking > 0f ? _twinSpeed : 0f);
            if (walking > 0f)
            {
                _twin.transform.position += _twin.transform.forward * (_twinSpeed * Time.deltaTime);
            }

            if (_source.isPlaying && Time.time - _splitTime >= _splitSegment.y)
            {
                _source.Stop();
            }
        }

        private void Split()
        {
            _splitTime = Time.time;
            transform.localScale = _baseScale * SplitScale;
            Vector3 side = transform.position + transform.right * SideOffset;
            _twin.transform.SetPositionAndRotation(
                side,
                transform.rotation * Quaternion.Euler(0f, _twinTurn, 0f)
            );
            _twin.SetActive(true);
            _twinAnimator.Play("Locomotion", 0, 0f);
            TwistedHeadSplitEffect.Play(
                transform.position,
                EffectHeight * _baseScale.y,
                _effectMaterial
            );
            TwistedHeadSplitEffect.Play(side, EffectHeight * SplitScale, _effectMaterial);
            if (_splitClip != null)
            {
                _source.clip = _splitClip;
                _source.time = Mathf.Min(_splitSegment.x, _splitClip.length - 0.01f);
                _source.Play();
            }
        }
    }
}
