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

        [MenuItem("Factory Escape/Missions/Apply Five Device Feedback Designs")]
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
            _copper = FeedbackMetal("Exposed copper", new Color(.09f, .028f, .009f), 0f, .05f);
            _copper.SetFloat("_SpecularHighlights", 0f);
            _copper.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _beveledBox = AssetDatabase.LoadAssetAtPath<Mesh>(Models + "/Beveled unit box.asset");
            _ring = AssetDatabase.LoadAssetAtPath<Mesh>(Models + "/Unit torus.asset");
            _workLamp = Mat("Feedback work lamp", new Color(.8f, .38f, .08f), .7f);
            _olive = FeedbackMetal(
                "Feedback olive enamel",
                new Color(.14f, .17f, .075f),
                .08f,
                .14f
            );
            _rust = FeedbackMetal("Feedback rust steel", new Color(.095f, .11f, .105f), .65f, .23f);
            _steel = FeedbackMetal(
                "Feedback worn brass",
                new Color(.24f, .205f, .115f),
                .72f,
                .20f
            );
            _redPaint = FeedbackMetal(
                "Feedback red paint",
                new Color(.32f, .025f, .012f),
                .08f,
                .15f
            );
            _yellowPaint = FeedbackMetal(
                "Feedback ochre paint",
                new Color(.25f, .18f, .065f),
                .50f,
                .20f
            );
            _junction = FeedbackMetal(
                "Feedback grey painted steel",
                new Color(.38f, .39f, .35f),
                .12f,
                .16f
            );
            _pedestal = FeedbackMetal(
                "Feedback pedestal rust",
                new Color(.17f, .12f, .075f),
                .35f,
                .12f
            );
            _ivory = Mat("Feedback dial ivory", new Color(.58f, .54f, .43f));
            _ceramic = Mat("Feedback fuse ceramic", new Color(.47f, .46f, .40f));
            _rubber = Mat("Feedback control rubber", new Color(.015f, .018f, .014f));
            _rubber.SetFloat("_Metallic", 0f);
            _rubber.SetFloat("_Smoothness", .12f);
            FeedbackStrings();
            Apply("RepairStation", RepairFeedbackArt, ConnectRepairFeedback);
            Apply("SecurityKeypad", KeypadFeedbackArt, ConnectKeypadFeedback);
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
            const string Restart = "Assets/_Project/Prefabs/Missions/SynchronizedRestart/";
            ApplyFeedbackPrefab(
                Restart + "RestartDevice.prefab",
                () => RestartFeedbackArt(false),
                p => ConnectRestartFeedback(p, false)
            );
            ApplyFeedbackPrefab(
                Restart + "RestartPressureDevice.prefab",
                () => RestartFeedbackArt(true),
                p => ConnectRestartFeedback(p, true)
            );
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[DeviceFeedback] Updated five approved device types; existing prefab GUIDs and mission references retained."
            );
        }

        private static Material FeedbackMetal(
            string name,
            Color color,
            float metallic,
            float smoothness
        )
        {
            const string Surface =
                "Assets/ThirdParty/MODULAR_HORROR_ASSET/Textures/Other_TExtures/metal-rusty/Bitmap2Material_3_";
            var material = Mat(name, color);
            // Neutral wear preserves the paint colour under the player's warm flashlight.
            material.shaderKeywords = Array.Empty<string>();
            material.SetTexture("_ParallaxMap", null);
            material.SetTexture("_OcclusionMap", null);
            material.SetTexture("_MetallicGlossMap", null);
            material.SetTexture("_SpecGlossMap", null);
            material.SetFloat("_Parallax", 0f);
            material.SetTexture(
                "_BaseMap",
                AssetDatabase.LoadAssetAtPath<Texture2D>(Surface + "Roughness.png")
            );
            material.SetTexture(
                "_BumpMap",
                AssetDatabase.LoadAssetAtPath<Texture2D>(Surface + "Normal.png")
            );
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureScale("_BumpMap", Vector2.one);
            material.SetFloat("_BumpScale", .14f);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.EnableKeyword("_NORMALMAP");
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Services(float width = .94f)
        {
            Box("Rusted equipment pedestal", V(0, .29f, .13f), V(.35f, .55f, .25f), _pedestal);
            Box("Pedestal foot", V(0, .025f, .16f), V(.48f, .05f, .38f), _pedestal);
            Vents(V(0, .37f, .27f), 4, .21f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * .5f + .09f);
                for (int pipe = 0; pipe < 3; pipe++)
                {
                    Conduit(x + side * pipe * .055f, 2.65f - pipe * .05f, .18f, .07f);
                }
                Box("Junction box rim", V(x, .67f, .13f), V(.25f, .48f, .16f), _rust);
                Box("Junction access door", V(x, .67f, .22f), V(.21f, .42f, .035f), _junction);
                Corners(V(x, .67f, .246f), .16f, .36f);
                Box(
                    "Junction latch",
                    V(x - side * .065f, .65f, .25f),
                    V(.035f, .035f, .015f),
                    _steel
                );
            }
            Rod(
                "Upper service pipe",
                V(.15f, 2.3f, .11f),
                V(.15f, 2.85f, .11f),
                .07f,
                _yellowPaint
            );
        }

        private static void Cabinet(string title, float centerY = 1.45f, float height = 1.74f)
        {
            Services(1.05f);
            HousingBox("Steel cabinet rim", V(0, centerY, .19f), V(1.10f, height, .24f), _rust);
            HousingBox(
                "Olive cabinet front",
                V(0, centerY, .32f),
                V(1.03f, height - .07f, .04f),
                _olive
            );
            Corners(V(0, centerY, .35f), .95f, height - .15f);
            Plate(title, V(0, centerY + height * .5f + .03f, .34f), .83f, .12f);
        }

        private static void HousingBox(
            string name,
            Vector3 position,
            Vector3 size,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
            if (height > width * .5f)
            {
                label.textWrappingMode = TextWrappingModes.Normal;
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
            Label(text, position, height * 6f, color, width);
            var label = Find("Plate " + text).GetComponent<TMP_Text>();
            label.gameObject.name = "Feedback " + text;
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.enableAutoSizing = true;
            label.fontSizeMin = height * .9f;
            label.fontSizeMax = height * 6f;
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

        private static void RepairFeedbackArt()
        {
            RepairCore();
            Find("Inspection lamp glass").GetComponent<Renderer>().sharedMaterial = Mat(
                "Feedback work lamp",
                new Color(.8f, .38f, .08f),
                .7f
            );
            foreach (var filter in _root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.name == "Fuse service cable")
                {
                    Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(filter);
                }
            }
            for (int wire = 0; wire < 3; wire++)
            {
                var cable = new GameObject("Smooth service cable " + wire);
                cable.transform.SetParent(_root, false);
                var line = cable.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 32;
                line.widthMultiplier = .026f;
                line.numCapVertices = 3;
                line.sharedMaterial = wire switch
                {
                    0 => _rubber,
                    1 => _redPaint,
                    _ => _yellowPaint,
                };
                for (int point = 0; point < 32; point++)
                {
                    float t = point / 31f;
                    var p = Vector3.Lerp(
                        V(.25f - wire * .24f, 1.14f, .47f),
                        V(-.32f, .99f + wire * .045f, .43f),
                        t
                    );
                    p.y -= Mathf.Sin(t * Mathf.PI) * .12f;
                    p.z += Mathf.Sin(t * Mathf.PI) * .12f;
                    line.SetPosition(point, p);
                }
            }
            Services();
            Plate("MAINTENANCE", V(0, 1.98f, .28f), .83f, .12f);
            Box("Progress readout housing", V(-.62f, 1.61f, .30f), V(.34f, .35f, .18f), _olive);
            Box("Progress black glass", V(-.62f, 1.65f, .402f), V(.29f, .15f, .015f), _rubber);
            FeedbackText("0%", V(-.62f, 1.65f, .416f), .27f, .13f, new Color(1f, .23f, .05f));
            Plate("HOLD TO REPAIR", V(-.62f, 1.16f, .40f), .32f, .29f, "deviceHoldRepair");
            for (int core = 0; core < 3; core++)
            {
                float x = .25f - core * .24f;
                Assembly(
                    "Feedback moving repair core " + core,
                    V(x, 1.22f, .479f),
                    () => Rod("Green charge", V(0, 0, 0), V(0, .30f, 0), .102f, _green)
                );
            }
        }

        private static void ConnectRepairFeedback(GameObject prefab)
        {
            ConnectRepair(prefab);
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

        private static void KeypadFeedbackArt()
        {
            Cabinet("SECURITY ACCESS", 1.43f, 1.42f);
            Box("Keypad recess", V(0, 1.32f, .36f), V(.80f, .92f, .03f), _rubber);
            Box("Code screen bezel", V(0, 1.90f, .365f), V(.71f, .24f, .04f), _steel);
            Box("Code screen glass", V(0, 1.90f, .395f), V(.65f, .18f, .022f), _rubber);
            FeedbackText("____", V(0, 1.90f, .411f), .61f, .16f, new Color(1f, .23f, .05f));
            Disk("Access lamp lens", V(-.43f, 1.92f, .38f), .06f, .035f, _amber);
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                var p = KeyPosition(i);
                Box("Key rim " + keys[i], p, V(.192f, .164f, .055f), _steel);
                Box(
                    "Key cap " + keys[i],
                    p + V(0, 0, .034f),
                    V(.16f, .134f, .036f),
                    i switch
                    {
                        9 => _redPaint,
                        11 => _green,
                        _ => _ceramic,
                    }
                );
                FeedbackText(
                    keys[i],
                    p + V(0, 0, .058f),
                    .15f,
                    .12f,
                    i == 9 || i == 11 ? Color.white : Color.black
                );
            }
            Plate("ENTER 4 DIGITS", V(0, .78f, .36f), .77f, .105f, "deviceEnterCode");
        }

        private static Vector3 KeyPosition(int index) =>
            V((1 - index % 3) * .23f, 1.60f - index / 3 * .205f, .40f);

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
            BodyCollider(prefab, V(0, 1.43f, -.22f), V(1.1f, 1.42f, .23f));
        }

        private static void SwitchboardFeedbackArt()
        {
            Cabinet("SWITCHBOARD", 1.47f, 1.55f);
            Box("Status bezel", V(0, 2.04f, .37f), V(.77f, .18f, .045f), _steel);
            Box("Status glass", V(0, 2.04f, .40f), V(.71f, .13f, .02f), _rubber);
            FeedbackText("CONNECTING", V(0, 2.04f, .418f), .68f, .11f, new Color(1f, .48f, .03f));
            Box("Patch panel", V(0, 1.38f, .37f), V(.86f, 1.03f, .035f), _rubber);
            Corners(V(0, 1.38f, .399f), .79f, .96f);
            Disk("Feedback moving switchboard lamp", V(-.46f, 2.14f, .37f), .065f, .035f, _amber);
            for (int wire = 0; wire < 4; wire++)
            {
                var anchor = V(.24f, 1.76f - wire * .205f, .42f);
                Disk("Fixed cable collar " + wire, anchor, .09f, .06f, _steel);
                ShapeMark(wire, V(.36f, anchor.y, .416f));
                FeedbackText(
                    "Wire " + wire,
                    V(.25f, anchor.y - .083f, .425f),
                    .28f,
                    .065f,
                    _ivory.color
                );
                var anchorObject = new GameObject("Wire anchor " + wire).transform;
                anchorObject.SetParent(_root, false);
                anchorObject.localPosition = anchor + V(0, 0, .03f);
                var plug = Assembly(
                    "Feedback moving loose end " + wire,
                    V(.08f - wire * .055f, 1.49f - wire * .145f, .58f + wire * .008f),
                    () =>
                    {
                        var insulation = Mat("Cable insulation " + wire, CableColor(wire));
                        Disk("Torn cable sheath", V(0, 0, .025f), .027f, .07f, insulation);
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
                line.widthMultiplier = .026f;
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
            }
            for (int port = 0; port < 6; port++)
            {
                var p = SocketPosition(port);
                Disk("Port collar " + port, p, .105f, .05f, _steel);
                Disk("Port recess " + port, p + V(0, 0, .029f), .065f, .012f, _rubber);
                FeedbackText(
                    (port + 1).ToString(),
                    p + V(-.115f, 0, .04f),
                    .09f,
                    .10f,
                    _ivory.color
                );
            }
            Plate("CONNECT ALL 4", V(0, .76f, .36f), .78f, .105f, "deviceConnectAll");
        }

        private static Vector3 SocketPosition(int port) => V(-.25f, 1.78f - port * .157f, .42f);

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
                    wire ? Vector3.zero : SocketPosition(number) + V(0, 0, .04f),
                    V(.13f, .13f, .11f)
                );
                if (wire)
                {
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
            BodyCollider(prefab, V(0, 1.47f, -.21f), V(1.10f, 1.55f, .24f));
        }

        private static void RestartFeedbackArt(bool pressure)
        {
            Cabinet(pressure ? "PRESSURE / B" : "POWER / A", 1.46f, 1.74f);
            var display = RestartDisplayBuilder.Build(_root);
            display.transform.Find("Recessed steel bezel").GetComponent<Renderer>().sharedMaterial =
                _olive;
            foreach (var binding in display.GetComponentsInChildren<LocalizedFontBinding>())
            {
                binding.SetFontEntry("PDA");
            }
            display.transform.localPosition = V(0, 1.97f, .39f);
            display.transform.localEulerAngles = V(0, 180, 0);
            display.transform.localScale = V(.78f, .78f, 1f);
            FeedbackText("CALL REQUIRED", V(0, 2.22f, .37f), .84f, .09f, _amber.color);
            Assembly(
                "Handset pictogram",
                V(.39f, 2.22f, .395f),
                () =>
                {
                    Rod("Handset spine", V(-.025f, -.018f, 0), V(.025f, .018f, 0), .009f, _ivory);
                    Box("Handset earpiece", V(-.026f, -.021f, 0), V(.028f, .018f, .012f), _ivory);
                    Box("Handset mouthpiece", V(.026f, .021f, 0), V(.028f, .018f, .012f), _ivory);
                }
            );
            Disk("Feedback moving ready lamp", V(.45f, 2.22f, .36f), .055f, .03f, _amber);
            if (pressure)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .25f;
                    Rod(
                        "Pressure service pipe",
                        V(x, .83f, .38f),
                        V(x, 1.7f, .38f),
                        .12f,
                        _yellowPaint
                    );
                    foreach (float y in new[] { .86f, 1.3f, 1.65f })
                    {
                        Rod(
                            "Pipe coupling",
                            V(x, y - .023f, .38f),
                            V(x, y + .023f, .38f),
                            .17f,
                            _steel
                        );
                    }
                }
                Wheel("Feedback moving first control", V(.25f, 1.43f, .55f), _redPaint);
                Wheel("Feedback moving second control", V(-.25f, 1.43f, .55f), _yellowPaint);
                Dial(V(.25f, 1.02f, .48f));
                Box("Coolant sight frame", V(-.25f, 1.04f, .46f), V(.14f, .38f, .065f), _steel);
                Box("Coolant dark window", V(-.25f, 1.04f, .502f), V(.09f, .32f, .02f), _rubber);
                Assembly(
                    "Feedback moving coolant fill",
                    V(-.25f, .88f, .52f),
                    () => Box("Visible coolant", V(0, .16f, 0), V(.073f, .32f, .012f), _green)
                );
                Plate("1 RELEASE", V(.25f, 1.70f, .49f), .43f, .11f);
                Plate("2 COOLANT", V(-.25f, 1.70f, .49f), .43f, .11f);
            }
            else
            {
                Plate("1 ISOLATE", V(.31f, 1.55f, .38f), .33f, .16f);
                Disk("Isolation switch bezel", V(-.10f, 1.53f, .42f), .30f, .06f, _steel);
                Disk("Isolation switch boot", V(-.10f, 1.53f, .46f), .23f, .06f, _rubber);
                Assembly(
                    "Feedback moving first control",
                    V(-.10f, 1.53f, .50f),
                    () =>
                    {
                        Box(
                            "Red isolator handle",
                            V(-.10f, 0, 0),
                            V(.28f, .065f, .065f),
                            _redPaint
                        );
                        Screw(V(0, 0, .04f));
                    }
                );
                FeedbackText("ON", V(-.32f, 1.53f, .39f), .12f, .07f, _ivory.color);
                FeedbackText("OFF", V(-.10f, 1.31f, .39f), .14f, .07f, _ivory.color);
                Plate("2 SEAT FUSE", V(.31f, 1.10f, .38f), .33f, .18f);
                foreach (float x in new[] { -.31f, .11f })
                {
                    Box("Fuse contact block", V(x, 1.10f, .42f), V(.10f, .19f, .10f), _rubber);
                    Disk("Fuse contact cap", V(x, 1.10f, .48f), .12f, .04f, _steel);
                }
                Assembly(
                    "Feedback moving second control",
                    V(-.10f, 1.10f, .59f),
                    () =>
                    {
                        Rod(
                            "Ceramic cartridge fuse",
                            V(-.17f, 0, 0),
                            V(.17f, 0, 0),
                            .105f,
                            _ceramic
                        );
                        foreach (float x in new[] { -.18f, .18f })
                        {
                            Rod(
                                "Fuse metal cap",
                                V(x - .035f, 0, 0),
                                V(x + .035f, 0, 0),
                                .125f,
                                _steel
                            );
                        }
                    }
                );
            }
            Box("Restart button plate", V(0, .72f, .39f), V(.47f, .28f, .04f), _steel);
            Ring("Feedback moving restart ring", V(0, .75f, .45f), .23f, _amber);
            Disk("Feedback moving restart button", V(0, .75f, .49f), .17f, .07f, _redPaint);
            Box("Restart label plate", V(0, .55f, .40f), V(.47f, .09f, .018f), _rubber);
            Plate(
                "KEEP CALL / PRESS TOGETHER",
                V(0, .40f, .29f),
                .95f,
                .105f,
                "restartHardwareCall"
            );
            Plate("5 SEC FROM FIRST PRESS", V(0, .28f, .29f), .95f, .105f, "restartHardwareWindow");
        }

        private static void Wheel(string name, Vector3 position, Material paint)
        {
            Assembly(
                name,
                position,
                () =>
                {
                    Ring("Valve handwheel", Vector3.zero, .29f, paint);
                    Disk("Valve wheel hub", Vector3.zero, .065f, .055f, _steel);
                    for (int spoke = 0; spoke < 4; spoke++)
                    {
                        float a = spoke * Mathf.PI * .5f;
                        Rod(
                            "Valve spoke",
                            Vector3.zero,
                            V(Mathf.Cos(a) * .13f, Mathf.Sin(a) * .13f, 0),
                            .018f,
                            paint
                        );
                    }
                }
            );
        }

        private static void Dial(Vector3 position)
        {
            Assembly(
                "Pressure dial",
                position,
                () =>
                {
                    Disk("Gauge housing", Vector3.zero, .34f, .07f, _steel);
                    Disk("Gauge ivory face", V(0, 0, .042f), .305f, .012f, _ivory);
                    for (int tick = 0; tick <= 20; tick++)
                    {
                        float angle = Mathf.Lerp(-125, 125, tick / 20f);
                        float a = angle * Mathf.Deg2Rad;
                        var mark = Box(
                            "Gauge tick",
                            V(-Mathf.Sin(a) * .13f, Mathf.Cos(a) * .13f, .053f),
                            V(.004f, tick % 5 == 0 ? .024f : .012f, .005f),
                            _rubber
                        );
                        mark.transform.localEulerAngles = V(0, 0, angle);
                        if (tick % 5 == 0)
                        {
                            FeedbackText(
                                (80 - tick * 4).ToString(),
                                V(-Mathf.Sin(a) * .098f, Mathf.Cos(a) * .098f, .058f),
                                .06f,
                                .045f,
                                Color.black
                            );
                        }
                    }
                    FeedbackText("bar", V(0, -.085f, .058f), .08f, .04f, Color.black);
                    Assembly(
                        "Feedback moving pressure needle",
                        V(0, 0, .065f),
                        () =>
                        {
                            Box("Gauge needle", V(0, .048f, 0), V(.008f, .115f, .006f), _redPaint);
                            Disk("Needle pin", Vector3.zero, .025f, .012f, _steel);
                        }
                    );
                }
            );
        }

        private static void ConnectRestartFeedback(GameObject prefab, bool pressure)
        {
            var device = prefab.GetComponent<RestartDevice>();
            var display = _root.GetComponentInChildren<RestartDisplay>();
            Set(device, "_display", display);
            Set(device, "_status", display.Status);
            Set(device, "_callStatus", Find("Feedback CALL REQUIRED").GetComponent<TMP_Text>());
            Set(device, "_readyLamp", Find("Feedback moving ready lamp").GetComponent<Renderer>());
            Set(
                device,
                "_buttonRing",
                Find("Feedback moving restart ring").GetComponent<Renderer>()
            );
            var labels = new TMP_Text[3];
            var controls = new RestartControl[3];
            Vector3[] positions = pressure
                ? new[] { V(.25f, 1.43f, .55f), V(-.25f, 1.43f, .55f), V(0, .75f, .51f) }
                : new[] { V(-.10f, 1.53f, .53f), V(-.10f, 1.10f, .59f), V(0, .75f, .51f) };
            for (int step = 0; step < 3; step++)
            {
                var control = Control(
                        "Restart control " + step,
                        positions[step],
                        V(step == 2 ? .23f : .32f, step == 2 ? .23f : .25f, .16f)
                    )
                    .AddComponent<RestartControl>();
                var data = new SerializedObject(control);
                data.FindProperty("_device").objectReferenceValue = device;
                data.FindProperty("_step").intValue = step;
                data.ApplyModifiedPropertiesWithoutUndo();
                controls[step] = control;
                Vector3 p = V(0, .55f, .43f);
                if (step < 2)
                {
                    if (pressure)
                    {
                        p = V(step == 0 ? .25f : -.25f, 1.61f, .50f);
                    }
                    else
                    {
                        p = V(.31f, step == 0 ? 1.36f : .93f, .40f);
                    }
                }
                labels[step] = FeedbackText(
                    "Step " + step,
                    p,
                    step == 2 ? .4f : .43f,
                    .06f,
                    _ivory.color
                );
            }
            SetArray(device, "_controls", controls);
            SetArray(device, "_labels", labels);
            var motion =
                prefab.GetComponent<RestartDeviceMotion>()
                ?? prefab.AddComponent<RestartDeviceMotion>();
            Set(motion, "_device", device);
            Set(motion, "_firstControl", Find("Feedback moving first control"));
            Set(motion, "_secondControl", Find("Feedback moving second control"));
            Set(motion, "_button", Find("Feedback moving restart button"));
            Set(motion, "_speaker", DeviceSpeaker(prefab));
            Set(
                motion,
                "_click",
                AssetDatabase.LoadAssetAtPath<AudioClip>(FeedbackAudio + "/MechanicalClick.wav")
            );
            Set(
                motion,
                "_release",
                AssetDatabase.LoadAssetAtPath<AudioClip>(FeedbackAudio + "/PressureRelease.wav")
            );
            var serialized = new SerializedObject(motion);
            serialized.FindProperty("_pressure").boolValue = pressure;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (pressure)
            {
                Set(motion, "_needle", Find("Feedback moving pressure needle"));
                Set(motion, "_coolant", Find("Feedback moving coolant fill"));
            }
            BodyCollider(prefab, V(0, 1.46f, -.20f), V(1.10f, 1.74f, .24f));
        }

        private static void FeedbackStrings()
        {
            string[,] entries =
            {
                { "deviceConnecting", "연결 중", "CONNECTING" },
                { "deviceComplete", "완료", "COMPLETE" },
                { "deviceError", "오답", "ERROR" },
                { "deviceCallConnected", "통화 연결됨", "CALL CONNECTED" },
                { "deviceCallOffline", "통화 대기", "CALL OFFLINE" },
                { "deviceCallRequired", "상대 장치와 통화하세요", "CALL REQUIRED" },
                { "deviceHoldRepair", "길게 눌러 수리", "HOLD TO REPAIR" },
                { "deviceEnterCode", "4자리 코드 입력", "ENTER 4 DIGITS" },
                { "deviceConnectAll", "4개 모두 연결 후 확인", "CONNECT ALL 4 TO CHECK" },
                { "restartHardwareCall", "통화 유지 · 함께 누르기", "KEEP CALL / PRESS TOGETHER" },
                { "restartHardwareWindow", "첫 누름부터 5초", "5 SEC FROM FIRST PRESS" },
                { "restartAPressed", "A 누름 · B 대기", "A PRESSED / B WAITING" },
                { "restartBPressed", "A 대기 · B 누름", "A WAITING / B PRESSED" },
                { "restartWaitPartner", "상대편 누름 대기", "WAIT FOR PARTNER" },
                { "restartPressNow", "지금 누르세요", "PRESS NOW" },
                { "restartPressTogether", "함께 누르세요", "PRESS TOGETHER" },
                { "restartCallPartner", "A/B 전화 연결 후 조작", "CONNECT THE A/B PHONES" },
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
            }
        }
    }
}
