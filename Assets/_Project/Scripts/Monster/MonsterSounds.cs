using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물 존재감 숨소리. 항상 틀어 두고 달릴수록 크게 낸다. 환풍구 안(모델 숨김)에서는 줄여서 끈다.
    // 속도는 Animator의 Speed를 읽는다. NetworkAnimator가 클라이언트에도 복사하므로 서버 상태 없이 모든 피어에서 같다.
    // 음량을 매 프레임 쓰므로 AudioVolumeBinding을 붙이지 않고 효과음 설정을 직접 곱한다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class MonsterSounds : MonoBehaviour
    {
        private static readonly int _speedId = Animator.StringToHash("Speed");

        [SerializeField]
        private AudioSource _breath;

        [Header("숨소리 음량: 서 있을 때와 추격 속도일 때. 사이는 속도에 비례")]
        [SerializeField]
        private float _idleVolume = 0.3f;

        [SerializeField]
        private float _chaseVolume = 1f;

        [SerializeField]
        private float _chaseSpeed = 5f;

        [SerializeField]
        private float _volumeSmoothing = 4f;

        private Animator _animator;
        private MonsterBrain _brain;
        private float _level;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _brain = GetComponent<MonsterBrain>();
            _level = _idleVolume;
        }

        private void OnEnable()
        {
            if (_breath != null && !_breath.isPlaying)
            {
                _breath.Play();
            }
        }

        private void Update()
        {
            if (_breath == null)
            {
                return;
            }

            float speed = _animator.GetFloat(_speedId);
            float target = _brain.IsVisible
                ? Mathf.Lerp(_idleVolume, _chaseVolume, Mathf.Clamp01(speed / _chaseSpeed))
                : 0f;
            _level = Mathf.Lerp(_level, target, 1f - Mathf.Exp(-_volumeSmoothing * Time.deltaTime));
            _breath.volume = _level * GameSettings.Current.EffectsVolume;
        }
    }
}
