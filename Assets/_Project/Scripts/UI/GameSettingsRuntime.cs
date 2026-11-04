using System.Collections;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    public sealed class GameSettingsRuntime : MonoBehaviour
    {
        private UnityEngine.UI.Image _brightnessOverlay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var root = new GameObject("GameSettingsRuntime");
            DontDestroyOnLoad(root);
            root.AddComponent<GameSettingsRuntime>();
        }

        private void Awake()
        {
            var overlayRoot = new GameObject(
                "BrightnessOverlay",
                typeof(RectTransform),
                typeof(Canvas)
            );
            overlayRoot.transform.SetParent(transform, false);
            var canvas = overlayRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var imageRoot = new GameObject(
                "Tint",
                typeof(RectTransform),
                typeof(UnityEngine.UI.Image)
            );
            imageRoot.transform.SetParent(overlayRoot.transform, false);
            var rect = imageRoot.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _brightnessOverlay = imageRoot.GetComponent<UnityEngine.UI.Image>();
            _brightnessOverlay.raycastTarget = false;
            GameSettings.Changed += Apply;
            Apply();
        }

        private IEnumerator Start()
        {
            yield return LocalizationSettings.InitializationOperation;
            Apply();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Apply;
        }

        private void Apply()
        {
            var settings = GameSettings.Current;
            AudioListener.volume = settings.MasterVolume;
            // 무제한(-1)에서 VSync까지 끄면 메인 화면처럼 가벼운 장면이 수천 FPS로 돌며 GPU·CPU를 다 쓴다.
            // 무제한은 모니터 주사율에 맞추고, 숫자 제한은 VSync를 끄고 그 값으로 막는다.
            bool unlimited = settings.FrameRate < 0;
            QualitySettings.vSyncCount = unlimited ? 1 : 0;
            Application.targetFrameRate = unlimited ? -1 : settings.FrameRate;

            // A bounded screen tint preserves the factory's lights and AI visibility rules.
            var offset = (settings.Brightness - 0.5f) * 2f;
            _brightnessOverlay.color =
                offset < 0f
                    ? new Color(0f, 0f, 0f, -offset * 0.8f)
                    : new Color(1f, 1f, 1f, offset * 0.08f);

            if (LocalizationSettings.InitializationOperation.IsDone)
            {
                var locale = LocalizationSettings.AvailableLocales.GetLocale(settings.Language);
                if (locale != null && LocalizationSettings.SelectedLocale != locale)
                {
                    LocalizationSettings.SelectedLocale = locale;
                }
            }
        }
    }
}
