using System.Collections;
using FactoryEscape.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.Escape
{
    // 엘리베이터가 출발하면 모든 화면에 띄우는 간단한 결과. 잠깐 흔들림을 보여 준 뒤 어둡게 덮고 내 결과와 탈출 인원을 쓴다.
    // 정식 결과 화면(S15P31E107-161)이 생기면 그쪽으로 바꾼다. 씬이 바뀌면(로비 복귀) 함께 사라진다.
    public sealed class EscapeResultScreen : MonoBehaviour
    {
        public enum Outcome
        {
            Escaped,
            LeftBehind,
            Dead,
        }

        // 엘리베이터 입장 연출(30000)보다 위, 로딩 화면(31000)보다 아래에 그린다.
        private const int SortingOrder = 30500;
        private const float DelaySeconds = 1.5f;
        private const float FadeSeconds = 1.5f;

        private CanvasGroup _group;

        public static void Show(Outcome outcome, int escaped, int total)
        {
            var root = new GameObject(
                "EscapeResult",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasGroup)
            );
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var screen = root.AddComponent<EscapeResultScreen>();
            screen._group = root.GetComponent<CanvasGroup>();
            screen._group.alpha = 0f;

            var background = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(Image)
            ).GetComponent<Image>();
            background.transform.SetParent(root.transform, false);
            background.color = Color.black;
            Stretch(background.rectTransform);

            string title = outcome switch
            {
                Outcome.Escaped => "hudEscapeSuccess",
                Outcome.Dead => "hudEscapeDead",
                _ => "hudEscapeLeftBehind",
            };
            CreateText(root.transform, Translate(title), 72f, new Vector2(0f, 40f));
            CreateText(
                root.transform,
                Translate("hudEscapeCount", escaped, total),
                36f,
                new Vector2(0f, -50f)
            );
            screen.StartCoroutine(screen.FadeIn());
        }

        private IEnumerator FadeIn()
        {
            yield return new WaitForSeconds(DelaySeconds);
            for (float elapsed = 0f; elapsed < FadeSeconds; elapsed += Time.deltaTime)
            {
                _group.alpha = elapsed / FadeSeconds;
                yield return null;
            }

            _group.alpha = 1f;
        }

        private static string Translate(string entry, params object[] arguments)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                entry,
                arguments
            );
        }

        private static void CreateText(Transform parent, string text, float size, Vector2 position)
        {
            var label = new GameObject(
                "Text",
                typeof(RectTransform),
                typeof(TextMeshProUGUI)
            ).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.gameObject.AddComponent<LocalizedFontBinding>();
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.9f, 0.88f, 0.82f);
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(1600f, size * 1.6f);
            label.rectTransform.anchoredPosition = position;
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
