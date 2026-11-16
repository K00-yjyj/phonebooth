using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering.Universal;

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

        // 화면 모드·해상도(S15P31E107-465). 이미 같은 상태면 건드리지 않아 창을 깜빡이지 않는다.
        // 에디터에서는 Screen.SetResolution이 Game 뷰를 바꾸지 않으므로 빌드에서만 보인다.
        private static void ApplyDisplay(GameSettingsData settings)
        {
            var mode = settings.DisplayMode switch
            {
                1 => FullScreenMode.ExclusiveFullScreen,
                2 => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow,
            };
            int width = settings.ResolutionWidth;
            int height = settings.ResolutionHeight;
            if (width <= 0 || height <= 0)
            {
                width = Display.main.systemWidth;
                height = Display.main.systemHeight;
            }

            if (Screen.fullScreenMode == mode && Screen.width == width && Screen.height == height)
            {
                return;
            }

            Screen.SetResolution(width, height, mode);
        }

        private void Apply()
        {
            var settings = GameSettings.Current;
            AudioListener.volume = settings.MasterVolume;
            if (TryGetQualityLevels(out var levels))
            {
                int level = settings.Quality switch
                {
                    GraphicsQuality.Low => levels.Low,
                    GraphicsQuality.Medium => levels.Medium,
                    _ => levels.High,
                };
                if (QualitySettings.GetQualityLevel() != level)
                {
                    QualitySettings.SetQualityLevel(level);
                }
            }
            // 무제한(-1)에서 VSync까지 끄면 메인 화면처럼 가벼운 장면이 수천 FPS로 돌며 GPU·CPU를 다 쓴다.
            // 무제한은 모니터 주사율에 맞추고, 숫자 제한은 VSync를 끄고 그 값으로 막는다.
            bool unlimited = settings.FrameRate < 0;
            QualitySettings.vSyncCount = unlimited ? 1 : 0;
            Application.targetFrameRate = unlimited ? -1 : settings.FrameRate;
            ApplyDisplay(settings);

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

        internal static bool TryGetQualityLevels(out (int Low, int Medium, int High) levels)
        {
            string[] names = QualitySettings.names;
            levels = (
                Array.IndexOf(names, "Low"),
                Array.IndexOf(names, "Medium"),
                Array.IndexOf(names, "High")
            );
            if (
                levels.High < 0
                || QualitySettings.GetRenderPipelineAssetAt(levels.High)
                    is not UniversalRenderPipelineAsset
            )
            {
                levels.High = Array.IndexOf(names, "Ultra");
            }

            if (levels.Low < 0 || levels.Medium < 0 || levels.High < 0)
            {
                return false;
            }

            var low =
                QualitySettings.GetRenderPipelineAssetAt(levels.Low)
                as UniversalRenderPipelineAsset;
            var medium =
                QualitySettings.GetRenderPipelineAssetAt(levels.Medium)
                as UniversalRenderPipelineAsset;
            var high =
                QualitySettings.GetRenderPipelineAssetAt(levels.High)
                as UniversalRenderPipelineAsset;
            return low != null
                && medium != null
                && high != null
                && low != medium
                && medium != high
                && low != high;
        }
    }
}
