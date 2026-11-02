using System.IO;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace FactoryEscape.Missions.Editor
{
    public static class SwitchboardMissionBuilder
    {
        private const string Folder = "Assets/_Project/Prefabs/Missions/Switchboard";
        private static Material _steel;
        private static Material _black;
        private static Material _amber;
        private static TMP_FontAsset _font;

        [MenuItem("Factory Escape/Missions/Build Switchboard Repair")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-Korean-Static.asset"
            );
            _steel = Material("Steel", new Color(0.18f, 0.24f, 0.23f));
            _black = Material("Rubber", new Color(0.025f, 0.035f, 0.035f));
            _amber = Material("Amber", new Color(0.9f, 0.55f, 0.12f));
            AddStrings();
            var note = Note();
            var main = Panel(true);
            var mission = main.GetComponent<SwitchboardMission>();
            Set(mission, "_notePrefab", note.GetComponent<SwitchboardNote>());
            EditorUtility.SetDirty(main);
            PrefabUtility.SavePrefabAsset(main);
            Register(main, true);
            Register(note, false);
            var memo = Memo();
            const string PhonePath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
            var phone = PrefabUtility.LoadPrefabContents(PhonePath);
            try
            {
                Set(
                    phone.GetComponentInChildren<TelephoneScreen>(true),
                    "_memoPrefab",
                    memo.GetComponent<TelephoneMemoView>()
                );
                PrefabUtility.SaveAsPrefabAsset(phone, PhonePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(phone);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SwitchboardBuilder] Registered mission, note and phone memo view.");
        }

        private static GameObject Panel(bool main)
        {
            var root = new GameObject(main ? "SwitchboardMission" : "SwitchboardRemote");
            root.AddComponent<NetworkObject>();
            if (main)
            {
                root.AddComponent<SwitchboardMission>();
            }
            var panel = root.AddComponent<SwitchboardPanel>();
            var cabinet = RepairDeviceArt.Model(
                root.transform,
                RepairDeviceArt.ElectricalPanel,
                new Vector3(0, 1.55f, 0.25f),
                new Vector3(0, 180, 0),
                1.85f
            );
            foreach (var renderer in cabinet.GetComponentsInChildren<Renderer>())
            {
                if (renderer.name != "Cube")
                {
                    renderer.gameObject.SetActive(false);
                }
            }
            var conduits = RepairDeviceArt.Model(
                root.transform,
                RepairDeviceArt.Fusebox,
                Vector3.zero,
                new Vector3(0, 90, 0)
            );
            RepairDeviceArt.Fit(
                conduits,
                new Vector3(-0.91f, 1.25f, 0.05f),
                new Vector3(0.36f, 2.5f, 0.2f)
            );
            RepairDeviceArt.Hitbox(
                root.transform,
                "Enclosure collision",
                new Vector3(0, 1.55f, 0),
                new Vector3(1.38f, 1.63f, 0.54f)
            );
            RepairDeviceArt.Box(
                root.transform,
                "Recessed patch panel",
                new Vector3(0, 1.59f, -0.29f),
                new Vector3(1.10f, 1.00f, 0.028f),
                _black
            );
            RepairDeviceArt.Label(
                root.transform,
                "SWITCHBOARD / 04",
                new Vector3(0, 2.19f, -0.32f),
                new Vector2(1.14f, 0.16f),
                42,
                _black
            );
            var status = RepairDeviceArt.Label(
                root.transform,
                "",
                new Vector3(0, 0.98f, -0.32f),
                new Vector2(1.12f, 0.18f),
                32,
                _black
            );
            var labels = new TMP_Text[4];
            var controls = new SwitchboardControl[10];
            var wires = new LineRenderer[4];
            var plugs = new Transform[4];
            Color[] colors =
            {
                new Color(0.48f, 0.27f, 0.05f),
                new Color(0.08f, 0.29f, 0.16f),
                new Color(0.62f, 0.58f, 0.43f),
                new Color(0.06f, 0.18f, 0.30f),
            };
            for (int index = 0; index < 10; index++)
            {
                bool wire = index < 4;
                int number = wire ? index : index - 4;
                float y = wire ? 1.96f - number * 0.22f : 1.99f - number * 0.161f;
                float x = wire ? -0.28f : 0.29f;
                var button = RepairDeviceArt.Hitbox(
                    root.transform,
                    wire ? "Wire " + number : "Socket " + (number + 1),
                    new Vector3(x, y, -0.38f),
                    new Vector3(0.15f, 0.14f, 0.10f)
                );
                RepairDeviceArt.Disk(
                    root.transform,
                    "Terminal collar",
                    new Vector3(x, y, -0.34f),
                    0.105f,
                    0.05f,
                    _steel
                );
                RepairDeviceArt.Disk(
                    root.transform,
                    "Terminal recess",
                    new Vector3(x, y, -0.369f),
                    0.062f,
                    0.01f,
                    _black
                );
                var control = button.AddComponent<SwitchboardControl>();
                Set(control, "_panel", panel);
                var data = new SerializedObject(control);
                data.FindProperty("_wire").boolValue = wire;
                data.FindProperty("_index").intValue = number;
                data.ApplyModifiedPropertiesWithoutUndo();
                var hint = button.AddComponent<InteractionHint>();
                var hintData = new SerializedObject(hint);
                hintData.FindProperty("_requiresAim").boolValue = true;
                hintData.ApplyModifiedPropertiesWithoutUndo();
                controls[index] = control;
                if (wire)
                {
                    labels[number] = RepairDeviceArt.Label(
                        root.transform,
                        "",
                        new Vector3(-0.42f, y - 0.073f, -0.40f),
                        new Vector2(0.17f, 0.10f),
                        21,
                        null
                    );
                    Symbol(root.transform, number, new Vector3(-0.42f, y + 0.018f, -0.40f));
                    var material = RepairDeviceArt.Material(
                        Folder,
                        "Cable" + number,
                        colors[number],
                        0.15f
                    );
                    var cable = new GameObject("Cable " + number);
                    cable.transform.SetParent(root.transform, false);
                    var line = cable.AddComponent<LineRenderer>();
                    line.useWorldSpace = false;
                    line.positionCount = 24;
                    line.widthMultiplier = 0.024f;
                    line.numCornerVertices = 5;
                    line.numCapVertices = 5;
                    line.sharedMaterial = material;
                    wires[number] = line;
                    RepairDeviceArt.Disk(
                        root.transform,
                        "Cable gland " + number,
                        new Vector3(-0.18f + number * 0.12f, 1.10f, -0.36f),
                        0.045f,
                        0.04f,
                        _steel
                    );
                    var plug = new GameObject("Plug " + number).transform;
                    plug.SetParent(root.transform, false);
                    plug.localPosition = button.transform.localPosition + Vector3.back * 0.06f;
                    RepairDeviceArt.Disk(plug, "Jack tip", Vector3.zero, 0.04f, 0.09f, _steel);
                    RepairDeviceArt.Disk(
                        plug,
                        "Insulated grip",
                        Vector3.back * 0.045f,
                        0.061f,
                        0.08f,
                        material
                    );
                    plugs[number] = plug;
                }
                else
                {
                    RepairDeviceArt.Label(
                        root.transform,
                        (number + 1).ToString(),
                        new Vector3(0.46f, y, -0.44f),
                        new Vector2(0.12f, 0.12f),
                        36,
                        null
                    );
                }
            }
            Set(panel, "_status", status);
            SetArray(panel, "_wireLabels", labels);
            SetArray(panel, "_controls", controls);
            SetArray(panel, "_wires", wires);
            SetArray(panel, "_plugs", plugs);
            var lampMaterial = RepairDeviceArt.Material(
                Folder,
                "StatusLamp",
                new Color(0.9f, 0.45f, 0.04f),
                1f
            );
            RepairDeviceArt.Disk(
                root.transform,
                "Alarm bezel",
                new Vector3(0.49f, 2.37f, -0.18f),
                0.10f,
                0.045f,
                _steel
            );
            var lamp = RepairDeviceArt.Disk(
                root.transform,
                "Alarm lens",
                new Vector3(0.49f, 2.37f, -0.215f),
                0.07f,
                0.04f,
                lampMaterial
            );
            Set(panel, "_lamp", lamp.GetComponent<Renderer>());
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.maxDistance = 22f;
            Set(panel, "_speaker", audio);
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/" + root.name + ".prefab"
            );
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Symbol(Transform parent, int index, Vector3 position)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            const float Size = 0.03f;
            if (index == 0)
            {
                points.AddRange(
                    new[]
                    {
                        new Vector3(0, Size, 0),
                        new Vector3(-Size, -Size, 0),
                        new Vector3(Size, -Size, 0),
                        new Vector3(0, Size, 0),
                    }
                );
            }
            else if (index == 1)
            {
                for (int i = 0; i <= 20; i++)
                {
                    points.Add(
                        new Vector3(
                            Mathf.Cos(i * Mathf.PI / 10) * Size,
                            Mathf.Sin(i * Mathf.PI / 10) * Size,
                            0
                        )
                    );
                }
            }
            else if (index == 2)
            {
                points.AddRange(
                    new[]
                    {
                        new Vector3(-Size, Size, 0),
                        new Vector3(-Size, -Size, 0),
                        new Vector3(Size, -Size, 0),
                        new Vector3(Size, Size, 0),
                        new Vector3(-Size, Size, 0),
                    }
                );
            }
            else
            {
                points.AddRange(
                    new[]
                    {
                        new Vector3(-Size, Size, 0),
                        new Vector3(Size, -Size, 0),
                        Vector3.zero,
                        new Vector3(-Size, -Size, 0),
                        new Vector3(Size, Size, 0),
                    }
                );
            }
            var go = new GameObject("Wire symbol " + index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = _amber;
            line.widthMultiplier = 0.007f;
            line.positionCount = points.Count;
            line.SetPositions(points.ToArray());
        }

        private static GameObject Note()
        {
            var root = new GameObject("SwitchboardNote");
            root.AddComponent<NetworkObject>();
            var note = root.AddComponent<SwitchboardNote>();
            root.AddComponent<BoxCollider>().size = new Vector3(0.45f, 0.5f, 0.15f);
            var paper = Box(
                root.transform,
                "Paper",
                Vector3.zero,
                new Vector3(0.36f, 0.45f, 0.035f),
                _amber
            );
            Object.DestroyImmediate(paper.GetComponent<Collider>());
            var canvas = WorldCanvas(
                paper.transform,
                new Vector3(0, 0, -0.7f),
                new Vector2(300, 350),
                0.0026f
            );
            Text(canvas, "SERVICE\nNOTE\n↗ PHONE", Vector2.zero, new Vector2(300, 340), 36);
            Set(note, "_paper", paper);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/SwitchboardNote.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject Memo()
        {
            var root = new GameObject("TelephoneMemoView", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var view = root.AddComponent<TelephoneMemoView>();
            float tabHeight = TelephoneMemoView.TabHeight;
            var background = UiBox(rect, "Mission background", Vector2.zero, Vector2.zero);
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.offsetMin = background.offsetMax = Vector2.zero;
            background.GetComponent<Image>().color = new Color(0.018f, 0.034f, 0.027f, 1f);
            background.GetComponent<Image>().raycastTarget = false;
            background.gameObject.SetActive(false);
            Set(view, "_missionBackground", background.gameObject);
            var header = UiBox(
                rect,
                "Tab header",
                new Vector2(0, -TelephoneMemoView.TabTopInset),
                new Vector2(-40, tabHeight)
            );
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -TelephoneMemoView.TabTopInset);
            var map = UiBox(header, "Map tab", Vector2.zero, Vector2.zero);
            map.anchorMin = Vector2.zero;
            map.anchorMax = new Vector2(0.5f, 1f);
            map.offsetMin = map.offsetMax = Vector2.zero;
            var memo = UiBox(header, "Memo tab", Vector2.zero, Vector2.zero);
            memo.anchorMin = new Vector2(0.5f, 0f);
            memo.anchorMax = Vector2.one;
            memo.offsetMin = memo.offsetMax = Vector2.zero;
            Localize(Text(map, "", Vector2.zero, new Vector2(680, 60), 34), "serviceMapTab");
            Localize(Text(memo, "", Vector2.zero, new Vector2(680, 60), 34), "serviceMemoTab");
            var content = UiBox(rect, "Memo content", Vector2.zero, Vector2.zero);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(20, 16);
            content.offsetMax = new Vector2(-20, -tabHeight - 16);
            var text = Text(content, "", Vector2.zero, new Vector2(1240, 620), 40);
            text.alignment = TextAlignmentOptions.TopLeft;
            Set(view, "_mapTab", map);
            Set(view, "_memoTab", memo);
            Set(view, "_content", content.gameObject);
            Set(view, "_text", text);
            content.gameObject.SetActive(false);
            var phoneFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Monoplex/Telephone-MonoplexKR.asset"
            );
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                label.font = phoneFont;
                label.GetComponent<LocalizedFontBinding>().SetFontEntry("Telephone");
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/TelephoneMemoView.prefab"
            );
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static RectTransform UiBox(
            Transform parent,
            string name,
            Vector2 position,
            Vector2 size
        )
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            go.GetComponent<Image>().color = new Color(0.025f, 0.065f, 0.055f, 1f);
            return rect;
        }

        private static Transform WorldCanvas(
            Transform parent,
            Vector3 position,
            Vector2 size,
            float scale
        )
        {
            var go = new GameObject("Labels", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = Vector3.one * scale;
            ((RectTransform)go.transform).sizeDelta = size;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            return go.transform;
        }

        private static TMP_Text Text(
            Transform parent,
            string value,
            Vector2 position,
            Vector2 size,
            float fontSize
        )
        {
            var go = new GameObject(
                "Label",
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
            text.alignment = TextAlignmentOptions.Center;
            text.text = value;
            text.color = new Color(0.85f, 0.95f, 0.81f);
            text.raycastTarget = false;
            go.AddComponent<LocalizedFontBinding>();
            return text;
        }

        private static void Localize(TMP_Text text, string key)
        {
            var binding = text.gameObject.AddComponent<LocalizeStringEvent>();
            binding.StringReference.SetReference("Frontend", key);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(
                binding.OnUpdateString,
                text.SetText
            );
        }

        private static GameObject Box(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 size,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static Material Material(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            return material;
        }

        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string name, Object[] values)
        {
            var data = new SerializedObject(target);
            var array = data.FindProperty(name);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Register(GameObject prefab, bool mission)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(
                "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset"
            );
            bool found = false;
            foreach (var entry in list.PrefabList)
            {
                if (entry.Prefab == prefab)
                {
                    found = true;
                }
            }
            if (!found)
            {
                list.Add(new NetworkPrefab { Prefab = prefab });
                EditorUtility.SetDirty(list);
            }
            if (!mission)
            {
                return;
            }
            var settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                "Assets/_Project/Data/Missions/MissionSettings.asset"
            );
            var data = new SerializedObject(settings);
            var entries = data.FindProperty("_missions");
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (
                    entries
                        .GetArrayElementAtIndex(i)
                        .FindPropertyRelative("Prefab")
                        .objectReferenceValue == prefab.GetComponent<NetworkObject>()
                )
                {
                    return;
                }
            }
            int index = entries.arraySize++;
            var item = entries.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("Prefab").objectReferenceValue =
                prefab.GetComponent<NetworkObject>();
            item.FindPropertyRelative("Weight").floatValue = 1f;
            item.FindPropertyRelative("MaxPerGame").intValue = 1;
            item.FindPropertyRelative("MinPlayers").intValue = 2;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddStrings()
        {
            string[,] entries =
            {
                { "interactionWire0", "삼각형 플러그 뽑기", "PULL TRIANGLE PLUG" },
                { "interactionWire1", "원 플러그 뽑기", "PULL CIRCLE PLUG" },
                { "interactionWire2", "사각형 플러그 뽑기", "PULL SQUARE PLUG" },
                { "interactionWire3", "십자 플러그 뽑기", "PULL CROSS PLUG" },
                { "interactionWireReturn", "플러그 돌려놓기", "RETURN PLUG" },
                { "interactionWireSocket", "{floor}번 단자에 연결", "CONNECT TO PORT {floor}" },
                {
                    "interactionServiceNote",
                    "수리 메모 등록 (이 전화기에서 확인)",
                    "REGISTER NOTE AT THIS PHONE",
                },
                { "wireShape0", "삼각형", "TRIANGLE" },
                { "wireShape1", "원", "CIRCLE" },
                { "wireShape2", "사각형", "SQUARE" },
                { "wireShape3", "십자", "CROSS" },
                { "switchboardDone", "복구 완료", "RESTORED" },
                { "switchboardLocked", "오접속 경보 · 잠시 대기", "FAULT / WAIT" },
                {
                    "switchboardSelect",
                    "플러그를 뽑아 단자에 연결",
                    "PULL A PLUG, THEN CONNECT TO A PORT",
                },
                {
                    "switchboardHolding",
                    "플러그 이동 중 · 연결할 단자 선택",
                    "HOLDING PLUG / CHOOSE A PORT",
                },
                { "serviceMapTab", "지도 / 전화", "MAP / CALL" },
                { "serviceMemoTab", "수리 메모", "SERVICE NOTE" },
                {
                    "serviceNoteMissing",
                    "이 전화기에 등록된 메모가 없습니다.\n전화부스 앞에서 메모를 주워 주세요.",
                    "NO NOTE REGISTERED HERE.\nCOLLECT THE NOTE IN FRONT OF THIS BOOTH.",
                },
                { "serviceNoteTitle", "배전반", "SWITCHBOARD" },
                {
                    "serviceNoteOnlyHere",
                    "이 전화기에서만 확인 가능 · 통화로 전달하세요",
                    "THIS PHONE ONLY / READ IT TO YOUR PARTNER",
                },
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
                    var entry = table.AddEntry(entries[i, 0], entries[i, locale + 1]);
                    entry.IsSmart = entries[i, 0] == "interactionWireSocket";
                }
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
            }
        }
    }
}
