using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 게임 씬으로 넘어가기 시작하면 전원에게 로딩 화면을 띄우고, 서버가 "전원 로드 완료"(LoadEventCompleted)를 보내면 함께 닫는다.
    // 서버는 같은 프레임에 캐릭터·괴물을 스폰한다(PlayerSpawner·MonsterSpawner).
    // 이 신호는 서버가 직접 보내므로 클라이언트 쪽 씬 오브젝트가 덜 만들어졌어도 로딩 화면에 갇히지 않는다.
    // 씬이 바뀌어도 남아야 하므로 GameSettingsRuntime처럼 실행 시 직접 만든다.
    // 문구는 번역 테이블(Frontend)에 항목을 추가한 뒤 넣는다. 지금은 어두운 화면과 움직이는 점만 보여 준다.
    public sealed class LoadingScreen : MonoBehaviour
    {
        // 밝기 보정(32000)이 로딩 화면에도 적용되도록 그보다 아래에 그린다.
        private const int SortingOrder = 31000;
        private const int DotCount = 3;
        private const float DotSize = 28f;
        private const float DotSpacing = 56f;

        // 씬이 바뀌는 사이에는 카메라가 하나도 없어 화면이 비므로 로딩 화면이 자기 카메라를 함께 켠다.
        private const float LoadingCameraDepth = -100f;

        // 입장할 때 게임 화면이 툭 나타나지 않게 서서히 걷어 낸다. 들어갈 때는 로비가 바로 사라지므로 바로 덮는다.
        private const float FadeOutSeconds = 0.5f;
        private const float DotCycleSeconds = 1.2f;

        // 게임 씬 기본 환경광과 같은 색이라 입장할 때 화면이 튀지 않는다.
        private static readonly Color _backgroundColor = new Color(0.04f, 0.045f, 0.05f, 1f);

        private readonly Image[] _dots = new Image[DotCount];
        private GameObject _canvas;
        private CanvasGroup _group;
        private bool _closing;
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

            for (int i = 0; i < DotCount; i++)
            {
                var dot = CreateImage($"Dot{i + 1}", _canvas.transform, Color.white);
                dot.raycastTarget = false;
                var rect = dot.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(DotSize, DotSize);
                rect.anchoredPosition = new Vector2((i - (DotCount - 1) / 2f) * DotSpacing, 0f);
                _dots[i] = dot;
            }

            _canvas.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_sceneManager != null)
            {
                _sceneManager.OnSceneEvent -= OnSceneEvent;
            }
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
            if (network == null || !network.IsListening)
            {
                _canvas.SetActive(false);
                return;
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

            float phase = Time.unscaledTime / DotCycleSeconds;
            for (int i = 0; i < DotCount; i++)
            {
                float wave = Mathf.Repeat(phase - i / (float)DotCount, 1f);
                _dots[i].color = new Color(1f, 1f, 1f, Mathf.Lerp(0.2f, 1f, 1f - wave));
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
                _closing = false;
                _group.alpha = 1f;
                _group.blocksRaycasts = true;
                _canvas.SetActive(true);
            }
            else if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted)
            {
                // 걷어 내는 동안에는 게임 조작을 막지 않는다.
                _closing = true;
                _group.blocksRaycasts = false;
                if (sceneEvent.ClientsThatTimedOut.Contains(localId))
                {
                    Debug.LogWarning(
                        "[LoadingScreen] 게임 씬을 제때 열지 못해 서버가 이 클라이언트를 빼고 시작했습니다."
                    );
                }
            }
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
