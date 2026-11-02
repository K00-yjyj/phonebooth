using System.Linq;
using FactoryEscape.Missions;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Tables;

namespace FactoryEscape.Telephone.Editor
{
    public static class TelephoneLineBuilder
    {
        private const string Folder = "Assets/_Project/Prefabs/Telephone";
        private const string BoothPath = Folder + "/TelephoneBooth.prefab";
        private static readonly Color _ink = new(0.70f, 0.83f, 0.74f);
        private static readonly Color _panel = new(0.025f, 0.065f, 0.055f);
        private static TMP_FontAsset _font;

        [MenuItem("Factory Escape/Telephone/Build Cooperative Line Repair")]
        public static void Build()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Monoplex/Telephone-MonoplexKR.asset"
            );
            AddStrings();
            var view = BuildView();
            var booth = PrefabUtility.LoadPrefabContents(BoothPath);
            try
            {
                var screen = booth.GetComponentInChildren<TelephoneScreen>(true);
                Set(screen, "_linePrefab", view.GetComponent<TelephoneLineView>());
                var sign = booth
                    .GetComponentsInChildren<Transform>(true)
                    .Single(t => t.name == "SignLightbox");
                var hinges = booth
                    .GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "RepairSignHinge")
                    .ToArray();
                var hinge = hinges.FirstOrDefault(t => t.parent.name == "BoothStatic");
                if (hinge == null)
                {
                    hinge = new GameObject("RepairSignHinge").transform;
                    hinge.SetParent(sign.parent, false);
                    hinge.localPosition = new Vector3(-0.45f, 2.43f, 0.49f);
                }
                sign.SetParent(hinge, true);
                foreach (var duplicate in hinges)
                {
                    if (duplicate != null && duplicate != hinge)
                    {
                        Object.DestroyImmediate(duplicate.gameObject);
                    }
                }
                foreach (var item in hinge.GetComponentsInChildren<Transform>(true))
                {
                    item.gameObject.isStatic = false;
                }
                var visual = booth.GetComponent<TelephoneRepairVisual>();
                if (visual == null)
                {
                    visual = booth.AddComponent<TelephoneRepairVisual>();
                }
                Set(visual, "_booth", booth.GetComponent<TelephoneBooth>());
                Set(visual, "_signPivot", hinge);
                Set(
                    visual,
                    "_screen",
                    booth.GetComponentsInChildren<Renderer>(true).Single(r => r.name == "WP_Screen")
                );
                var data = new SerializedObject(visual);
                var surfaces = sign.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r =>
                        (
                            r.sharedMaterial.HasProperty("_BaseColor")
                            && r.sharedMaterial.HasProperty("_EmissionColor")
                        )
                        || (
                            r.sharedMaterial.HasProperty("baseColorFactor")
                            && r.sharedMaterial.HasProperty("emissiveFactor")
                        )
                    )
                    .ToArray();
                var renderers = data.FindProperty("_signSurfaces");
                renderers.arraySize = surfaces.Length;
                for (int i = 0; i < surfaces.Length; i++)
                {
                    renderers.GetArrayElementAtIndex(i).objectReferenceValue = surfaces[i];
                }
                var lamps = sign.GetComponentsInChildren<Light>(true);
                var lights = data.FindProperty("_signLights");
                lights.arraySize = lamps.Length;
                for (int i = 0; i < lamps.Length; i++)
                {
                    lights.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(booth, BoothPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(booth);
            }
            RegisterMission();
            Debug.Log(
                "[TelephoneLineBuilder] Repair mission, paired phone screen and loose sign installed."
            );
        }

        private static GameObject BuildView()
        {
            var root = new GameObject("TelephoneLineView", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var view = root.AddComponent<TelephoneLineView>();
            var content = Box(
                rect,
                "Line content",
                new Vector2(0, -80),
                new Vector2(1360, 680),
                _panel
            );
            var floors = Label(content, null, new Vector2(0, 250), new Vector2(1280, 75), 35);
            Box(
                content,
                "Header rule",
                new Vector2(0, 195),
                new Vector2(1240, 2),
                new Color(0.25f, 0.40f, 0.31f)
            );
            var status = Label(
                content,
                "lineFault",
                new Vector2(0, 145),
                new Vector2(1200, 65),
                29
            );
            Label(content, "lineOutput", new Vector2(0, 65), new Vector2(1000, 70), 40);
            var minus = Box(
                content,
                "Decrease",
                new Vector2(-545, -60),
                new Vector2(120, 130),
                _panel
            );
            Label(minus, null, Vector2.zero, new Vector2(110, 120), 70).text = "−";
            var plus = Box(
                content,
                "Increase",
                new Vector2(545, -60),
                new Vector2(120, 130),
                _panel
            );
            Label(plus, null, Vector2.zero, new Vector2(110, 120), 70).text = "+";
            var data = new SerializedObject(view);
            var segments = data.FindProperty("_segments");
            segments.arraySize = TelephoneLineMission.MaxOutput;
            for (int i = 0; i < TelephoneLineMission.MaxOutput; i++)
            {
                var segment = Box(
                    content,
                    "Output " + (i + 1),
                    new Vector2(-412.5f + i * 75, -60),
                    new Vector2(58, 115),
                    _ink
                );
                segments.GetArrayElementAtIndex(i).objectReferenceValue =
                    segment.GetComponent<UnityEngine.UI.Image>();
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var call = Box(
                content,
                "Partner call",
                new Vector2(0, -245),
                new Vector2(850, 105),
                new Color(0.08f, 0.18f, 0.13f)
            );
            var callLabel = Label(call, null, Vector2.zero, new Vector2(830, 95), 34);
            var noise = new GameObject(
                "Screen interference",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TelephoneInterferenceGraphic)
            );
            var noiseRect = (RectTransform)noise.transform;
            noiseRect.SetParent(rect, false);
            noiseRect.anchorMin = Vector2.zero;
            noiseRect.anchorMax = Vector2.one;
            noiseRect.offsetMin = noiseRect.offsetMax = Vector2.zero;
            noise.GetComponent<TelephoneInterferenceGraphic>().raycastTarget = false;
            Set(view, "_minus", minus);
            Set(view, "_plus", plus);
            Set(view, "_call", call);
            Set(view, "_content", content.gameObject);
            Set(view, "_floors", floors);
            Set(view, "_status", status);
            Set(view, "_callLabel", callLabel);
            Set(view, "_interference", noise.GetComponent<TelephoneInterferenceGraphic>());
            content.gameObject.SetActive(false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/TelephoneLineView.prefab"
            );
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void RegisterMission()
        {
            const string Path = "Assets/_Project/Prefabs/Missions/TelephoneLineMission.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            if (prefab == null)
            {
                var root = new GameObject(
                    "TelephoneLineMission",
                    typeof(NetworkObject),
                    typeof(TelephoneLineMission)
                );
                prefab = PrefabUtility.SaveAsPrefabAsset(root, Path);
                Object.DestroyImmediate(root);
            }
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(
                "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset"
            );
            if (!list.PrefabList.Any(entry => entry.Prefab == prefab))
            {
                list.Add(new NetworkPrefab { Prefab = prefab });
                EditorUtility.SetDirty(list);
            }
            var settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                "Assets/_Project/Data/Missions/MissionSettings.asset"
            );
            var data = new SerializedObject(settings);
            var entries = data.FindProperty("_missions");
            int index = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (
                    entries
                        .GetArrayElementAtIndex(i)
                        .FindPropertyRelative("Prefab")
                        .objectReferenceValue == prefab.GetComponent<NetworkObject>()
                )
                {
                    index = i;
                }
            }
            if (index < 0)
            {
                index = entries.arraySize++;
            }
            var item = entries.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("Prefab").objectReferenceValue =
                prefab.GetComponent<NetworkObject>();
            item.FindPropertyRelative("Weight").floatValue = 1f;
            item.FindPropertyRelative("MaxPerGame").intValue = 1;
            item.FindPropertyRelative("MinPlayers").intValue = 2;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(list);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        private static RectTransform Box(
            Transform parent,
            string name,
            Vector2 position,
            Vector2 size,
            Color color
        )
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image)
            );
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text Label(
            Transform parent,
            string key,
            Vector2 position,
            Vector2 size,
            float fontSize
        )
        {
            var go = new GameObject(
                key ?? "Value",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)
            );
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = fontSize;
            text.color = _ink;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            go.AddComponent<LocalizedFontBinding>().SetFontEntry("Telephone");
            if (key != null)
            {
                var localize = go.AddComponent<LocalizeStringEvent>();
                localize.StringReference.SetReference("Frontend", key);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(
                    localize.OnUpdateString,
                    text.SetText
                );
            }
            return text;
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddStrings()
        {
            string[,] entries =
            {
                { "lineTab", "회선 점검", "LINE CHECK" },
                {
                    "lineFloors",
                    "내 부스 · {0}층     /     상대 부스 · {1}층",
                    "THIS BOOTH · FLOOR {0}     /     PARTNER · FLOOR {1}",
                },
                { "linePreparing", "회선 확인 중", "CHECKING LINE" },
                { "lineFault", "회선 불안정", "LINE UNSTABLE" },
                { "lineRestored", "회선 복구 완료", "LINE RESTORED" },
                { "lineOutput", "내 송신 출력", "MY TRANSMIT LEVEL" },
                { "lineConnected", "통화 연결됨", "CALL CONNECTED" },
                { "lineCalling", "상대 부스 호출 중", "CALLING PARTNER" },
                { "lineBusy", "상대 부스 사용 중", "PARTNER BUSY" },
                { "lineCallPartner", "상대 부스 호출", "CALL PARTNER" },
                { "pdaMissionTelephoneLine", "공중전화 회선 수리", "PHONE LINE REPAIR" },
            };
            for (int locale = 0; locale < 2; locale++)
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                    "Assets/_Project/Settings/Localization/Frontend_"
                        + (locale == 0 ? "ko" : "en")
                        + ".asset"
                );
                for (int i = 0; i < entries.GetLength(0); i++)
                {
                    table.AddEntry(entries[i, 0], entries[i, locale + 1]).IsSmart = false;
                }
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table);
            }
        }
    }
}
