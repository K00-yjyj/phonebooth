using System;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace FactoryEscape.Editor
{
    public static class LobbyChatBuilder
    {
        [MenuItem("Factory Escape/UI/Apply Lobby Chat")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play mode before authoring the lobby.");
            }
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Frontend/Lobby.unity");
            Configure(
                Object.FindFirstObjectByType<LobbyView>(),
                Object.FindFirstObjectByType<LobbyRoster>()
            );
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void Configure(LobbyView view, LobbyRoster roster)
        {
            var source = new SerializedObject(view);
            var list = (RectTransform)source.FindProperty("_playerList").objectReferenceValue;
            var row = (LobbyPlayerRow)source.FindProperty("_playerRowPrefab").objectReferenceValue;
            var prefabPath = AssetDatabase.GetAssetPath(row);
            var editable = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                CompactRow(editable.GetComponent<LobbyPlayerRow>());
                PrefabUtility.SaveAsPrefabAsset(editable, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(editable);
            }
            Place(list, 215.04f, 470, 411, 336);
            list.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 8;
            var old = list.parent.Find("LobbyChat");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
            var chat = roster.GetComponent<LobbyChat>();
            if (chat == null)
            {
                chat = roster.gameObject.AddComponent<LobbyChat>();
            }
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-SpecialElite.asset"
            );
            var emoji = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(
                "Assets/_Project/UI/Fonts/LobbyChat-Emoji.asset"
            );
            var pale = new Color(.90f, .89f, .85f);
            var border = new Color(.58f, .54f, .45f, .8f);
            var panel = DossierUi.Rect(list.parent, "LobbyChat", 204, 826, 434, 338);
            var face = panel.gameObject.AddComponent<LobbyChatFrame>();
            face.color = new Color(.025f, .025f, .02f, .82f);
            var title = Label(
                panel,
                "Title",
                "교신 기록",
                "COMMUNICATION LOG",
                font,
                25,
                12.5f,
                324,
                40,
                30,
                pale
            );
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 30;
            DossierUi.Fill(panel, "Accent", 15, 19, 5, 27, DossierUi.Red);
            DossierUi.Fill(panel, "HeaderRule", 18, 61, 398, 1, border);

            var scrollRoot = DossierUi.Rect(panel, "Scroll", 18, 62, 398, 212);
            var scroll = scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            var viewport = DossierUi.Full(scrollRoot, "Viewport");
            viewport.gameObject.AddComponent<UnityEngine.UI.Image>().color = Color.clear;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>().softness = new Vector2Int(
                0,
                24
            );
            var content = DossierUi.Full(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 12, 12);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fit = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            var history = DossierUi.Text(content, "Messages", "", font, 0, 0, 398, 0, 27, pale);
            history.richText = true;
            history.parseCtrlCharacters = false;
            history.spriteAsset = emoji;
            history.textWrappingMode = TextWrappingModes.Normal;
            history.overflowMode = TextOverflowModes.Overflow;
            history.lineSpacing = 8;
            scroll.viewport = viewport;
            scroll.content = content;

            var inputRect = DossierUi.Rect(panel, "MessageInput", 18, 285, 342, 38);
            var inputFace = inputRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            inputFace.color = new Color(.025f, .025f, .02f, .8f);
            Frame(inputRect, 342, 38, border);
            var input = inputRect.gameObject.AddComponent<TMP_InputField>();
            var textArea = DossierUi.Full(inputRect, "TextArea");
            textArea.offsetMin = new Vector2(10, 3);
            textArea.offsetMax = new Vector2(-10, -3);
            textArea.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var text = DossierUi.Text(textArea, "Text", "", font, 0, 0, 0, 0, 25, pale);
            // TMP centers the caret around the text pivot in Midline alignment.
            text.rectTransform.pivot = new Vector2(0, .5f);
            Stretch(text.rectTransform);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.richText = false;
            text.parseCtrlCharacters = false;
            text.spriteAsset = emoji;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Masking;
            var placeholder = Label(
                textArea,
                "Placeholder",
                "메시지 입력...",
                "Type a message...",
                font,
                0,
                0,
                0,
                0,
                25,
                DossierUi.Pale
            );
            Stretch(placeholder.rectTransform);
            placeholder.margin = new Vector4(8, 0, 0, 0);
            placeholder.alignment = text.alignment;
            input.textViewport = textArea;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.targetGraphic = inputFace;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = LobbyChat.CharacterLimit;
            input.onFocusSelectAll = false;
            input.richText = false;
            input.customCaretColor = true;
            input.caretColor = pale;
            input.caretWidth = 2;

            var sendRect = DossierUi.Rect(panel, "Send", 365, 285, 51, 38);
            var sendFace = sendRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            sendFace.color = new Color(.12f, .10f, .08f, .9f);
            Frame(sendRect, 51, 38, border);
            var send = sendRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            send.targetGraphic = sendFace;
            DossierUi.Fill(sendRect, "ArrowShaft", 15, 18, 21, 2, pale);
            var arrowUp = DossierUi.Fill(sendRect, "ArrowUp", 29, 12, 11, 2, pale);
            arrowUp.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            var arrowDown = DossierUi.Fill(sendRect, "ArrowDown", 30, 25, 11, 2, pale);
            arrowDown.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            var chatView = panel.gameObject.AddComponent<LobbyChatView>();
            var serialized = new SerializedObject(chatView);
            serialized.FindProperty("_chat").objectReferenceValue = chat;
            serialized.FindProperty("_scroll").objectReferenceValue = scroll;
            serialized.FindProperty("_history").objectReferenceValue = history;
            serialized.FindProperty("_input").objectReferenceValue = input;
            serialized.FindProperty("_send").objectReferenceValue = send;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AddTranslations();
        }

        private static void CompactRow(LobbyPlayerRow row)
        {
            var source = new SerializedObject(row);
            T Get<T>(string field)
                where T : Object => (T)source.FindProperty(field).objectReferenceValue;
            var rect = (RectTransform)row.transform;
            rect.sizeDelta = new Vector2(411, 78);
            var layout = row.GetComponent<UnityEngine.UI.LayoutElement>();
            layout.preferredHeight = layout.minHeight = 78;
            var name = Get<TMP_Text>("_name");
            Place(name.rectTransform, 0, 13, 215, 46);
            name.enableAutoSizing = true;
            name.fontSizeMin = 22;
            name.fontSizeMax = 30;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            var slider = Get<UnityEngine.UI.Slider>("_voiceVolume");
            Place((RectTransform)slider.transform, 230, 20, 181, 34);
            // 공통 슬라이더 스타일이 갱신되어도 승인한 로비의 사각 손잡이는 유지한다.
            slider.handleRect.sizeDelta = new Vector2(14, -16);
            var handle = slider.handleRect.GetComponent<UnityEngine.UI.Image>();
            handle.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/_Project/Art/UI/Frontend/SliderCompactKnob.asset"
            );
            handle.preserveAspect = true;
            handle.color = DossierUi.Pale;
            var input = Get<TMP_InputField>("_nickname");
            Place(input.GetComponent<RectTransform>(), 0, 12, 282, 48);
            input.textComponent.fontSize = 27;
            var apply = Get<UnityEngine.UI.Button>("_applyNickname");
            Place(apply.GetComponent<RectTransform>(), 294, 12, 117, 48);
            var label = apply.GetComponentInChildren<TMP_Text>(true);
            label.fontSizeMax = label.fontSize = 28;
            label.fontSizeMin = 23;
            Place(Get<GameObject>("_localMark").GetComponent<RectTransform>(), -18, 9, 4, 53);
            var divider = row.transform.Find("ChatRowDivider") as RectTransform;
            if (divider == null)
            {
                DossierUi.Fill(
                    row.transform,
                    "ChatRowDivider",
                    0,
                    77,
                    411,
                    1,
                    new Color(.55f, .51f, .43f, .3f)
                );
            }
        }

        private static TMP_Text Label(
            Transform parent,
            string name,
            string ko,
            string en,
            TMP_FontAsset font,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color
        )
        {
            var text = DossierUi.Text(parent, name, en, font, x, y, w, h, size, color);
            text.gameObject.AddComponent<DossierText>().Set(ko, en);
            return text;
        }

        private static void Frame(Transform parent, float width, float height, Color color)
        {
            const float Stroke = 2;
            var sideHeight = height - 2 * Stroke;
            DossierUi.Fill(parent, "Top", 0, 0, width, Stroke, color);
            DossierUi.Fill(parent, "Bottom", 0, height - Stroke, width, Stroke, color);
            DossierUi.Fill(parent, "Left", 0, Stroke, Stroke, sideHeight, color);
            DossierUi.Fill(parent, "Right", width - Stroke, Stroke, Stroke, sideHeight, color);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void AddTranslations()
        {
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                    "Assets/_Project/Settings/Localization/Frontend_" + locale + ".asset"
                );
                table.AddEntry("lobbyChatYou", locale == "ko" ? "나" : "You");
                table.AddEntry(
                    "lobbyChatJoined",
                    locale == "ko" ? "{0}님이 입장했습니다." : "{0} joined the lobby."
                );
                table.AddEntry(
                    "lobbyChatLeft",
                    locale == "ko" ? "{0}님이 나갔습니다." : "{0} left the lobby."
                );
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
            }
        }
    }
}
