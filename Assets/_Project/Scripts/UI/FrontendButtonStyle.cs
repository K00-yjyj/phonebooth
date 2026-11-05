using TMPro;
using UnityEngine;

namespace FactoryEscape.UI
{
    public static class FrontendButtonStyle
    {
        public static void Apply(UnityEngine.UI.Button button)
        {
            Apply(button, new Color(174f / 255f, 45f / 255f, 39f / 255f));
        }

        public static void Apply(UnityEngine.UI.Button button, Color accent)
        {
            foreach (
                string name in new[]
                {
                    "Border",
                    "ButtonFrame",
                    "BorderTop",
                    "BorderBottom",
                    "BorderLeft",
                    "BorderRight",
                }
            )
            {
                var border = button.transform.Find(name);
                if (border != null)
                {
                    border.gameObject.SetActive(false);
                }
            }
            var surface = button.transform.Find("ButtonSurface") as RectTransform;
            if (surface == null)
            {
                surface = CreateRect(button.transform, "ButtonSurface");
            }
            var group = surface.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = surface.gameObject.AddComponent<CanvasGroup>();
            }
            var previousFace = surface.GetComponent<DossierButtonSurface>();
            if (previousFace != null)
            {
                previousFace.enabled = false;
            }
            foreach (string name in new[] { "AssetBrush", "AssetButtonBed", "AssetButtonRim" })
            {
                var decoration = surface.Find(name);
                if (decoration != null)
                {
                    decoration.gameObject.SetActive(false);
                }
            }
            var track = Line(surface, "LogoUnderlineTrack", 2, .24f, accent);
            var underline = Line(surface, "LogoUnderline", 4, 0, accent);
            track.transform.SetAsFirstSibling();
            underline.transform.SetSiblingIndex(1);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            var face = button.GetComponent<UnityEngine.UI.Image>();
            if (face != null && label != null)
            {
                face.color = Color.clear;
                if (button.targetGraphic == face)
                {
                    button.targetGraphic = label;
                    var colors = button.colors;
                    colors.normalColor = Color.white;
                    colors.highlightedColor = Color.white;
                    colors.selectedColor = Color.white;
                    colors.pressedColor = new Color(.8f, .76f, .7f);
                    colors.disabledColor = new Color(1, 1, 1, .45f);
                    colors.fadeDuration = .1f;
                    button.colors = colors;
                }
            }
            var feedback = button.GetComponent<FrontendButtonFeedback>();
            if (feedback == null)
            {
                feedback = button.gameObject.AddComponent<FrontendButtonFeedback>();
            }
            feedback.ConfigureUnderline(surface, group, underline);
        }

        private static UnityEngine.UI.Image Line(
            Transform parent,
            string name,
            float height,
            float alpha,
            Color accent
        )
        {
            var rect = parent.Find(name) as RectTransform;
            if (rect == null)
            {
                rect = CreateRect(parent, name);
            }
            rect.anchorMin = new Vector2(.17f, .12f);
            rect.anchorMax = new Vector2(.83f, .12f);
            rect.pivot = new Vector2(0, .5f);
            rect.offsetMin = new Vector2(0, -height * .5f);
            rect.offsetMax = new Vector2(0, height * .5f);
            var image = rect.GetComponent<UnityEngine.UI.Image>();
            if (image == null)
            {
                image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            }
            image.sprite = null;
            image.type = UnityEngine.UI.Image.Type.Simple;
            image.color = new Color(accent.r, accent.g, accent.b, alpha);
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform CreateRect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
