using FactoryEscape.Audio;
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

        private const float WalkStrideDistance = 1.8f;
        private const float ChaseStrideDistance = 2.4f;
        private const float MovingSpeedThreshold = 0.15f;
        private const float TeleportStepDistance = 1f;
        private const float WalkFootstepVolume = 0.65f;
        private const float ChaseFootstepVolume = 1f;

        [SerializeField]
        private AudioSource _breath;

        [Header("지상 이동 발소리")]
        [SerializeField]
        private AudioClip[] _footstepClips;

        // 걸음마다 이 범위에서 음높이를 고른다. 작업자 발소리는 낮춰 묵직하게, 오피스녀 하이힐은 1로 날카롭게 둔다.
        [SerializeField]
        private float _footstepPitchMinimum = 0.72f;

        [SerializeField]
        private float _footstepPitchMaximum = 0.84f;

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
        private AudioSource _footsteps;
        private float _level;
        private Vector3 _lastFootstepPosition;
        private float _distanceSinceFootstep;
        private int _lastFootstepIndex = -1;
        private float _lastFootstepAt = float.NegativeInfinity;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _brain = GetComponent<MonsterBrain>();
            _level = _idleVolume;
            _lastFootstepPosition = transform.position;
            _footsteps = CreateFootstepSource();
            _footsteps.gameObject.AddComponent<OtherFloorMuffle>().Setup(_brain.Settings);
            if (_breath != null)
            {
                // 괴물 위치를 귀로 찾게 Steam Audio HRTF로 앞뒤·위아래 단서를 준다.
                _breath.spatialize = true;
                _breath.gameObject.AddComponent<OtherFloorMuffle>().Setup(_brain.Settings);
            }
        }

        private void OnEnable()
        {
            if (_breath != null && !_breath.isPlaying)
            {
                _breath.Play();
            }
        }

        internal void SetBreathMuted(bool muted)
        {
            if (_breath != null)
            {
                _breath.mute = muted;
            }
        }

        private void Update()
        {
            float speed = _animator.GetFloat(_speedId);
            if (_breath != null)
            {
                float target = _brain.IsVisible
                    ? Mathf.Lerp(_idleVolume, _chaseVolume, Mathf.Clamp01(speed / _chaseSpeed))
                    : 0f;
                _level = Mathf.Lerp(
                    _level,
                    target,
                    1f - Mathf.Exp(-_volumeSmoothing * Time.deltaTime)
                );
                _breath.volume = _level * GameSettings.Current.EffectsVolume;
            }

            UpdateFootsteps(speed);
        }

        private AudioSource CreateFootstepSource()
        {
            var sourceObject = new GameObject("MonsterFootsteps");
            sourceObject.transform.SetParent(transform, false);

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 28f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<AudioVolumeBinding>();
            return source;
        }

        private void UpdateFootsteps(float speed)
        {
            Vector3 position = transform.position;
            Vector3 step = position - _lastFootstepPosition;
            _lastFootstepPosition = position;
            step.y = 0f;

            float moved = step.magnitude;
            if (!_brain.IsVisible || speed < MovingSpeedThreshold || moved > TeleportStepDistance)
            {
                _distanceSinceFootstep = 0f;
                return;
            }

            if (moved <= Mathf.Epsilon || _footstepClips == null || _footstepClips.Length == 0)
            {
                return;
            }

            bool chasing = speed >= _chaseSpeed * 0.8f;
            _distanceSinceFootstep += moved;
            float stride = chasing ? ChaseStrideDistance : WalkStrideDistance;
            if (_distanceSinceFootstep < stride)
            {
                return;
            }

            _distanceSinceFootstep %= stride;
            PlayFootstep(chasing ? ChaseFootstepVolume : WalkFootstepVolume);
        }

        internal void PlayHideoutArrivalStep()
        {
            if (Time.time - _lastFootstepAt >= .12f)
            {
                PlayFootstep(1f);
            }
        }

        private void PlayFootstep(float volume)
        {
            if (_footsteps == null || _footstepClips == null || _footstepClips.Length == 0)
            {
                return;
            }

            int index = Random.Range(0, _footstepClips.Length);
            if (_footstepClips.Length > 1 && index == _lastFootstepIndex)
            {
                index = (index + 1) % _footstepClips.Length;
            }

            _lastFootstepIndex = index;
            AudioClip clip = _footstepClips[index];
            if (clip == null)
            {
                return;
            }

            _footsteps.pitch = Random.Range(_footstepPitchMinimum, _footstepPitchMaximum);
            _footsteps.PlayOneShot(clip, volume);
            _footsteps.pitch = 1f;
            _lastFootstepAt = Time.time;
        }
    }
}
