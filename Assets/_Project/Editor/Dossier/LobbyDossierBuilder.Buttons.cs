using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Editor
{
    public static partial class LobbyDossierBuilder
    {
        public static void StyleNicknameRow(LobbyPlayerRow row)
        {
            var serialized = new SerializedObject(row);
            serialized.FindProperty("_showNicknameEditor").boolValue = true;
            var input = (TMP_InputField)serialized.FindProperty("_nickname").objectReferenceValue;
            var apply = (UnityEngine.UI.Button)
                serialized.FindProperty("_applyNickname").objectReferenceValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Place(input.GetComponent<RectTransform>(), 0, 62, 267, 51);
            Place(apply.GetComponent<RectTransform>(), 287, 62, 124, 51);
            input.textComponent.fontSize = 29;
            input.textComponent.color = DossierUi.Pale;
            input.textViewport.anchorMin = Vector2.zero;
            input.textViewport.anchorMax = Vector2.one;
            input.textViewport.offsetMin = new Vector2(12, 4);
            input.textViewport.offsetMax = new Vector2(-12, -4);
            var inputFace = input.GetComponent<UnityEngine.UI.Image>();
            inputFace.material = null;
            inputFace.sprite = null;
            inputFace.color = new Color(.025f, .025f, .02f, .6f);
            StyleSidebarButton(apply);
            var label = apply.GetComponentInChildren<TMP_Text>(true);
            label.fontSize = 34;
            label.fontSizeMax = 34;
        }

        public static void StyleSidebarButton(UnityEngine.UI.Button button)
        {
            FrontendButtonStyle.Apply(button, DossierUi.Red);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.transform.SetParent(button.transform.Find("ButtonSurface"), false);
            label.color = button.name == "Copy" ? DossierUi.Ink : new Color(.94f, .92f, .86f);
            label.fontSize = button.name == "StartWork" ? 46 : 36;
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = button.name == "StartWork" ? 40 : 30;
            label.fontStyle = FontStyles.Normal;
            label.verticalAlignment = VerticalAlignmentOptions.Geometry;
            label.margin = new Vector4(8, 0, 8, 0);
            label.transform.SetAsLastSibling();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.disabledColor = new Color(1, 1, 1, .85f);
            button.colors = colors;
            var feedback = new SerializedObject(button.GetComponent<FrontendButtonFeedback>());
            feedback.FindProperty("_disabledOpacity").floatValue = .8f;
            feedback.ApplyModifiedPropertiesWithoutUndo();
            if (button.name == "Copy" || button.name == "ApplyNickname")
            {
                StyleUtilityBox(button);
            }
        }

        public static void StyleUtilityBox(UnityEngine.UI.Button button)
        {
            var surface = (RectTransform)button.transform.Find("ButtonSurface");
            foreach (string name in new[] { "LogoUnderline", "LogoUnderlineTrack" })
            {
                surface.Find(name).gameObject.SetActive(false);
            }
            bool paper = button.name == "Copy";
            UnityEngine.UI.Image Image(string name, Color color, bool frame)
            {
                var rect = surface.Find(name) as RectTransform;
                if (rect == null)
                {
                    rect = DossierUi.Full(surface, name);
                }
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var image = rect.GetComponent<UnityEngine.UI.Image>();
                if (image == null)
                {
                    image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
                }
                image.sprite = frame
                    ? AssetDatabase.LoadAssetAtPath<Sprite>(Out + "ReadyOutline.asset")
                    : null;
                image.type = frame
                    ? UnityEngine.UI.Image.Type.Sliced
                    : UnityEngine.UI.Image.Type.Simple;
                image.color = color;
                image.raycastTarget = false;
                image.gameObject.SetActive(true);
                return image;
            }
            var face = Image(
                "UtilityBoxFace",
                paper ? new Color(.12f, .11f, .09f, .10f) : new Color(.035f, .035f, .03f, .7f),
                false
            );
            face.transform.SetAsFirstSibling();
            var frame = Image(
                "UtilityBoxFrame",
                paper ? new Color(.16f, .14f, .11f, .85f) : new Color(.65f, .62f, .54f, .8f),
                true
            );
            frame.transform.SetSiblingIndex(1);
            var accent = DossierUi.Red;
            var highlight = Image(
                "UtilityBoxHighlight",
                new Color(accent.r, accent.g, accent.b, 0),
                true
            );
            highlight.transform.SetSiblingIndex(2);
            button
                .GetComponent<FrontendButtonFeedback>()
                .ConfigureBox(surface, surface.GetComponent<CanvasGroup>(), highlight);
        }
    }
}
