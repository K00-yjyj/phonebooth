using System;
using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.Escape
{
    // 시작·탈출 엘리베이터의 입장 연출. 어두운 화면에서 눈을 뜨고, 칸이 덜컹거리며 조명이 깜빡인 뒤 문이 열린다.
    // 모든 피어가 같은 시점(전원 로드 완료)에 각자 재생한다. 맵이 시드로 각자 만들어지므로 네트워크 오브젝트가 아니다.
    // 살아 있는 사람이 모두 칸에서 나가면 서버가 문을 닫으라고 알리고, 문은 닫힌 채로 남는다.
    // 탈출 목표를 채우면 문이 다시 열리고, 안의 닫기 버튼으로 출발한다(ElevatorSync가 모든 피어에 같은 순서로 알린다).
    public sealed class ElevatorEntrySequence : MonoBehaviour
    {
        // 로딩 화면(31000)이 걷히면 바로 아래에 이 화면이 깔려 있어야 하므로 그보다 아래, HUD보다 위에 그린다.
        private const int EyeSortingOrder = 30000;

        [SerializeField]
        private ElevatorDoor _door;

        // 범위 값(center·size)만 쓴다. 이 범위를 사람이 모두 벗어나면 문을 닫는다.
        [SerializeField]
        private BoxCollider _boardingArea;

        [SerializeField]
        private Transform[] _shakeParts; // 덜컹거릴 칸의 구조물·소품

        [SerializeField]
        private ElevatorButtonLamp _departLamp; // 닫기 버튼 불빛. 출발 대기부터 켜진다. 없으면 null

        [SerializeField]
        private Light[] _lights; // 깜빡일 조명

        [SerializeField]
        private float _darkSeconds = 1.5f;

        [SerializeField]
        private float _eyeOpenSeconds = 2.5f;

        // 0 = 감음, 1 = 완전히 뜸. 반쯤 떴다가 한 번 감고 다시 뜬다.
        [SerializeField]
        private AnimationCurve _eyeOpen = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.35f, 0.3f),
            new Keyframe(0.5f, 0.05f),
            new Keyframe(1f, 1f)
        );

        [SerializeField]
        private float _shakeSeconds = 4f; // 눈을 뜨기 시작할 때부터 센다

        [SerializeField]
        private float _shakeAmount = 0.02f;

        [SerializeField]
        private float _doorDelay = 0.7f; // 흔들림이 멎고 문이 열리기까지

        // 문틀에 걸친 사람이 닫히는 문짝에 끼지 않도록 탑승 범위보다 이만큼 더 나가야 나간 것으로 본다.
        [SerializeField]
        private float _exitMargin = 1.5f;

        private bool _played;
        private bool _closed;
        private bool _reopened;
        private bool _departing;
        private bool _departed;

        // 탈출 목표를 채워 문이 다시 열렸고 아직 출발하지 않았다. 닫기 버튼을 누를 수 있다.
        public bool CanDepart => _reopened && !_departing && !_departed;

        // 닫기 버튼을 눌러 출발 대기 중이다. 이때만 열기 버튼으로 취소할 수 있다.
        public bool IsDeparting => _departing;

        public bool IsDoorClosed => _door.IsClosed;

        // 입장 연출이 끝나 시작 엘리베이터 문이 처음 열린 순간. 모든 피어에서 각자 발생한다. 안내 방송이 받는다.
        public static event System.Action EntryDoorOpened;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            EntryDoorOpened = null;
        }

        private void Awake()
        {
            // 혼자 플레이(PlayerSpawner가 없는 씬)에서도 연출을 볼 수 있게 네트워크가 없으면 Start에서 바로 시작한다.
            // 멀티에서는 전원 로드 완료 신호가 이 오브젝트의 Start보다 먼저 올 수 있으므로 Awake에서 구독한다.
            var network = NetworkManager.Singleton;
            if (network != null && network.IsListening)
            {
                network.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            }
        }

        private void Start()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                Play();
            }
        }

        private void OnDestroy()
        {
            var network = NetworkManager.Singleton;
            if (network != null && network.SceneManager != null)
            {
                network.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }
        }

        private void OnLoadEventCompleted(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut
        )
        {
            if (sceneName == NetworkSession.GameSceneName)
            {
                Play();
            }
        }

        // 서버가 보낸 문 닫기 신호를 모든 피어가 실행한다.
        internal void CloseForGood()
        {
            _closed = true;
            _door.Close();
        }

        // 탈출 목표를 채우면 닫혔던 문을 다시 열고 다시 닫지 않는다. 입장 연출이 아직 진행 중이면 그쪽의 닫기도 막는다.
        internal void Reopen()
        {
            _closed = true;
            _reopened = true;
            _door.Open();
        }

        internal void BeginDeparture()
        {
            _departing = true;
            _door.Close();
            SetDepartLamp(true);
        }

        internal void CancelDeparture()
        {
            _departing = false;
            _door.Open();
            SetDepartLamp(false);
        }

        private void SetDepartLamp(bool lit)
        {
            if (_departLamp != null)
            {
                _departLamp.SetLit(lit);
            }
        }

        // 출발이 확정됐다. 칸을 흔들어 움직이는 느낌을 준다.
        internal void Depart()
        {
            _departing = false;
            _departed = true;
            _door.Close();
            if (_door.Audio != null)
            {
                _door.Audio.StartRide();
            }

            StartCoroutine(Shake());
        }

        // 탑승 범위 안인지. 탈출자 판정(서버)과 버튼 사용 조건이 같이 쓴다.
        public bool IsInside(Vector3 position)
        {
            var halfSize = _boardingArea.size * 0.5f;
            var local =
                _boardingArea.transform.InverseTransformPoint(position) - _boardingArea.center;
            return Mathf.Abs(local.x) < halfSize.x
                && Mathf.Abs(local.y) <= halfSize.y
                && Mathf.Abs(local.z) < halfSize.z;
        }

        private void Play()
        {
            if (_played)
            {
                return;
            }

            _played = true;
            StartCoroutine(Sequence());
        }

        private IEnumerator Sequence()
        {
            _door.CloseImmediately();
            var eyes = CreateEyes();

            yield return new WaitForSeconds(_darkSeconds);

            var audio = _door.Audio;
            if (audio != null)
            {
                audio.StartRide();
            }

            var shake = StartCoroutine(Shake());
            for (float elapsed = 0f; elapsed < _eyeOpenSeconds; elapsed += Time.deltaTime)
            {
                eyes.SetOpen(_eyeOpen.Evaluate(elapsed / _eyeOpenSeconds));
                yield return null;
            }

            eyes.Destroy();
            yield return shake;
            if (audio != null)
            {
                audio.StopRide();
                audio.PlayArrival();
            }
            yield return new WaitForSeconds(_doorDelay);

            // 늦게 연출을 시작한 클라이언트에 닫기 신호가 먼저 왔으면 다시 열지 않는다.
            if (_closed)
            {
                yield break;
            }

            _door.Open();
            EntryDoorOpened?.Invoke();

            var network = NetworkManager.Singleton;
            bool decides = network == null || !network.IsListening || network.IsServer;
            if (!decides)
            {
                yield break;
            }

            yield return new WaitUntil(() => _door.IsOpen);
            yield return new WaitUntil(EveryoneLeft);
            if (_closed)
            {
                yield break;
            }

            if (ElevatorSync.Instance != null)
            {
                ElevatorSync.Instance.CloseEntryDoor();
            }
            else
            {
                CloseForGood();
            }
        }

        private IEnumerator Shake()
        {
            var origins = Array.ConvertAll(_shakeParts, part => part.localPosition);
            var intensities = Array.ConvertAll(_lights, light => light.intensity);
            for (float elapsed = 0f; elapsed < _shakeSeconds; elapsed += Time.deltaTime)
            {
                for (int i = 0; i < _shakeParts.Length; i++)
                {
                    _shakeParts[i].localPosition =
                        origins[i] + UnityEngine.Random.insideUnitSphere * _shakeAmount;
                }

                for (int i = 0; i < _lights.Length; i++)
                {
                    _lights[i].intensity =
                        intensities[i] * (UnityEngine.Random.value < 0.15f ? 0.2f : 1f);
                }

                yield return null;
            }

            for (int i = 0; i < _shakeParts.Length; i++)
            {
                _shakeParts[i].localPosition = origins[i];
            }

            for (int i = 0; i < _lights.Length; i++)
            {
                _lights[i].intensity = intensities[i];
            }
        }

        private bool EveryoneLeft()
        {
            var halfSize = _boardingArea.size * 0.5f + Vector3.one * _exitMargin;
            foreach (var target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                var local =
                    _boardingArea.transform.InverseTransformPoint(target.Position)
                    - _boardingArea.center;
                if (
                    Mathf.Abs(local.x) < halfSize.x
                    && Mathf.Abs(local.y) < halfSize.y
                    && Mathf.Abs(local.z) < halfSize.z
                )
                {
                    return false;
                }
            }

            return true;
        }

        private static Eyes CreateEyes()
        {
            var canvasObject = new GameObject("EntryEyes", typeof(RectTransform), typeof(Canvas));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = EyeSortingOrder;

            var image = new GameObject(
                "EyeMask",
                typeof(RectTransform),
                typeof(RawImage)
            ).GetComponent<RawImage>();
            image.transform.SetParent(canvasObject.transform, false);
            image.raycastTarget = false;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero;
            image.rectTransform.offsetMax = Vector2.zero;

            var eyes = new Eyes(canvasObject);
            image.texture = eyes.Mask;
            eyes.SetOpen(0f);
            return eyes;
        }

        // 화면을 덮는 작은 검은 마스크. 눈 모양으로 가운데가 뚫리고, 화면 크기로 늘어나며 가장자리가 저절로 흐려진다.
        private sealed class Eyes
        {
            private const int Width = 160;
            private const int Height = 90;

            private readonly GameObject _canvas;
            private readonly Color32[] _pixels = new Color32[Width * Height];

            public Eyes(GameObject canvas)
            {
                _canvas = canvas;
                Mask = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
            }

            public Texture2D Mask { get; }

            // 0 = 감음, 1 = 완전히 뜸. 덜 떴을수록 눈 틈이 좁고 가장자리가 더 흐리며 화면 전체도 어둡다.
            public void SetOpen(float open)
            {
                open = Mathf.Clamp01(open);
                float softness = Mathf.Lerp(0.35f, 0.15f, open);
                float light = Mathf.Clamp01(open * 1.5f);
                for (int y = 0; y < Height; y++)
                {
                    float v = Mathf.Abs((y + 0.5f) / Height * 2f - 1f);
                    for (int x = 0; x < Width; x++)
                    {
                        float u = (x + 0.5f) / Width * 2f - 1f;

                        // 가운데가 넓고 양 끝이 좁은 눈 모양 틈. 다 뜨면 화면 모서리까지 열린다.
                        float lid = open * 1.4f * Mathf.Sqrt(1f - u * u * (1f - open * 0.8f));
                        float covered = Mathf.SmoothStep(
                            0f,
                            1f,
                            (v - lid + softness) / (2f * softness)
                        );
                        float alpha = 1f - (1f - covered) * light;
                        _pixels[y * Width + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
                    }
                }

                Mask.SetPixels32(_pixels);
                Mask.Apply();
            }

            public void Destroy()
            {
                UnityEngine.Object.Destroy(Mask);
                UnityEngine.Object.Destroy(_canvas);
            }
        }
    }
}
