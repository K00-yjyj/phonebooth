using FactoryEscape.Audio;
using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Vents
{
    // 환풍구 소리 두 가지를 때에 맞춰 울린다.
    //   타는 소리 : 괴물이 들어간 환풍구에서 시작해 나올 환풍구 쪽으로 관 안 이동 시간 동안
    //               직선으로 옮겨 가며 점점 커진다. 진입부터 탈출까지 계속 (루프)
    //   여는 소리 : 괴물이 빠져나온 환풍구에서 한 번
    // 진입할 때는 여는 소리를 내지 않는다. 그래서 MonsterVent._scrapeSound 쪽 클립은
    // 비워 두고(진입·탈출 양쪽에서 울려서 쓸 수 없다) 여기서 직접 재생한다.
    //
    // 괴물 AI 코드는 읽기만 한다. MonsterBrain 의 VentEntered / VentExited / ExitVent 와
    // MonsterVentSync 의 IsInVent / ExitPosition 을 쓴다.
    //   서버·샌드박스 : 브레인 이벤트가 어느 환풍구인지까지 정확히 알려준다.
    //   클라이언트    : 이벤트가 오지 않으므로, 덮개가 흔들린 뒤 괴물이 안에 있으면
    //                   진입, 없으면 탈출로 본다.
    [RequireComponent(typeof(AudioSource), typeof(AudioVolumeBinding))]
    public sealed class VentCrawlAudio : MonoBehaviour
    {
        // 브레인·싱크를 찾는 간격. 괴물은 늦게 스폰되므로 못 찾으면 계속 다시 찾는다.
        private const float SearchInterval = 0.5f;

        // 덮개가 흔들린 뒤 괴물 상태를 읽기까지 기다리는 시간. 클라이언트에서는 RPC 와
        // NetworkVariable 이 같은 프레임에 온다는 보장이 없어서 한 프레임으로는 못 가린다.
        private const float DecideDelay = 0.25f;

        private static MonsterBrain _brain;
        private static MonsterVentSync _sync;
        private static float _nextSearchTime;

        [SerializeField]
        private AudioSource _crawl;

        [SerializeField]
        private AudioVolumeBinding _binding;

        // 빠져나올 때만 울리는 덮개 소리.
        [SerializeField]
        private AudioSource _open;

        // 이 소리가 붙은 환풍구.
        [SerializeField]
        private MonsterVent _vent;

        // 같은 루프가 매번 똑같이 들리지 않게 이동마다 음높이를 조금 흔든다.
        [SerializeField]
        private Vector2 _pitchRange = new Vector2(0.92f, 1.08f);

        // 진입 순간 질감을 볼륨 100%로 꽂아 넣으면 테이프를 중간부터 트는 소리가 난다.
        [SerializeField]
        private float _fadeInSeconds = 0.35f;

        [SerializeField]
        private float _fadeOutSeconds = 0.25f;

        // 이벤트를 놓쳐도 소리가 영원히 남지 않게 하는 안전장치.
        [SerializeField]
        private float _maxSeconds = 15f;

        // 들어간 환풍구에서의 크기. 나올 환풍구에 닿을 때 1이 된다. 다른 층·먼 곳에서도 들리는
        // 최소 크기는 AudioSource 의 거리 곡선(가장 멀어도 25%)이 정한다.
        [SerializeField, Range(0f, 1f)]
        private float _startLoudness = 0.6f;

        private bool _subscribed;
        private bool _travelling;
        private bool _wasShaking;
        private float _travellingFor;
        private float _decideIn;
        private float _current;
        private float _progress;
        private float _travelSeconds;
        private Vector3 _routeFrom;
        private Vector3 _routeTo;
        private Vector3 _homeLocalPosition;

        // 넷코드가 실제로 돌 때만 IsInVent 가 의미 있다. 샌드박스처럼 스폰되지 않은
        // 씬에서는 항상 false 라서, 믿으면 전부 탈출로 읽힌다.
        private bool TrustSync => _sync != null && _sync.IsSpawned;

        private void Awake()
        {
            if (_crawl == null)
            {
                _crawl = GetComponent<AudioSource>();
            }

            if (_binding == null)
            {
                _binding = GetComponent<AudioVolumeBinding>();
            }

            _crawl.loop = true;
            _crawl.playOnAwake = false;
            _homeLocalPosition = _crawl.transform.localPosition;
            if (_open != null)
            {
                _open.loop = false;
                _open.playOnAwake = false;
            }
        }

        private void OnEnable()
        {
            _current = 0f;
            _binding.ExternalMultiplier = 0f;
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            _travelling = false;
            _decideIn = 0f;
            if (_crawl != null && _crawl.isPlaying)
            {
                _crawl.Stop();
            }

            if (_crawl != null)
            {
                _crawl.transform.localPosition = _homeLocalPosition;
            }
        }

        private void Update()
        {
            Refresh();
            WatchCover();
            Advance();
        }

        // 괴물이 늦게 스폰되거나 씬이 바뀌면 참조가 끊긴다. 주기적으로 다시 잡는다.
        private void Refresh()
        {
            if ((_brain == null || _sync == null) && Time.unscaledTime >= _nextSearchTime)
            {
                _nextSearchTime = Time.unscaledTime + SearchInterval;
                if (_brain == null)
                {
                    _brain = Object.FindFirstObjectByType<MonsterBrain>();
                }

                if (_sync == null)
                {
                    _sync = Object.FindFirstObjectByType<MonsterVentSync>();
                }
            }

            if (_brain == null)
            {
                _subscribed = false;
                return;
            }

            // 브레인을 찾은 건 환풍구 하나지만 구독은 환풍구마다 따로 해야 한다.
            if (!_subscribed)
            {
                Subscribe();
            }
        }

        // 클라이언트 경로. 서버·샌드박스에서는 브레인 이벤트가 더 정확해서 쓰지 않는다.
        private void WatchCover()
        {
            if (_vent == null || !TrustSync)
            {
                _wasShaking = _vent != null && _vent.IsShaking;
                return;
            }

            bool shaking = _vent.IsShaking;
            if (shaking && !_wasShaking)
            {
                _decideIn = DecideDelay;
            }

            _wasShaking = shaking;

            if (_decideIn <= 0f)
            {
                return;
            }

            _decideIn -= Time.deltaTime;
            if (_decideIn > 0f)
            {
                return;
            }

            if (_sync.IsInVent)
            {
                // 덮개가 흔들린 뒤 DecideDelay 만큼 늦게 알았으니 그만큼 이미 이동한 것으로 친다.
                StartCrawl(DecideDelay);
            }
            else
            {
                StopCrawl();
                PlayOpen();
            }
        }

        private void Advance()
        {
            if (_travelling)
            {
                _travellingFor += Time.deltaTime;

                // 싱크가 없으면 브레인 이벤트가 끝내 주고, 그마저 놓치면 제한 시간이 끝낸다.
                bool stillInside = !TrustSync || _sync.IsInVent;
                if (!stillInside || _travellingFor > _maxSeconds)
                {
                    StopCrawl();
                }
                else
                {
                    _progress =
                        _travelSeconds > 0f ? Mathf.Clamp01(_travellingFor / _travelSeconds) : 1f;
                    _crawl.transform.position = Vector3.Lerp(_routeFrom, _routeTo, _progress);
                }
            }

            // 들어갈 때는 서서히 차오르고, 나오면 서서히 빠진다. 이동하면서 점점 커진다.
            float target = _travelling ? 1f : 0f;
            float seconds = _travelling ? _fadeInSeconds : _fadeOutSeconds;
            float step = seconds > 0f ? Time.deltaTime / seconds : 1f;
            _current = Mathf.MoveTowards(_current, target, step);
            _binding.ExternalMultiplier = _current * Mathf.Lerp(_startLoudness, 1f, _progress);

            // 다 빠지면 다음 이동을 위해 소리 자리를 들어간 환풍구로 되돌린다.
            if (!_travelling && _current <= 0f && _crawl.isPlaying)
            {
                _crawl.Stop();
                _crawl.transform.localPosition = _homeLocalPosition;
            }
        }

        private void StartCrawl(float alreadyTravelled)
        {
            if (_travelling)
            {
                return;
            }

            _travelling = true;
            _travellingFor = alreadyTravelled;
            _progress = 0f;
            BeginRoute();
            _current = 0f;
            _binding.ExternalMultiplier = 0f;
            _crawl.pitch = Random.Range(_pitchRange.x, _pitchRange.y);
            _crawl.time = 0f;
            _crawl.Play();
        }

        // 소리 자리는 환풍구 위치에서 같은 높이만큼 떨어져 있다. 나올 환풍구에서도 같은 높이로 맞춘다.
        // 클라이언트는 MonsterVentSync 가 받은 위치, 서버·샌드박스는 브레인이 정한 환풍구를 쓴다.
        private void BeginRoute()
        {
            _crawl.transform.localPosition = _homeLocalPosition;
            _routeFrom = _crawl.transform.position;
            _routeTo = _routeFrom;
            _travelSeconds =
                _brain != null && _brain.Settings != null ? _brain.Settings.VentTravelTime : 0f;
            if (_vent == null)
            {
                return;
            }

            Vector3 offset = _routeFrom - _vent.Position;
            if (TrustSync)
            {
                _routeTo = _sync.ExitPosition + offset;
            }
            else if (_brain != null && _brain.ExitVent != null)
            {
                _routeTo = _brain.ExitVent.Position + offset;
            }

            Debug.Log(
                $"[VentCrawlAudio] 기어가는 소리 이동 {_routeFrom:F0} → {_routeTo:F0}, "
                    + $"{Vector3.Distance(_routeFrom, _routeTo):0}m, {_travelSeconds:0.#}초",
                this
            );
        }

        private void StopCrawl()
        {
            _travelling = false;
        }

        private void PlayOpen()
        {
            if (_open == null)
            {
                return;
            }

            _open.Play();
        }

        private void Subscribe()
        {
            if (_brain == null)
            {
                return;
            }

            _brain.VentEntered -= OnVentEntered;
            _brain.VentExited -= OnVentExited;
            _brain.VentEntered += OnVentEntered;
            _brain.VentExited += OnVentExited;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            _subscribed = false;
            if (_brain == null)
            {
                return;
            }

            _brain.VentEntered -= OnVentEntered;
            _brain.VentExited -= OnVentExited;
        }

        private void OnVentEntered(MonsterVent vent)
        {
            if (TrustSync || vent != _vent)
            {
                return;
            }

            StartCrawl(0f);
        }

        // 나오는 환풍구는 들어간 환풍구와 다르다. 어디로 나오든 이동은 끝났으므로
        // 타는 소리는 환풍구를 가리지 않고 끄고, 여는 소리는 나온 환풍구에서만 울린다.
        private void OnVentExited(MonsterVent vent)
        {
            if (TrustSync)
            {
                return;
            }

            StopCrawl();
            if (vent == _vent)
            {
                PlayOpen();
            }
        }
    }
}
