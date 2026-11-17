using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // SpiderCrab 다리가 표면을 두드리는 "타다다닥" 소리(S15P31E107-582). 사람 발소리(MonsterSounds) 대신 쓴다.
    // 짧고 딱딱한 타격음을 불규칙한 간격으로 겹쳐 낸다. 가끔 몰아치듯 연달아 두드리고, 추격 속도에서는 간격이 짧아진다.
    // 소리는 실제 몸(벽·천장 포함) 위치에서 나는 3D 소리다. 박자는 각 피어가 따로 정하고, 위치·속도는 동기화된 값을 쓴다.
    [DefaultExecutionOrder(70)]
    [RequireComponent(typeof(SpiderCrabSurfaceCrawl), typeof(MonsterBrain), typeof(Animator))]
    public sealed class SpiderCrabSkitterAudio : MonoBehaviour
    {
        private static readonly int _speedId = Animator.StringToHash("Speed");

        // 소리를 겹쳐 내도 높낮이가 서로 덮이지 않게 음원 여러 개를 돌려 쓴다.
        private const int Voices = 4;
        private const float MovingSpeed = 0.2f;
        private const float BodyHeight = 0.45f;

        [SerializeField]
        private AudioClip[] _tapClips;

        [Header("두드리는 빈도(초당). 걷기와 추격 사이는 속도에 비례")]
        [SerializeField, Min(1f)]
        private float _walkTapsPerSecond = 9f;

        [SerializeField, Min(1f)]
        private float _chaseTapsPerSecond = 20f;

        [SerializeField, Min(0.1f)]
        private float _walkSpeed = 2f;

        [SerializeField, Min(0.1f)]
        private float _chaseSpeed = 5f;

        [Header("불규칙함")]
        [SerializeField, Range(0f, 1f)]
        private float _burstChance = 0.18f;

        [SerializeField]
        private Vector2 _intervalJitter = new Vector2(0.35f, 1.7f);

        [SerializeField]
        private Vector2 _pitch = new Vector2(0.92f, 1.38f);

        [SerializeField]
        private Vector2 _volume = new Vector2(0.45f, 1f);

        [SerializeField, Range(0f, 1f)]
        private float _walkVolumeScale = 0.75f;

        [SerializeField, Min(1f)]
        private float _maxDistance = 26f;

        private SpiderCrabSurfaceCrawl _crawl;
        private MonsterBrain _brain;
        private Animator _animator;
        private Transform _emitter;
        private AudioSource[] _sources;
        private int _nextVoice;
        private int _lastClip = -1;
        private Vector3 _lastBody;
        private float _nextTapAt;
        private int _burstLeft;

        // 확인용: 지금까지 낸 횟수와 마지막 소리 위치.
        public int TapCount { get; private set; }
        public Vector3 EmitterPosition => _emitter.position;

        private void Awake()
        {
            _crawl = GetComponent<SpiderCrabSurfaceCrawl>();
            _brain = GetComponent<MonsterBrain>();
            _animator = GetComponent<Animator>();
            _emitter = new GameObject("SpiderCrabSkitter").transform;
            _emitter.SetParent(transform, false);
            _sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var voice = new GameObject($"Voice{i}");
                voice.transform.SetParent(_emitter, false);
                AudioSource source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.spatialize = true;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.5f;
                source.maxDistance = _maxDistance;
                source.dopplerLevel = 0f;
                voice.AddComponent<AudioVolumeBinding>();
                voice.AddComponent<OtherFloorMuffle>().Setup(_brain.Settings);
                _sources[i] = source;
            }

            _lastBody = transform.position;
        }

        private void LateUpdate()
        {
            Vector3 body = _crawl.BodyOrigin;
            _emitter.position = body + _crawl.BodyUp * BodyHeight;
            float dt = Time.deltaTime;
            float bodySpeed = dt > 0f ? Vector3.Distance(body, _lastBody) / dt : 0f;
            _lastBody = body;

            // 순간 이동(환풍구 출구 등)은 걸음으로 치지 않는다. 애니메이션 속도(서버 값)와 실제 몸 이동 중 큰 쪽을 쓴다.
            if (bodySpeed > 12f)
            {
                bodySpeed = 0f;
            }

            float speed = Mathf.Max(bodySpeed, _animator.GetFloat(_speedId));
            if (
                !_brain.IsVisible
                || speed < MovingSpeed
                || _tapClips == null
                || _tapClips.Length == 0
            )
            {
                _burstLeft = 0;
                _nextTapAt = Mathf.Max(_nextTapAt, Time.time);
                return;
            }

            if (Time.time < _nextTapAt)
            {
                return;
            }

            float run = Mathf.Clamp01(
                (speed - _walkSpeed) / Mathf.Max(0.01f, _chaseSpeed - _walkSpeed)
            );
            float moving = Mathf.Clamp01(speed / _walkSpeed);
            float rate =
                Mathf.Lerp(_walkTapsPerSecond, _chaseTapsPerSecond, run)
                * Mathf.Lerp(0.5f, 1f, moving);
            Tap(Mathf.Lerp(_walkVolumeScale, 1f, run));

            if (_burstLeft > 0)
            {
                _burstLeft--;
                _nextTapAt = Time.time + Random.Range(0.018f, 0.04f);
            }
            else
            {
                if (Random.value < _burstChance)
                {
                    _burstLeft = Random.Range(2, 5);
                }

                _nextTapAt = Time.time + Random.Range(_intervalJitter.x, _intervalJitter.y) / rate;
            }
        }

        private void Tap(float volumeScale)
        {
            int index = Random.Range(0, _tapClips.Length);
            if (_tapClips.Length > 1 && index == _lastClip)
            {
                index = (index + 1) % _tapClips.Length;
            }

            _lastClip = index;
            AudioClip clip = _tapClips[index];
            if (clip == null)
            {
                return;
            }

            AudioSource source = _sources[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _sources.Length;
            source.pitch = Random.Range(_pitch.x, _pitch.y);
            source.PlayOneShot(clip, Random.Range(_volume.x, _volume.y) * volumeScale);
            TapCount++;
        }
    }
}
