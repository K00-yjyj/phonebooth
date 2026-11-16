using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    public static class DossierUi
    {
        public static readonly Color Ink = new(.12f, .115f, .095f, 1);
        public static readonly Color Pale = new(.70f, .68f, .62f, 1);
        public static readonly Color Red = new(.385f, .18f, .122f, 1);
        public static readonly Color PaperTint = new(.97f, .92f, .83f, 1);
        public static readonly Color BackdropTint = new(.24f, .24f, .24f, 1);
        public static readonly Rect PaperUv = new(.012f, .012f, .976f, .976f);

        public static float Ease(float progress, float x1, float y1, float x2, float y2)
        {
            float low = 0,
                high = 1;
            for (int i = 0; i < 14; i++)
            {
                float t = (low + high) * .5f;
                float x = 3 * (1 - t) * (1 - t) * t * x1 + 3 * (1 - t) * t * t * x2 + t * t * t;
                if (x < progress)
                {
                    low = t;
                }
                else
                {
                    high = t;
                }
            }
            float p = (low + high) * .5f;
            return 3 * (1 - p) * (1 - p) * p * y1 + 3 * (1 - p) * p * p * y2 + p * p * p;
        }

        public static RectTransform Rect(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h
        )
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public static RectTransform Full(Transform parent, string name)
        {
            var rect = Rect(parent, name, 0, 0, 0, 0);
            rect.anchorMax = Vector2.one;
            rect.anchorMin = Vector2.zero;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Fill(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            Color color
        )
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TMP_Text Text(
            Transform parent,
            string name,
            string value,
            TMP_FontAsset font,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color,
            bool centered = false
        )
        {
            var label = Rect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.text = value;
            label.alignment = centered
                ? TextAlignmentOptions.MidlineGeoAligned
                : TextAlignmentOptions.TopLeft;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.gameObject.AddComponent<LocalizedFontBinding>();
            return label;
        }

        public static Button Button(
            Transform parent,
            string name,
            string value,
            TMP_FontAsset font,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color,
            UnityAction action = null
        )
        {
            var image = Fill(parent, name, x, y, w, h, Color.clear);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1, 1, 1, .15f);
            colors.pressedColor = new Color(.5f, .25f, .2f, .25f);
            button.colors = colors;
            var label = Text(button.transform, "Label", value, font, 0, 0, w, h, size, color, true);
            FrontendButtonStyle.Apply(button, Red);
            label.transform.SetParent(button.transform.Find("ButtonSurface"), false);
            if (action != null)
            {
                button.onClick.AddListener(action);
            }
            return button;
        }

        public static Slider Slider(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            Color color
        )
        {
            var rect = Rect(parent, name, x, y, width, 38);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var slider = rect.gameObject.AddComponent<Slider>();
            Fill(rect, "Track", 0, 18, width, 2, new Color(.35f, .32f, .26f, .6f));
            var fillArea = Rect(rect, "FillArea", 0, 17, width, 3);
            var fill = Fill(fillArea, "Fill", 0, 0, width, 3, color);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Rect(rect, "HandleArea", 0, 0, width, 38);
            var handle = Fill(handleArea, "Handle", 0, 5, 7, 28, color);
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.sizeDelta = new Vector2(7, -10);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            return slider;
        }
    }
}
