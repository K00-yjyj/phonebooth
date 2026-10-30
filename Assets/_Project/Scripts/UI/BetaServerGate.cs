using System;
using System.Collections;
using FactoryEscape.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 베타 exe 실행 허용 확인. 시작화면이 처음 열릴 때 한 번만 서버(backend GameController)에 묻고,
    // 응답이 없거나 베타가 닫혀 있으면 화면 전체를 덮어 메뉴를 누를 수 없게 한다. 이미 시작한 판은 확인하지 않는다.
    // 에디터에서는 서버 없이도 개발할 수 있게 건너뛴다.
    public sealed class BetaServerGate : MonoBehaviour
    {
        private const string StatusUrl = "https://k15e107.p.ssafy.io/api/game/status";
        private const int TimeoutSeconds = 5;

        // 로딩 화면(31000) 위, 화면 밝기 보정(32000) 아래.
        private const int SortingOrder = 31500;

        private static bool _passed;

        private TextMeshProUGUI _message;
        private GameObject _buttons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoads()
        {
            if (Application.isEditor)
            {
                return;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!_passed && scene.name == NetworkSession.MenuSceneName)
            {
                Open();
            }
        }

        internal static void Open()
        {
            if (FindFirstObjectByType<BetaServerGate>() != null)
            {
                return;
            }

            new GameObject("[BetaServerGate]").AddComponent<BetaServerGate>().Build();
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // 화면 전체를 덮어 아래 메뉴 클릭을 막는다.
            var cover = CreateRect("Cover", transform);
            Stretch(cover);
            cover.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.025f, 0.97f);

            _message = CreateText(cover, 34f);
            _message.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            _message.rectTransform.sizeDelta = new Vector2(1200f, 200f);

            var buttons = CreateRect("Buttons", cover);
            buttons.sizeDelta = new Vector2(560f, 72f);
            buttons.anchoredPosition = new Vector2(0f, -110f);
            _buttons = buttons.gameObject;
            CreateButton(buttons, -140f, Korean ? "다시 시도" : "RETRY", Check);
            CreateButton(buttons, 140f, Korean ? "게임 종료" : "QUIT", Application.Quit);

            Check();
        }

        private void Check()
        {
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _buttons.SetActive(false);
            _message.text = Korean ? "서버 확인 중..." : "Checking server...";

            bool open;
            using (var request = UnityWebRequest.Get(StatusUrl))
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();
                // 응답은 {"open":true} 한 줄이다. 그 외(404·HTML 오류 페이지·false)는 모두 막는다.
                open =
                    request.result == UnityWebRequest.Result.Success
                    && request.downloadHandler.text.Replace(" ", "").Contains("\"open\":true");
            }

            if (open)
            {
                _passed = true;
                Destroy(gameObject);
                yield break;
            }

            _message.text = Korean
                ? "게임 서버에 연결할 수 없습니다.\n베타 테스트 기간이 끝났거나 서버가 점검 중입니다."
                : "Cannot connect to the game server.\nThe beta test has ended or the server is under maintenance.";
            _buttons.SetActive(true);
        }

        private static bool Korean
        {
            get
            {
                var locale = LocalizationSettings.SelectedLocale;
                return locale == null
                    || locale.Identifier.Code.StartsWith("ko", StringComparison.Ordinal);
            }
        }

        private static void CreateButton(
            RectTransform parent,
            float x,
            string label,
            UnityEngine.Events.UnityAction onClick
        )
        {
            var rect = CreateRect(label, parent);
            rect.sizeDelta = new Vector2(240f, 64f);
            rect.anchoredPosition = new Vector2(x, 0f);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.53f, 0.2f, 0.17f);
            rect.gameObject.AddComponent<Button>().onClick.AddListener(onClick);

            var text = CreateText(rect, 28f);
            Stretch(text.rectTransform);
            text.text = label;
        }

        private static TextMeshProUGUI CreateText(Transform parent, float size)
        {
            var rect = CreateRect("Text", parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.86f, 0.84f, 0.8f);
            text.raycastTarget = false;
            rect.gameObject.AddComponent<LocalizedFontBinding>();
            return text;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = new GameObject(name).AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
