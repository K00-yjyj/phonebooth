using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 메뉴 접속 대기부터 다음 씬이 준비될 때까지 가린다. 게임 씬 이동은 서버의 LoadEventCompleted로 함께 닫는다.
    // 서버는 같은 프레임에 캐릭터·괴물을 스폰한다(PlayerSpawner·MonsterSpawner).
    // 이 신호는 서버가 직접 보내므로 클라이언트 쪽 씬 오브젝트가 덜 만들어졌어도 로딩 화면에 갇히지 않는다.
    // 씬이 바뀌어도 남아야 하므로 GameSettingsRuntime처럼 실행 시 직접 만든다.
    // 검정 배경의 고정된 세로 막대가 차례로 켜지며 대기 상태를 표시한다.
    public sealed class LoadingScreen : MonoBehaviour
    {
        // 밝기 보정(32000) 위에 그려 로딩 배경의 검정을 유지한다.
        private const int SortingOrder = 32001;
        private const int SignalCount = 5;
        private const float SignalWidth = 6f;
        private const float SignalSpacing = 18f;
        private const float SignalHeight = 34f;
        private const float SignalCycleSeconds = 1f;

        // 씬이 바뀌는 사이에는 카메라가 하나도 없어 화면이 비므로 로딩 화면이 자기 카메라를 함께 켠다.
        private const float LoadingCameraDepth = -100f;

        // 입장할 때 게임 화면이 툭 나타나지 않게 서서히 걷어 낸다. 들어갈 때는 로비가 바로 사라지므로 바로 덮는다.
        private const float FadeOutSeconds = 0.5f;

        private static readonly Color _backgroundColor = Color.black;
        private static readonly Color _signalColor = new Color32(174, 45, 39, 255);
        private static LoadingScreen _instance;

        private readonly Image[] _signals = new Image[SignalCount];
        private GameObject _canvas;
        private CanvasGroup _group;
        private bool _closing;
        private bool _connecting;
        private bool _waitingForScene;
        private float _shownAt;
        private NetworkSceneManager _sceneManager;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var root = new GameObject("LoadingScreen");
            DontDestroyOnLoad(root);
            root.AddComponent<LoadingScreen>();
        }

        private void Awake()
        {
            _canvas = new GameObject(
                "LoadingCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster),
                typeof(CanvasGroup)
            );
            _group = _canvas.GetComponent<CanvasGroup>();
            _canvas.transform.SetParent(transform, false);
            var canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 아무것도 그리지 않고 배경색으로만 지운다. 게임 카메라가 켜지면 그 아래에 깔린다.
            var camera = new GameObject("LoadingCamera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(_canvas.transform, false);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = _backgroundColor;
            camera.cullingMask = 0;
            camera.depth = LoadingCameraDepth;

            // 로딩 중에는 뒤에 남은 로비 버튼이 눌리지 않게 화면 전체가 클릭을 막는다.
            var background = CreateImage("Background", _canvas.transform, _backgroundColor);
            var backgroundRect = background.rectTransform;
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;

            for (int i = 0; i < SignalCount; i++)
            {
                var signal = CreateImage($"Signal{i + 1}", _canvas.transform, _signalColor);
                signal.raycastTarget = false;
                var rect = signal.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(SignalWidth, SignalHeight);
                rect.anchoredPosition = new Vector2(
                    (i - (SignalCount - 1) / 2f) * SignalSpacing,
                    0f
                );
                _signals[i] = signal;
            }

            _canvas.SetActive(false);
        }

        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            if (_sceneManager != null)
            {
                _sceneManager.OnSceneEvent -= OnSceneEvent;
            }
        }

        public static void BeginConnection()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._connecting = true;
            _instance._waitingForScene = true;
            _instance.Show();
        }

        public static void CompleteConnection()
        {
            if (_instance != null)
            {
                _instance._connecting = false;
            }
        }

        public static void CancelConnection()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._connecting = false;
            _instance._waitingForScene = false;
            _instance._canvas.SetActive(false);
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;

            // 세션을 새로 열 때마다 씬 관리자가 새로 만들어지므로 바뀌면 다시 구독한다.
            var sceneManager = network != null ? network.SceneManager : null;
            if (sceneManager != _sceneManager)
            {
                if (_sceneManager != null)
                {
                    _sceneManager.OnSceneEvent -= OnSceneEvent;
                }

                _sceneManager = sceneManager;
                if (_sceneManager != null)
                {
                    _sceneManager.OnSceneEvent += OnSceneEvent;
                }
            }

            if (!_canvas.activeSelf)
            {
                return;
            }

            // 연결이 끊겨 메뉴로 돌아가면 바로 닫는다.
            // 인증·Relay 준비 중에는 아직 IsListening이 false이므로 접속 작업이 끝날 때까지 유지한다.
            if (!_connecting && (network == null || !network.IsListening))
            {
                _waitingForScene = false;
                _canvas.SetActive(false);
                return;
            }

            if (
                _waitingForScene
                && !_connecting
                && SceneManager.GetActiveScene().name != NetworkSession.MenuSceneName
                && network.IsConnectedClient
            )
            {
                _waitingForScene = false;
                BeginClose();
            }

            if (_closing)
            {
                _group.alpha -= Time.unscaledDeltaTime / FadeOutSeconds;
                if (_group.alpha <= 0f)
                {
                    _canvas.SetActive(false);
                    return;
                }
            }

            float phase = Mathf.Repeat(Time.unscaledTime - _shownAt, SignalCycleSeconds);
            int litCount = 1 + Mathf.FloorToInt(phase / SignalCycleSeconds * SignalCount);

            for (int i = 0; i < SignalCount; i++)
            {
                var color = _signalColor;
                color.a = i < litCount ? 1f : 0.16f;
                _signals[i].color = color;
            }
        }

        private void OnSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneName != NetworkSession.GameSceneName)
            {
                return;
            }

            ulong localId = NetworkManager.Singleton.LocalClientId;
            if (sceneEvent.SceneEventType == SceneEventType.Load && sceneEvent.ClientId == localId)
            {
                Show();
            }
            else if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted)
            {
                // 걷어 내는 동안에는 게임 조작을 막지 않는다.
                BeginClose();
                if (sceneEvent.ClientsThatTimedOut.Contains(localId))
                {
                    Debug.LogWarning(
                        "[LoadingScreen] 게임 씬을 제때 열지 못해 서버가 이 클라이언트를 빼고 시작했습니다."
                    );
                }
            }
        }

        private void Show()
        {
            _closing = false;
            _shownAt = Time.unscaledTime;
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _canvas.SetActive(true);
        }

        private void BeginClose()
        {
            _closing = true;
            _group.blocksRaycasts = false;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image)
            ).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }
    }
}
