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
    public static class SynchronizedRestartBuilder
    {
        private const string Folder = "Assets/_Project/Prefabs/Missions/SynchronizedRestart";
        private static Material _steel;
        private static Material _black;
        private static Material _amber;
        private static TMP_FontAsset _font;

        [MenuItem("Factory Escape/Missions/Build Synchronized Restart")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-Korean-Static.asset"
            );
            _steel = Material("Steel", new Color(0.17f, 0.23f, 0.21f));
            _black = Material("Rubber", new Color(0.02f, 0.04f, 0.03f));
            _amber = Material("SafetyOrange", new Color(0.9f, 0.32f, 0.08f));
            AddStrings();
            var device = Device(false);
            var pressureDevice = Device(true);
            Register(pressureDevice, false);
            Register(device, false);
            var root = new GameObject("SynchronizedRestartMission");
            root.AddComponent<NetworkObject>();
            var mission = root.AddComponent<SynchronizedRestartMission>();
            Set(mission, "_devicePrefab", device.GetComponent<RestartDevice>());
            Set(mission, "_pressureDevicePrefab", pressureDevice.GetComponent<RestartDevice>());
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/SynchronizedRestartMission.prefab"
            );
            Object.DestroyImmediate(root);
            Register(prefab, true);
            var focus = Focus();
            const string PhonePath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
            var phone = PrefabUtility.LoadPrefabContents(PhonePath);
            try
            {
                Set(
                    phone.GetComponentInChildren<TelephoneScreen>(true),
                    "_deviceFocusPrefab",
                    focus.GetComponent<TelephoneDeviceFocus>()
                );
                PrefabUtility.SaveAsPrefabAsset(phone, PhonePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(phone);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[RestartBuilder] Registered mission, adjacent devices and telephone camera toggle."
            );
        }

        private static GameObject Device(bool pressure)
        {
            var root = new GameObject(pressure ? "RestartPressureDevice" : "RestartDevice");
            root.AddComponent<NetworkObject>();
            var device = root.AddComponent<RestartDevice>();
            Vector3[] positions;
            Vector3[] sizes;
            if (pressure)
            {
                Pipe(
                    root.transform,
                    "Medium/M_Valve01_Yellow_BoltX8_01.prefab",
                    new Vector3(0.27f, 1.22f, 0.04f),
                    new Vector3(90, 180, 0),
                    0.8f
                );
                var lower = Pipe(
                    root.transform,
                    "Medium/M_Pipe_L100_Yellow_01.prefab",
                    Vector3.zero,
                    new Vector3(90, 0, 0)
                );
                RepairDeviceArt.Fit(
                    lower,
                    new Vector3(0.27f, 0.54f, 0.04f),
                    new Vector3(0.29f, 1.08f, 0.29f)
                );
                var upper = Pipe(
                    root.transform,
                    "Medium/M_Pipe_L100_Yellow_01.prefab",
                    Vector3.zero,
                    new Vector3(90, 0, 0)
                );
                RepairDeviceArt.Fit(
                    upper,
                    new Vector3(0.27f, 1.91f, 0.04f),
                    new Vector3(0.29f, 1.05f, 0.29f)
                );
                var supply = Pipe(
                    root.transform,
                    "Medium/M_Pipe_L100_Yellow_01.prefab",
                    Vector3.zero,
                    new Vector3(90, 0, 0)
                );
                RepairDeviceArt.Fit(
                    supply,
                    new Vector3(0.27f, 4.20f, 0.04f),
                    new Vector3(0.29f, 3.55f, 0.29f)
                );
                Pipe(
                    root.transform,
                    "Manometr.prefab",
                    new Vector3(0.27f, 1.95f, -0.21f),
                    new Vector3(0, 180, 0),
                    2.2f
                );
                Pipe(
                    root.transform,
                    "Medium/M_Valve02_Yellow_BoltX17_02.prefab",
                    new Vector3(0.72f, 0.77f, 0.04f),
                    new Vector3(90, 180, 0),
                    0.55f
                );
                var coolant = Pipe(
                    root.transform,
                    "Medium/M_Pipe_L100_Yellow_01.prefab",
                    Vector3.zero,
                    new Vector3(90, 0, 0)
                );
                RepairDeviceArt.Fit(
                    coolant,
                    new Vector3(0.72f, 0.33f, 0.04f),
                    new Vector3(0.21f, 0.66f, 0.21f)
                );
                var coolantSupply = Pipe(
                    root.transform,
                    "Medium/M_Pipe_L100_Yellow_01.prefab",
                    Vector3.zero,
                    new Vector3(90, 0, 0)
                );
                RepairDeviceArt.Fit(
                    coolantSupply,
                    new Vector3(0.72f, 3.48f, 0.04f),
                    new Vector3(0.20f, 5.02f, 0.20f)
                );
                RepairDeviceArt.Hitbox(
                    root.transform,
                    "Pipe collision",
                    new Vector3(0.27f, 1.23f, 0.04f),
                    new Vector3(0.31f, 2.46f, 0.31f)
                );
                RepairDeviceArt.Hitbox(
                    root.transform,
                    "Coolant collision",
                    new Vector3(0.72f, 0.5f, 0.04f),
                    new Vector3(0.23f, 1, 0.23f)
                );
                positions = new[]
                {
                    new Vector3(0.27f, 1.22f, -0.29f),
                    new Vector3(0.72f, 0.77f, -0.19f),
                    new Vector3(-0.24f, 1.60f, -0.32f),
                };
                sizes = new[]
                {
                    new Vector3(0.28f, 0.28f, 0.12f),
                    new Vector3(0.22f, 0.22f, 0.12f),
                    new Vector3(0.20f, 0.20f, 0.13f),
                };
            }
            else
            {
                var cabinet = RepairDeviceArt.Model(
                    root.transform,
                    RepairDeviceArt.ElectricalPanel,
                    new Vector3(0.30f, 1.58f, 0.12f),
                    new Vector3(0, 180, 0),
                    1.25f
                );
                foreach (var renderer in cabinet.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.name == "Cube.008" || renderer.name == "Cube.009")
                    {
                        renderer.gameObject.SetActive(false);
                    }
                }
                var conduit = RepairDeviceArt.Model(
                    root.transform,
                    RepairDeviceArt.Fusebox,
                    Vector3.zero,
                    new Vector3(0, 90, 0)
                );
                RepairDeviceArt.Fit(
                    conduit,
                    new Vector3(0.73f, 0.84f, 0.09f),
                    new Vector3(0.23f, 1.68f, 0.17f)
                );
                RepairDeviceArt.Hitbox(
                    root.transform,
                    "Enclosure collision",
                    new Vector3(0.30f, 1.58f, -0.05f),
                    new Vector3(0.93f, 1.12f, 0.34f)
                );
                positions = new[]
                {
                    new Vector3(0.30f, 1.87f, -0.31f),
                    new Vector3(0.30f, 1.58f, -0.31f),
                    new Vector3(-0.24f, 1.60f, -0.32f),
                };
                sizes = new[]
                {
                    new Vector3(0.73f, 0.23f, 0.13f),
                    new Vector3(0.73f, 0.23f, 0.13f),
                    new Vector3(0.20f, 0.20f, 0.13f),
                };
            }
            var restartBox = RepairDeviceArt.Model(
                root.transform,
                RepairDeviceArt.Fusebox,
                Vector3.zero,
                new Vector3(0, 90, 0)
            );
            RepairDeviceArt.Fit(
                restartBox,
                new Vector3(-0.24f, 0.93f, -0.13f),
                new Vector3(0.29f, 1.86f, 0.22f)
            );
            RepairDeviceArt.Box(
                root.transform,
                "Restart plate",
                new Vector3(-0.24f, 1.59f, -0.26f),
                new Vector3(0.27f, 0.35f, 0.025f),
                _black
            );
            RepairDeviceArt.Disk(
                root.transform,
                "Restart guard",
                positions[2],
                0.19f,
                0.04f,
                _steel
            );
            RepairDeviceArt.Disk(
                root.transform,
                "Restart button",
                positions[2] + Vector3.back * 0.04f,
                0.135f,
                0.07f,
                _amber
            );
            var lampMaterial = RepairDeviceArt.Material(Folder, "ReadyLamp", Color.red, 1f);
            var lamp = RepairDeviceArt.Disk(
                root.transform,
                "Ready lamp",
                new Vector3(-0.24f, 1.95f, -0.27f),
                0.065f,
                0.04f,
                lampMaterial
            );
            Set(device, "_readyLamp", lamp.GetComponent<Renderer>());
            var display = RestartDisplayBuilder.Build(root.transform);
            var labels = new TMP_Text[3];
            var controls = new RestartControl[3];
            for (int i = 0; i < 3; i++)
            {
                var button = RepairDeviceArt.Hitbox(
                    root.transform,
                    "Control " + i,
                    positions[i],
                    sizes[i]
                );
                var control = button.AddComponent<RestartControl>();
                Set(control, "_device", device);
                var data = new SerializedObject(control);
                data.FindProperty("_step").intValue = i;
                data.ApplyModifiedPropertiesWithoutUndo();
                var hint = button.AddComponent<InteractionHint>();
                var hintData = new SerializedObject(hint);
                hintData.FindProperty("_requiresAim").boolValue = true;
                hintData.ApplyModifiedPropertiesWithoutUndo();
                Vector3 labelPosition = positions[i] + Vector3.down * (pressure ? 0.22f : 0.15f);
                labelPosition.z = -0.43f;
                if (i == 2)
                {
                    labelPosition = new Vector3(-0.24f, 1.36f, -0.43f);
                }
                labels[i] = RepairDeviceArt.Label(
                    root.transform,
                    "",
                    labelPosition,
                    new Vector2(i == 2 ? 0.34f : 0.58f, 0.11f),
                    27,
                    _black
                );
                controls[i] = control;
            }
            Set(device, "_status", display.Status);
            Set(device, "_display", display);
            SetArray(device, "_labels", labels);
            SetArray(device, "_controls", controls);
            WallMount(root.transform, pressure);
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/" + root.name + ".prefab"
            );
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void WallMount(Transform root, bool pressure)
        {
            Box(
                root,
                "Wall mounting plate",
                new Vector3(0.2f, 1.5f, 0.34f),
                new Vector3(1.65f, 2.45f, 0.08f),
                _steel
            );
            foreach (float x in new[] { -0.58f, 0.98f })
            {
                Box(
                    root,
                    "Wall fastening channel",
                    new Vector3(x, 1.55f, 0.37f),
                    new Vector3(0.07f, 2.6f, 0.1f),
                    _black
                );
                foreach (float y in new[] { 0.35f, 1.5f, 2.75f })
                {
                    RepairDeviceArt.Disk(
                        root,
                        "Wall anchor",
                        new Vector3(x, y, 0.28f),
                        0.045f,
                        0.025f,
                        _steel
                    );
                }
            }
            if (!pressure)
            {
                Box(
                    root,
                    "Wall cable riser",
                    new Vector3(0.3f, 4f, 0.18f),
                    new Vector3(0.24f, 4f, 0.2f),
                    _steel
                );
            }
            RepairDeviceArt.Label(
                root,
                pressure ? "P-04 / COOLANT RETURN" : "MCC 04 / DRIVE POWER",
                new Vector3(0.2f, 2.8f, -0.13f),
                new Vector2(1.6f, 0.18f),
                32,
                _black
            );
            Box(
                root,
                "Lamp wall mount",
                new Vector3(-0.35f, 3.15f, 0.36f),
                new Vector3(0.2f, 0.28f, 0.1f),
                _black
            );
            Box(
                root,
                "Task light arm",
                new Vector3(-0.35f, 3.15f, -0.05f),
                new Vector3(0.065f, 0.065f, 0.75f),
                _steel
            );
            var lamp = RepairDeviceArt.Model(
                root,
                "Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/Wall_lamp.prefab",
                Vector3.zero,
                Vector3.zero
            );
            RepairDeviceArt.Fit(
                lamp,
                new Vector3(-0.35f, 3.15f, -0.4f),
                new Vector3(0.23f, 0.4f, 0.25f)
            );
            var lightObject = new GameObject("Service light");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.localPosition = new Vector3(-0.35f, 3f, -0.58f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.83f, 0.6f);
            light.intensity = 2.4f;
            light.range = 7f;
            light.shadows = LightShadows.Soft;
        }

        private static GameObject Pipe(
            Transform parent,
            string file,
            Vector3 position,
            Vector3 rotation,
            float scale = 1f
        )
        {
            var model = RepairDeviceArt.Model(
                parent,
                RepairDeviceArt.PipeFolder + file,
                position,
                rotation,
                scale
            );
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i].name;
                    string converted = name;
                    if (name == "Pipe_0_Yellow")
                    {
                        converted = "Pipe_Yellow";
                    }
                    else if (name == "Cap_0_Yellow")
                    {
                        converted = "Cap_Yellow";
                    }
                    string path = Folder + "/Pipe_" + converted + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null)
                    {
                        var source = AssetDatabase.LoadAssetAtPath<Material>(
                            "Assets/_Project/Art/Materials/ValveRoomMission/VRM_"
                                + converted
                                + ".mat"
                        );
                        if (source == null)
                        {
                            throw new FileNotFoundException(
                                "Missing converted pipe material.",
                                converted
                            );
                        }
                        material = new Material(source);
                        AssetDatabase.CreateAsset(material, path);
                    }
                    material.SetFloat("_Metallic", 0.22f);
                    material.SetFloat("_Smoothness", 0.2f);
                    material.SetColor(
                        "_BaseColor",
                        name == "Manometr"
                            ? new Color(0.7f, 0.7f, 0.64f)
                            : new Color(0.66f, 0.61f, 0.42f)
                    );
                    material.EnableKeyword("_EMISSION");
                    material.SetColor(
                        "_EmissionColor",
                        name == "Manometr"
                            ? new Color(0.14f, 0.14f, 0.12f)
                            : new Color(0.12f, 0.095f, 0.045f)
                    );
                    EditorUtility.SetDirty(material);
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
            return model;
        }

        private static GameObject Focus()
        {
            var root = new GameObject(
                "TelephoneDeviceFocus",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler)
            );
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var focus = root.AddComponent<TelephoneDeviceFocus>();
            var toggle = UiBox(
                root.transform,
                "Look at device",
                Vector2.zero,
                new Vector2(560, 76)
            );
            toggle.anchorMin = toggle.anchorMax = new Vector2(0.5f, 1);
            toggle.anchoredPosition = new Vector2(0, -115);
            var label = Text(toggle, "", Vector2.zero, new Vector2(540, 70), 32);
            Set(focus, "_toggle", toggle);
            Set(focus, "_label", label);
            var prefab = PrefabUtility.SaveAsPrefabAsset(
                root,
                Folder + "/TelephoneDeviceFocus.prefab"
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
                { "restartStep0", "전원 격리", "ISOLATE POWER" },
                { "restartStep1", "퓨즈 체결", "SEAT FUSE" },
                { "restartStep2", "잔압 배출", "RELEASE PRESSURE" },
                { "restartStep3", "냉각수 공급", "PRIME COOLANT" },
                { "interactionRestart", "재가동", "RESTART" },
                { "restartDone", "재가동 완료", "ONLINE" },
                { "restartReady", "양쪽 준비 완료\n함께 재가동", "BOTH READY\nRESTART TOGETHER" },
                { "restartPrepare", "준비 절차를 완료하세요", "COMPLETE PREPARATIONS" },
                { "restartDisplayPrepare", "준비 절차 대기", "PREPARING" },
                { "restartDisplayReady", "준비 완료", "READY TO RESTART" },
                { "restartDisplaySync", "동시 재가동 대기", "AWAITING RESTART" },
                { "restartChannelReady", "준비 완료", "READY" },
                { "restartChannelWait", "대기", "WAIT" },
                {
                    "restartDisplayCountdown",
                    "남은 시간 안에 반대편 재가동",
                    "RESTART THE OTHER SIDE IN TIME",
                },
                { "restartDisplayLink", "SYNC LINK / ONLINE", "SYNC LINK / ONLINE" },
                { "restartLookDevice", "통화 유지하고 이동", "MOVE WHILE HOLDING THE RECEIVER" },
                { "interactionBoothHangUp", "수화기 내려놓기", "HANG UP" },
                { "restartLookPhone", "전화 화면으로 돌아가기", "RETURN TO PHONE SCREEN" },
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
                    table.AddEntry(entries[i, 0], entries[i, locale + 1]);
                }
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
            }
        }
    }
}
