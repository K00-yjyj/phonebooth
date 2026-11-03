using System;
using System.IO;
using FactoryEscape.Audio;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        private const string FeedbackAudio = "Assets/_Project/Audio/Missions/DeviceFeedback";
        private static Material _copper;
        private static Material _workLamp;
        private static Material _junction;
        private static Material _pedestal;

        [MenuItem("Factory Escape/Missions/Apply Device Feedback Designs")]
        public static void BuildApprovedFeedback()
        {
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-Korean-Static.asset"
            );
            _dark = Mat("Feedback dark enamel", new Color(.07f, .08f, .073f));
            _amber = Mat("Feedback amber", new Color(.8f, .36f, .035f), .6f);
            _green = Mat("Feedback ready green", new Color(.015f, .28f, .035f), .35f);
            _green.SetFloat("_Metallic", 0f);
            _green.SetFloat("_Smoothness", .12f);
            _beveledBox = SaveMesh("Device beveled unit box", BeveledBox(.475f));
            _ring = AssetDatabase.LoadAssetAtPath<Mesh>(Models + "/Unit torus.asset");
            _workLamp = Mat("Feedback work lamp", new Color(1f, .45f, .035f), 1.1f);
            PrepareReferenceSurfaces();
            FeedbackStrings();
            Apply("RepairStation", ReferenceRepairArt, ConnectRepairFeedback);
            Apply("SecurityKeypad", ReferenceKeypadArt, ConnectKeypadFeedback);
            const string Switchboards = "Assets/_Project/Prefabs/Missions/Switchboard/";
            ApplyFeedbackPrefab(
                Switchboards + "SwitchboardMission.prefab",
                SwitchboardFeedbackArt,
                ConnectSwitchboardFeedback
            );
            ApplyFeedbackPrefab(
                Switchboards + "SwitchboardRemote.prefab",
                SwitchboardFeedbackArt,
                ConnectSwitchboardFeedback
            );
            foreach (string folder in new[] { Materials, Models })
            {
                foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(
                        AssetDatabase.GUIDToAssetPath(guid)
                    );
                    if (asset != null)
                    {
                        AssetDatabase.SaveAssetIfDirty(asset);
                    }
                }
            }
            Debug.Log(
                "[DeviceFeedback] Updated repair, keypad and switchboard devices; existing prefab GUIDs and mission references retained."
            );
        }

        private static void Cabinet(string title, float centerY = 1.45f, float height = 1.74f)
        {
            ReferenceServices("switchboard");
            HousingBox("Steel cabinet rim", V(0, centerY, .19f), V(1.42f, height, .24f), _rust);
            HousingBox(
                "Olive cabinet front",
                V(0, centerY, .32f),
                V(1.35f, height - .07f, .04f),
                _olive
            );
            Corners(V(0, centerY, .35f), 1.27f, height - .15f);
            Plate(title, V(0, centerY + height * .5f + .03f, .34f), 1.15f, .12f);
        }

        private static void HousingBox(
            string name,
            Vector3 position,
            Vector3 size,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.GetComponent<MeshFilter>().sharedMesh = _beveledBox;
            go.name = "Feedback housing " + name;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static TMP_Text Plate(
            string text,
            Vector3 position,
            float width,
            float height,
            string key = null
        )
        {
            Box("Engraved brass plate", position, V(width, height, .018f), _steel);
            var label = FeedbackText(
                text,
                position + V(0, 0, .016f),
                width - .03f,
                height - .01f,
                new Color(.08f, .065f, .04f)
            );
            label.fontSizeMax = (height - .01f) * 12f;
            if (height > width * .5f)
            {
                label.textWrappingMode = TextWrappingModes.Normal;
            }
            if (key == null)
            {
                Object.DestroyImmediate(label.GetComponent<LocalizedFontBinding>());
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/_Project/UI/Fonts/Frontend-SpecialElite.asset"
                );
            }
            if (key != null)
            {
                var binding = label.gameObject.AddComponent<LocalizeStringEvent>();
                binding.StringReference.SetReference("Frontend", key);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(
                    binding.OnUpdateString,
                    label.SetText
                );
                binding.OnUpdateString.SetPersistentListenerState(
                    0,
                    UnityEngine.Events.UnityEventCallState.EditorAndRuntime
                );
            }
            Screw(position + V(width * .5f - .025f, 0, .016f));
            Screw(position + V(-width * .5f + .025f, 0, .016f));
            return label;
        }

        private static TMP_Text FeedbackText(
            string text,
            Vector3 position,
            float width,
            float height,
            Color color
        )
        {
            Label(text, position, height * 16f, color, width);
            var label = Find("Plate " + text).GetComponent<TMP_Text>();
            label.gameObject.name = "Feedback " + text;
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.enableAutoSizing = true;
            label.fontSizeMin = height * .9f;
            label.fontSizeMax = height * 16f;
            label.gameObject.AddComponent<LocalizedFontBinding>().SetFontEntry("PDA");
            return label;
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

        private static AudioSource DeviceSpeaker(GameObject prefab)
        {
            var speaker = prefab.GetComponent<AudioSource>();
            if (speaker == null)
            {
                speaker = prefab.AddComponent<AudioSource>();
            }
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.minDistance = 2f;
            speaker.maxDistance = 30f;
            speaker.dopplerLevel = 0;
            if (prefab.GetComponent<AudioVolumeBinding>() == null)
            {
                prefab.AddComponent<AudioVolumeBinding>();
            }
            return speaker;
        }

        private static void ConnectRepairFeedback(GameObject prefab)
        {
            var mission = prefab.GetComponent<RepairMission>();
            var progress = Progress("Repair progress", V(-.52f, 1.565f, .415f), .24f);
            progress.GetComponentInChildren<Renderer>().sharedMaterial = Mat(
                "Feedback red progress",
                new Color(.8f, .015f, .002f),
                .65f
            );
            Set(mission, "_progressBar", progress);
            Set(mission, "_lamp", Find("Status lamp").GetComponent<Renderer>());
            for (int i = 1; i < 10; i++)
            {
                Box(
                    "Progress segment gap",
                    V(-.52f - i * .024f, 1.565f, .426f),
                    V(.005f, .032f, .004f),
                    _rubber
                );
            }
            var view =
                prefab.GetComponent<RepairProgressDisplay>()
                ?? prefab.AddComponent<RepairProgressDisplay>();
            Set(view, "_mission", prefab.GetComponent<RepairMission>());
            Set(view, "_percent", Find("Feedback 0%").GetComponent<TMP_Text>());
            var cores = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                cores[i] = Find("Feedback moving repair core " + i);
                cores[i].localScale = V(1, .001f, 1);
            }
            SetArray(view, "_cores", cores);
            BodyCollider(prefab, V(0, 1.34f, -.25f), V(1.57f, 1.28f, .34f));
        }

        private static Vector3 KeyPosition(int index) =>
            V((1 - index % 3) * .218f, 1.60f - index / 3 * .213f, .37f);

        private static void ConnectKeypadFeedback(GameObject prefab)
        {
            var mission = prefab.GetComponent<SecurityCodeMission>();
            Set(mission, "_display", Find("Feedback ____").GetComponent<TMP_Text>());
            Set(mission, "_lamp", Find("Access lamp lens").GetComponent<Renderer>());
            for (int i = 0; i < 12; i++)
            {
                var go = Control(
                    "Key control " + i,
                    KeyPosition(i) + V(0, 0, .05f),
                    V(.19f, .16f, .08f)
                );
                var key = go.AddComponent<KeypadButton>();
                Set(key, "_mission", mission);
                var data = new SerializedObject(key);
                data.FindProperty("_key").enumValueIndex = (int)(
                    i switch
                    {
                        9 => KeypadButton.Key.Clear,
                        11 => KeypadButton.Key.Enter,
                        _ => KeypadButton.Key.Digit,
                    }
                );
                data.FindProperty("_digit").intValue = i < 9 ? i + 1 : 0;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            BodyCollider(prefab, V(0, 1.43f, -.22f), V(.72f, 1.48f, .23f));
        }

        private static void SwitchboardFeedbackArt()
        {
            Cabinet("SWITCHBOARD", 1.39f, 1.95f);
            Box("Status bezel", V(0, 2.20f, .37f), V(.74f, .13f, .045f), _steel);
            Box("Status glass", V(0, 2.20f, .40f), V(.69f, .09f, .02f), _rubber);
            FeedbackText("CONNECTING", V(0, 2.20f, .418f), .67f, .085f, new Color(1f, .62f, .14f));
            Box("Patch panel", V(0, 1.355f, .37f), V(1.20f, 1.38f, .035f), _rubber);
            ReferenceFrame(
                "Patch panel brass bezel",
                V(0, 1.355f, .398f),
                new Vector2(1.22f, 1.41f),
                .016f,
                _steel
            );
            Corners(V(0, 1.355f, .416f), 1.15f, 1.33f);
            Disk("Feedback moving switchboard lamp", V(-.58f, 2.27f, .37f), .065f, .035f, _amber);
            for (int wire = 0; wire < 4; wire++)
            {
                var anchor = V(.34f, 1.82f - wire * .30f, .42f);
                Disk("Fixed cable collar " + wire, anchor, .12f, .04f, _rust);
                Disk(
                    "Fixed coloured cable boot " + wire,
                    anchor + V(0, 0, .034f),
                    .071f,
                    .06f,
                    Mat("Cable insulation " + wire, CableColor(wire))
                );
                ShapeMark(wire, V(.49f, anchor.y, .416f));
                FeedbackText(
                    "Wire " + wire,
                    V(.34f, anchor.y - .083f, .425f),
                    .28f,
                    .065f,
                    new Color(.76f, .70f, .54f)
                );
                var anchorObject = new GameObject("Wire anchor " + wire).transform;
                anchorObject.SetParent(_root, false);
                anchorObject.localPosition = anchor + V(0, 0, .03f);
                var plug = Assembly(
                    "Feedback moving loose end " + wire,
                    V(.12f, anchor.y - .17f, .54f),
                    () =>
                    {
                        var insulation = Mat("Cable insulation " + wire, CableColor(wire));
                        Disk("Torn cable sheath", V(0, 0, .025f), .032f, .07f, insulation);
                        Disk("Loose end metal collar", V(0, 0, .005f), .049f, .036f, _socketSteel);
                        Assembly(
                            "Exposed strands " + wire,
                            Vector3.zero,
                            () =>
                            {
                                Disk("Cut copper core", V(0, 0, -.012f), .023f, .004f, _copper);
                                for (int strand = 0; strand < 3; strand++)
                                {
                                    float a = strand * 120f * Mathf.Deg2Rad;
                                    var p = V(Mathf.Cos(a) * .003f, Mathf.Sin(a) * .003f, -.009f);
                                    var q =
                                        p
                                        + V(
                                            Mathf.Cos(a) * .003f,
                                            Mathf.Sin(a) * .002f,
                                            -.019f - strand * .003f
                                        );
                                    Rod("Frayed copper", p, q, .0035f, _copper);
                                }
                            }
                        );
                    }
                );
                var cable = new GameObject("Flexible cable " + wire);
                cable.transform.SetParent(_root, false);
                var line = cable.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 24;
                line.widthMultiplier = .028f;
                line.generateLightingData = true;
                line.numCornerVertices = 3;
                line.numCapVertices = 3;
                line.sharedMaterial = Mat("Cable insulation " + wire, CableColor(wire));
                var points = new Vector3[24];
                for (int p = 0; p < points.Length; p++)
                {
                    float t = p / 23f;
                    points[p] =
                        Vector3.Lerp(anchorObject.localPosition, plug.localPosition, t)
                        + V(0, -.12f, .06f) * Mathf.Sin(t * Mathf.PI);
                }
                line.SetPositions(points);
                cable.AddComponent<CableTubeRenderer>();
            }
            for (int port = 0; port < 6; port++)
            {
                var p = SocketPosition(port);
                Disk("Port collar " + port, p, .11f, .044f, _rust);
                Ring("Silver socket rim " + port, p + V(0, 0, .03f), .095f, _socketSteel);
                var socketVoid = Mat("Socket interior", new Color(.003f, .004f, .003f));
                socketVoid.SetFloat("_Metallic", 0f);
                socketVoid.SetFloat("_Smoothness", 0f);
                Disk("Port recess " + port, p + V(0, 0, .029f), .065f, .012f, socketVoid);
                var number = FeedbackText(
                    (port + 1).ToString(),
                    p + V(-.12f, 0, .03f),
                    .10f,
                    .10f,
                    new Color(.76f, .70f, .54f)
                );
                number.alignment = TextAlignmentOptions.MidlineGeoAligned;
            }
        }

        private static Vector3 SocketPosition(int port) => V(-.34f, 1.92f - port * .225f, .42f);

        private static Color CableColor(int wire) =>
            wire switch
            {
                0 => new Color(.52f, .34f, .045f),
                1 => new Color(.06f, .24f, .12f),
                2 => new Color(.61f, .57f, .43f),
                _ => new Color(.045f, .16f, .28f),
            };

        private static void ShapeMark(int wire, Vector3 center)
        {
            if (wire == 1)
            {
                Ring("Circle wire symbol", center, .07f, _ivory);
                return;
            }
            Vector3[] points = wire switch
            {
                0 => new[]
                {
                    V(0, .04f, 0),
                    V(-.035f, -.03f, 0),
                    V(.035f, -.03f, 0),
                    V(0, .04f, 0),
                },
                2 => new[]
                {
                    V(-.03f, .03f, 0),
                    V(-.03f, -.03f, 0),
                    V(.03f, -.03f, 0),
                    V(.03f, .03f, 0),
                    V(-.03f, .03f, 0),
                },
                _ => new[]
                {
                    V(-.03f, .03f, 0),
                    V(.03f, -.03f, 0),
                    V(0, 0, 0),
                    V(-.03f, -.03f, 0),
                    V(.03f, .03f, 0),
                },
            };
            for (int i = 1; i < points.Length; i++)
            {
                Rod(
                    "Wire symbol stroke",
                    center + points[i - 1],
                    center + points[i],
                    .009f,
                    _ivory
                );
            }
        }

        private static void ConnectSwitchboardFeedback(GameObject prefab)
        {
            var panel = prefab.GetComponent<SwitchboardPanel>();
            var controls = new SwitchboardControl[10];
            var wires = new LineRenderer[4];
            var plugs = new Transform[4];
            var anchors = new Transform[4];
            var strands = new GameObject[4];
            var labels = new TMP_Text[4];
            for (int index = 0; index < 10; index++)
            {
                bool wire = index < 4;
                int number = wire ? index : index - 4;
                var go = Control(
                    "Patch control " + index,
                    wire ? Vector3.zero : SocketPosition(number) + V(0, 0, .03f),
                    V(.13f, .13f, .11f)
                );
                if (wire)
                {
                    go.GetComponent<Collider>().isTrigger = true;
                    plugs[number] = Find("Feedback moving loose end " + number);
                    go.transform.SetParent(plugs[number], false);
                    anchors[number] = Find("Wire anchor " + number);
                    strands[number] = Find("Exposed strands " + number).gameObject;
                    wires[number] = Find("Flexible cable " + number).GetComponent<LineRenderer>();
                    labels[number] = Find("Feedback Wire " + number).GetComponent<TMP_Text>();
                    labels[number].enabled = false;
                }
                var control = go.AddComponent<SwitchboardControl>();
                var data = new SerializedObject(control);
                data.FindProperty("_panel").objectReferenceValue = panel;
                data.FindProperty("_wire").boolValue = wire;
                data.FindProperty("_index").intValue = number;
                data.ApplyModifiedPropertiesWithoutUndo();
                controls[index] = control;
            }
            Set(panel, "_status", Find("Feedback CONNECTING").GetComponent<TMP_Text>());
            Set(panel, "_lamp", Find("Feedback moving switchboard lamp").GetComponent<Renderer>());
            SetArray(panel, "_controls", controls);
            SetArray(panel, "_wireLabels", labels);
            SetArray(panel, "_wires", wires);
            SetArray(panel, "_plugs", plugs);
            SetArray(panel, "_wireAnchors", anchors);
            SetArray(panel, "_frayedEnds", strands);
            Set(panel, "_speaker", DeviceSpeaker(prefab));
            Set(
                panel,
                "_warningClip",
                AssetDatabase.LoadAssetAtPath<AudioClip>(FeedbackAudio + "/SharpWarning.wav")
            );
            BodyCollider(prefab, V(0, 1.39f, -.21f), V(1.42f, 1.95f, .24f));
        }

        private static void FeedbackStrings()
        {
            string[,] entries =
            {
                { "deviceConnecting", "연결 중", "CONNECTING" },
                { "deviceComplete", "완료", "COMPLETE" },
                { "deviceError", "오답", "ERROR" },
                { "deviceHoldRepair", "길게 눌러 수리", "HOLD TO REPAIR" },
                { "deviceEnterCode", "4자리 코드 입력", "ENTER 4 DIGITS" },
                { "deviceConnectAll", "4개 모두 연결 후 확인", "CONNECT ALL 4 TO CHECK" },
            };
            for (int locale = 0; locale < 2; locale++)
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                    "Assets/_Project/Settings/Localization/Frontend_"
                        + (locale == 0 ? "ko" : "en")
                        + ".asset"
                );
                for (int entry = 0; entry < entries.GetLength(0); entry++)
                {
                    table.AddEntry(entries[entry, 0], entries[entry, locale + 1]);
                }
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table);
                AssetDatabase.SaveAssetIfDirty(table.SharedData);
            }
        }
    }
}
