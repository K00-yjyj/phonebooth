using System;
using System.IO;
using System.Linq;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FactoryEscape.Editor
{
    public static partial class LobbyDossierBuilder
    {
        private static TMP_FontAsset _font;

        [MenuItem("Factory Escape/UI/Apply Approved Lobby Dossier")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play mode before authoring the lobby.");
            }
            ImportTextures();
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Frontend/Lobby.unity");
            var view = Object.FindFirstObjectByType<LobbyView>();
            var roster = Object.FindFirstObjectByType<FactoryEscape.Networking.LobbyRoster>();
            if (roster.GetComponent<DossierDepartureSync>() == null)
            {
                roster.gameObject.AddComponent<DossierDepartureSync>();
            }
            var canvas = view.GetComponent<Canvas>();
            var source = new SerializedObject(view);
            _font = Font("en");
            var old = canvas.transform.Find("DossierFrame");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
            var oldBackdrop = canvas.transform.Find("DossierElevator");
            if (oldBackdrop != null)
            {
                Object.DestroyImmediate(oldBackdrop.gameObject);
            } // Original hierarchy and component references remain available for comparison.
            foreach (Transform child in canvas.transform)
            {
                child.gameObject.SetActive(false);
            }
            var elevator = DossierUi
                .Full(canvas.transform, "DossierElevator")
                .gameObject.AddComponent<RawImage>();
            elevator.texture = Texture("elevator-clean.png");
            elevator.color = new Color(.42f, .42f, .42f, 1);
            elevator.raycastTarget = false;
            var envelope = elevator.gameObject.AddComponent<AspectRatioFitter>();
            envelope.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            envelope.aspectRatio = elevator.texture.width / (float)elevator.texture.height;

            var frame = new GameObject(
                "DossierFrame",
                typeof(RectTransform),
                typeof(CanvasGroup)
            ).GetComponent<RectTransform>();
            frame.gameObject.layer = canvas.gameObject.layer;
            frame.SetParent(canvas.transform, false);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            frame.sizeDelta = new Vector2(2688, 1520);
            frame.gameObject.AddComponent<DossierFit>();
            var binder = DossierUi.Full(frame, "Binder").gameObject.AddComponent<RawImage>();
            binder.texture = Texture("binder-blank.png");
            binder.raycastTarget = false;

            var sidebar = DossierUi.Full(frame, "WorkerRoster");
            var count = Label(
                sidebar,
                "WorkerCount",
                "작업자 0/4",
                "Workers 0/4",
                .080f,
                .1125f,
                .153f,
                .03f,
                32,
                DossierUi.Pale
            );
            Object.DestroyImmediate(count.GetComponent<DossierText>());
            Label(
                sidebar,
                "JoinCodeLabel",
                "참가 코드",
                "JOIN CODE",
                .091f,
                .176f,
                .126f,
                .026f,
                29,
                _ink
            );
            var code = Label(
                sidebar,
                "JoinCode",
                "------",
                "------",
                .091f,
                .213f,
                .081f,
                .031f,
                39,
                _ink
            );
            Object.DestroyImmediate(code.GetComponent<DossierText>());
            var copy = Click(sidebar, "Copy", "복사", "COPY", .179f, .210f, .044f, .036f, 27, true);
            var playerList = Rect("Players", sidebar, .08f, 470f / 1520f, .153f, 640f / 1520f);
            var layout = playerList.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 23;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            var row = CreateRow(
                (LobbyPlayerRow)source.FindProperty("_playerRowPrefab").objectReferenceValue
            );
            var start = Click(
                sidebar,
                "StartWork",
                "작업 시작",
                "START WORK",
                .080f,
                .780f,
                .153f,
                .060f,
                38,
                true
            );
            var settings = Click(
                sidebar,
                "Settings",
                "설정",
                "SETTINGS",
                .080f,
                .859f,
                .072f,
                .035f,
                28
            );
            var leave = Click(sidebar, "Leave", "나가기", "LEAVE", .161f, .859f, .072f, .035f, 28);

            var pageRoots = new GameObject[TotalPages];
            for (int i = 0; i < pageRoots.Length; i++)
            {
                pageRoots[i] = DossierUi.Full(frame, "Page" + (i + 1).ToString("00")).gameObject;
            }
            var contract = pageRoots[0].transform;
            var title = Label(
                contract,
                "ContractTitle",
                "근   로   계   약   서",
                "EMPLOYMENT CONTRACT",
                .330f,
                .150f,
                .520f,
                .062f,
                54,
                _ink,
                true
            );
            Object.DestroyImmediate(title.GetComponent<DossierText>());
            title.characterSpacing = 7;
            string titleCharacters = "근로계약서";
            for (int i = 0; i < titleCharacters.Length; i++)
            {
                Label(
                    contract,
                    "ContractTitleGlyph" + i,
                    titleCharacters[i].ToString(),
                    "",
                    .480f + i * .044f,
                    .150f,
                    .044f,
                    .062f,
                    58,
                    _ink,
                    true
                );
            }
            Fill(contract, "ContractTitleRule", .330f, .238f, .520f, .0013f, _red);
            var clauses = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                clauses[i] = Label(
                    contract,
                    "Clause" + (i + 1),
                    "",
                    "",
                    .330f,
                    .282f + i * .084f,
                    .520f,
                    .073f,
                    39,
                    _ink
                );
                Object.DestroyImmediate(clauses[i].GetComponent<DossierText>());
            }
            var body = Label(contract, "ContractSource", "", "", 0, 0, 0, 0, 1, Color.clear);
            Object.DestroyImmediate(body.GetComponent<DossierText>());
            body.gameObject.SetActive(false);
            var slots = new ContractStampSlot[4];
            for (int i = 0; i < 4; i++)
            {
                slots[i] = Stamp(contract, i);
            }
            AddMarks(contract);

            for (int i = 0; i < _pages.Length; i++)
            {
                foreach (string locale in new[] { "ko", "en" })
                {
                    var content = DossierUi.Full(pageRoots[i + 1].transform, locale);
                    Tutorial(
                        content,
                        Font(locale),
                        locale,
                        _pages[i],
                        i + 2,
                        Texture("sketch-" + _pages[i].Id + ".png"),
                        Texture("sketch-glassmaze-route.png"),
                        PencilMaterial()
                    );
                    content.gameObject.SetActive(locale == "en");
                }
            }
            Label(
                pageRoots[8].transform,
                "ControlsTitle",
                "조작 안내",
                "CONTROLS",
                .330f,
                .150f,
                .520f,
                .062f,
                64,
                _ink,
                true
            );
            var controls = pageRoots[8].AddComponent<DossierControls>();
            Set(controls, "_font", _font);
            foreach (string locale in new[] { "ko", "en" })
            {
                var content = DossierUi.Full(pageRoots[9].transform, locale);
                Consumables(content, Font(locale), locale);
                content.gameObject.SetActive(locale == "en");
                var revival = DossierUi.Full(pageRoots[10].transform, locale);
                RevivalGuide(revival, Font(locale), locale);
                revival.gameObject.SetActive(locale == "en");
            }
            var footer = DossierUi.Full(frame, "PageNavigation");
            Fill(
                footer,
                "FooterRule",
                .330f,
                .833f,
                .520f,
                .001f,
                new Color(.33f, .30f, .24f, .5f)
            );
            var previous = Click(
                footer,
                "Previous",
                "< 이전",
                "< PREVIOUS",
                .330f,
                .850f,
                .160f,
                .032f,
                30,
                false,
                true
            );
            var next = Click(
                footer,
                "Next",
                "다음 >",
                "NEXT >",
                .715f,
                .850f,
                .135f,
                .032f,
                30,
                false,
                true
            );
            var number = Label(
                footer,
                "PageNumber",
                "1 / " + TotalPages,
                "1 / " + TotalPages,
                .565f,
                .850f,
                .08f,
                .032f,
                29,
                _ink,
                true
            );
            foreach (var button in new[] { previous, next })
            {
                button.transform.Find("ButtonSurface/LogoUnderline").gameObject.SetActive(false);
                button
                    .transform.Find("ButtonSurface/LogoUnderlineTrack")
                    .gameObject.SetActive(false);
            }
            Object.DestroyImmediate(number.GetComponent<DossierText>());
            previous.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.Left;
            next.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.Right;
            string[] tabsKo = { "계약서", "작업 지침", "키 설정", "기타" };
            string[] tabsEn = { "CONTRACT", "GUIDE", "KEYS", "MISC" };
            var tabs = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                tabs[i] = Click(
                    frame,
                    "Index" + i,
                    tabsKo[i],
                    tabsEn[i],
                    .922f,
                    .177f + i * .164f,
                    .019f,
                    .108f,
                    25,
                    false,
                    true
                );
                var text = tabs[i].GetComponentInChildren<TMP_Text>().rectTransform;
                text.anchorMin = text.anchorMax = text.pivot = new Vector2(.5f, .5f);
                text.sizeDelta = new Vector2(156, 49);
                text.anchoredPosition = Vector2.zero;
                text.localRotation = Quaternion.Euler(0, 0, 90);
                text.GetComponent<TMP_Text>().color = i == 0 ? DossierUi.Pale : _ink;
            }
            var dialog = Rect("UnsavedControls", frame, .31f, .36f, .54f, .30f);
            var shade = dialog.gameObject.AddComponent<Image>();
            shade.color = new Color(.13f, .12f, .095f, .98f);
            Label(
                dialog,
                "Question",
                "변경한 조작 설정을 저장할까요?",
                "Save your control changes?",
                .08f,
                .17f,
                .84f,
                .25f,
                42,
                DossierUi.Pale,
                true
            );
            var save = Click(dialog, "Save", "저장", "SAVE", .08f, .62f, .24f, .20f, 34, true);
            var discard = Click(dialog, "Discard", "버리기", "DISCARD", .38f, .62f, .24f, .20f, 34);
            var cancel = Click(dialog, "Cancel", "취소", "CANCEL", .68f, .62f, .24f, .20f, 34);
            dialog.gameObject.SetActive(false);

            var dossier = frame.gameObject.AddComponent<LobbyDossier>();
            Set(dossier, "_binder", frame);
            Set(dossier, "_canvas", canvas);
            SetArray(dossier, "_pages", pageRoots);
            SetArray(dossier, "_clauses", clauses);
            SetArray(dossier, "_tabs", tabs);
            Set(dossier, "_indexFaces", IndexMaterial());
            Set(dossier, "_previous", previous);
            Set(dossier, "_next", next);
            Set(dossier, "_pageNumber", number);
            Set(dossier, "_start", start);
            Set(dossier, "_controls", controls);
            Set(dossier, "_paper", Texture("paper-warm-beige.png"));
            Set(dossier, "_unsaved", dialog.gameObject);
            Set(dossier, "_save", save);
            Set(dossier, "_discard", discard);
            Set(dossier, "_cancel", cancel);
            Set(view, "_dossier", dossier);
            Set(view, "_joinCode", code);
            Set(view, "_copyButton", copy);
            Set(view, "_playerCount", count);
            Set(view, "_playerList", playerList);
            Set(view, "_playerRowPrefab", row);
            Set(view, "_leaveButton", leave);
            Set(view, "_settingsButton", settings);
            Set(view, "_title", title);
            Set(view, "_body", body);
            Set(view, "_startButton", start);
            SetArray(view, "_stampSlots", slots);
            // Text refreshed by LobbyView must not be overwritten by a second localization component.
            foreach (var button in new[] { copy, start, settings, leave })
            {
                Object.DestroyImmediate(button.GetComponentInChildren<DossierText>());
                StyleSidebarButton(button);
            }
            for (int i = 1; i < pageRoots.Length; i++)
            {
                pageRoots[i].SetActive(false);
            }
            previous.gameObject.SetActive(false);
            LobbyChatBuilder.Configure(view, roster);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log(
                "Approved dossier installed in Lobby; network roster and contract clauses retained."
            );
        }

        private static TMP_Text Label(
            Transform parent,
            string name,
            string ko,
            string en,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color,
            bool center = false
        )
        {
            var label = Text(
                parent,
                name,
                en,
                _font,
                x,
                y,
                w,
                h,
                size,
                color,
                center ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft
            );
            label.gameObject.AddComponent<LocalizedFontBinding>();
            label.gameObject.AddComponent<DossierText>().Set(ko, en);
            return label;
        }

        private static Button Click(
            Transform parent,
            string name,
            string ko,
            string en,
            float x,
            float y,
            float w,
            float h,
            float size,
            bool primary = false,
            bool bare = false
        )
        {
            var rect = Rect(name, parent, x, y, w, h);
            var face = rect.gameObject.AddComponent<Image>();
            face.color = new Color(.06f, .06f, .05f, .8f);
            if (primary)
            {
                face.color = new Color(.25f, .10f, .08f, .85f);
            }
            if (bare)
            {
                face.color = Color.clear;
            }
            if (!bare)
            {
                Frame(
                    rect,
                    "Border",
                    0,
                    0,
                    1,
                    1,
                    primary ? new Color(.54f, .25f, .21f, .9f) : new Color(.46f, .44f, .38f, .85f),
                    1.7f
                );
            }
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            if (primary)
            {
                face.color = Color.clear;
                var surface = DossierUi
                    .Full(rect, "ButtonSurface")
                    .gameObject.AddComponent<DossierButtonSurface>();
                surface.raycastTarget = false;
                surface.transform.SetAsFirstSibling();
                button.targetGraphic = surface;
            }
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.2f, 1.15f);
            colors.pressedColor = new Color(.7f, .5f, .45f);
            colors.disabledColor = new Color(.5f, .5f, .5f, .7f);
            button.colors = colors;
            Label(
                rect,
                "Label",
                ko,
                en,
                .02f,
                0,
                .96f,
                1,
                size,
                bare ? _ink : DossierUi.Pale,
                true
            );
            FrontendButtonStyle.Apply(button, DossierUi.Red);
            return button;
        }

        private static ContractStampSlot Stamp(Transform page, int i)
        {
            float x = .330f + i * .136f;
            var root = Rect("Signature" + (i + 1), page, x, .69f, .112f, .13f);
            var button = root.gameObject.AddComponent<Button>();
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            button.targetGraphic = hit;
            var content = DossierUi.Full(root, "Content");
            var stampRect = Rect("ReadyStamp", content, .098f, .10f, .804f, .562f);
            var stamp = stampRect.gameObject.AddComponent<Image>();
            stamp.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Out + "stamp-ready.png");
            stamp.preserveAspect = true;
            stamp.raycastTarget = false;
            stampRect.localRotation = Quaternion.Euler(0, 0, i == 0 ? 5 : -3);
            var group = stampRect.gameObject.AddComponent<CanvasGroup>();
            stampRect.gameObject.SetActive(false);
            var label = Label(content, "Name", "", "", 0, .76f, 1, .24f, 29, _ink, true);
            Object.DestroyImmediate(label.GetComponent<DossierText>());
            var highlight = Rect("LocalReadyHint", content, .17f, .58f, .66f, .014f)
                .gameObject.AddComponent<Image>();
            highlight.type = Image.Type.Simple;
            highlight.color = _red;
            highlight.raycastTarget = false;
            highlight.gameObject.SetActive(false);
            FrontendButtonStyle.Apply(button, DossierUi.Red);
            button.transform.Find("ButtonSurface/LogoUnderline").gameObject.SetActive(false);
            button.transform.Find("ButtonSurface/LogoUnderlineTrack").gameObject.SetActive(false);
            var slot = root.gameObject.AddComponent<ContractStampSlot>();
            Set(slot, "_content", content.gameObject);
            Set(slot, "_stamp", stamp);
            Set(slot, "_stampGroup", group);
            Set(slot, "_label", label);
            Set(slot, "_highlight", highlight);
            Set(slot, "_button", button);
            var settings = new SerializedObject(slot);
            settings.FindProperty("_dossierMotion").boolValue = true;
            settings.FindProperty("_stampDuration").floatValue = .19f;
            settings.FindProperty("_stampStartScale").floatValue = 1.14f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return slot;
        }

        private static LobbyPlayerRow CreateRow(LobbyPlayerRow original)
        {
            var obj = Object.Instantiate(original.gameObject);
            obj.name = "DossierPlayerRow";
            var row = obj.GetComponent<LobbyPlayerRow>();
            var so = new SerializedObject(row);
            T Get<T>(string key)
                where T : Object => (T)so.FindProperty(key).objectReferenceValue;
            foreach (var layout in obj.GetComponentsInChildren<LayoutGroup>(true))
            {
                Object.DestroyImmediate(layout);
            }
            foreach (var feedback in obj.GetComponentsInChildren<FrontendButtonFeedback>(true))
            {
                Object.DestroyImmediate(feedback);
            }
            foreach (var animator in obj.GetComponentsInChildren<Animator>(true))
            {
                Object.DestroyImmediate(animator);
            }
            var rt = (RectTransform)obj.transform;
            rt.sizeDelta = new Vector2(411, 141);
            var element = obj.GetComponent<LayoutElement>() ?? obj.AddComponent<LayoutElement>();
            element.preferredHeight = 141;
            element.minHeight = 141;
            Place(Get<TMP_Text>("_name").rectTransform, 0, 0, 411, 45);
            Get<TMP_Text>("_name").fontSize = 32;
            Get<TMP_Text>("_name").color = DossierUi.Pale;
            var slider = Get<Slider>("_voiceVolume");
            Place((RectTransform)slider.transform, 0, 72, 411, 34);
            slider.fillRect.GetComponent<Image>().color = _red;
            slider.handleRect.GetComponent<Image>().color = DossierUi.Pale;
            so.FindProperty("_localBackground").colorValue = Color.clear;
            so.FindProperty("_otherBackground").colorValue = Color.clear;
            so.FindProperty("_showMuteButton").boolValue = false;
            Place(Get<GameObject>("_localMark").GetComponent<RectTransform>(), -21, 0, 4, 123);
            Get<GameObject>("_localMark").GetComponent<Image>().color = _red;
            so.ApplyModifiedPropertiesWithoutUndo();
            StyleNicknameRow(row);
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                obj,
                "Assets/_Project/Prefabs/UI/DossierPlayerRow.prefab"
            );
            Object.DestroyImmediate(obj);
            return prefab.GetComponent<LobbyPlayerRow>();
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private static void AddMarks(Transform page)
        {
            var shader = Shader.Find("UI/DossierOldInk");
            var texture = Texture("contract-original-marks.png");
            void Mark(string name, float x, float y, float w, float h, UnityEngine.Rect uv)
            {
                var image = Rect(name, page, x, y, w, h).gameObject.AddComponent<RawImage>();
                image.texture = texture;
                image.uvRect = uv;
                string materialPath = Out + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                bool tally = name == "OldTallyScratches";
                material.SetVector("_UvRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                material.SetVector(
                    "_Filter",
                    tally ? new Vector4(1.5f, 1.15f, .3f, 0) : new Vector4(1.65f, 1.2f, .6f, 0)
                );
                material.SetVector(
                    "_Mask",
                    new Vector4(
                        tally ? .48f : .45f,
                        tally ? .76f : .74f,
                        name == "OldBloodDrops" ? 1 : 0,
                        0
                    )
                );
                EditorUtility.SetDirty(material);
                image.material = material;
                image.raycastTarget = false;
                float opacity = name == "OldDraggedBlood" ? .56f : .65f;
                image.color = new Color(1, 1, 1, tally ? .72f : opacity);
                if (tally)
                {
                    image.rectTransform.localRotation = Quaternion.Euler(0, 0, 3);
                }
            }
            Mark(
                "OldBloodDrops",
                .298f,
                .094f,
                .0855f,
                .138f,
                new UnityEngine.Rect(.014f, .836f, .144f, .152f)
            );
            Mark(
                "OldDraggedBlood",
                .862f,
                .395f,
                .0543f,
                .174f,
                new UnityEngine.Rect(.865f, .392f, .101f, .212f)
            );
            Mark(
                "OldTallyScratches",
                .844f,
                .792f,
                .0577f,
                .0434f,
                new UnityEngine.Rect(.81f, .035f, .14f, .069f)
            );
        }

        private static void ImportTextures()
        {
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(Out, "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.isReadable =
                    file.Contains("sketch-battery") || file.Contains("sketch-cola");
                importer.SaveAndReimport();
            }
            if (AssetDatabase.LoadAssetAtPath<Sprite>(Out + "ReadyOutline.asset") == null)
            {
                var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                for (int y = 0; y < 16; y++)
                {
                    for (int x = 0; x < 16; x++)
                    {
                        texture.SetPixel(
                            x,
                            y,
                            x < 2 || x > 13 || y < 2 || y > 13 ? Color.white : Color.clear
                        );
                    }
                }
                texture.Apply();
                AssetDatabase.CreateAsset(texture, Out + "ReadyOutlineTexture.asset");
                var sprite = Sprite.Create(
                    texture,
                    new UnityEngine.Rect(0, 0, 16, 16),
                    new Vector2(.5f, .5f),
                    100,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(2, 2, 2, 2)
                );
                AssetDatabase.CreateAsset(sprite, Out + "ReadyOutline.asset");
            }
        }

        private static Texture2D Texture(string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Out + file);

        private static Material IndexMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Out + "IndexTabs.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("UI/DossierIndexTabs"));
                AssetDatabase.CreateAsset(material, Out + "IndexTabs.mat");
            }
            material.SetTexture("_IncidentPaper", Texture("paper-incident.png"));
            material.SetColor("_RedColor", DossierUi.Red);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static TMP_FontAsset Font(string locale)
        {
            var table = AssetDatabase.LoadAssetAtPath<AssetTable>(
                "Assets/_Project/Settings/Localization/FrontendFonts_" + locale + ".asset"
            );
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                AssetDatabase.GUIDToAssetPath(table.GetEntry("UI").LocalizedValue)
            );
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var array = so.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
