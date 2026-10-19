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
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = settings.FrameRate;

            // A bounded screen tint preserves the factory's lights and AI visibility rules.
            var offset = (settings.Brightness - 0.5f) * 2f;
            _brightnessOverlay.color =
                offset < 0f
                    ? new Color(0f, 0f, 0f, -offset * 0.22f)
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
