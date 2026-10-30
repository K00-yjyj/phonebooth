using System;
using System.IO;
using System.Linq;
using FactoryEscape.Exploration;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        private const string Materials = "Assets/_Project/Art/Materials/CoreMissions";
        private static Transform _root;
        private static TMP_FontAsset _font;
        private static Material _dark,
            _steel,
            _amber,
            _green;

        [MenuItem("Factory Escape/Missions/Apply Core Mission Artwork")]
        public static void Build()
        {
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"
            );
            _dark = Mat("Dark enamel", new Color(.07f, .08f, .073f));
            _steel = Mat("Worn brass", new Color(.28f, .27f, .20f));
            _amber = Mat("Amber", new Color(.8f, .36f, .035f), .6f);
            _green = Mat("Ready green", new Color(.07f, .6f, .25f), .7f);
            PrepareGeometry();
            Apply("RepairStation", RepairCore, ConnectRepair);
            Apply("ValveStation", ValveCore, ConnectValve);
            Apply("SecurityKeypad", KeypadCore, ConnectKeypad);
            Apply("GeneratorStation", GeneratorCore, ConnectGenerator);
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[CoreMissionArt] Applied approved artwork to four existing mission prefabs."
            );
        }

        private static void Apply(string name, Action build, Action<GameObject> connect)
        {
            string path = "Assets/_Project/Prefabs/Missions/" + name + ".prefab";
            ApplyFeedbackPrefab(path, build, connect);
        }

        private static void ApplyFeedbackPrefab(
            string path,
            Action build,
            Action<GameObject> connect
        )
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (Transform child in prefab.transform.Cast<Transform>().ToArray())
                {
                    Object.DestroyImmediate(child.gameObject);
                }
                var art = new GameObject("Artwork");
                SceneManager.MoveGameObjectToScene(art, prefab.scene);
                _root = art.transform;
                build();
                connect(prefab);
                BakeStaticGeometry(name);
                art.transform.SetParent(prefab.transform, false);
                art.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var scanGlow = prefab.GetComponent<ScanGlow>();
                if (scanGlow != null)
                {
                    var glow = new SerializedObject(scanGlow);
                    var meshes = _root
                        .GetComponentsInChildren<MeshFilter>()
                        .Where(m =>
                            m.GetComponentInParent<TMP_Text>() == null
                            && m.GetComponent<Renderer>() is { enabled: true } r
                            && r.bounds.size.magnitude > .35f
                        )
                        .ToArray();
                    var list = glow.FindProperty("_glowMeshes");
                    list.arraySize = meshes.Length;
                    for (int i = 0; i < meshes.Length; i++)
                    {
                        list.GetArrayElementAtIndex(i).objectReferenceValue = meshes[i];
                    }
                    glow.ApplyModifiedPropertiesWithoutUndo();
                }
                PairedDeviceFloorLabelBuilder.Apply(prefab);
                var saved = PrefabUtility.SaveAsPrefabAsset(prefab, path);
                var networkObject = saved.GetComponent<Unity.Netcode.NetworkObject>();
                if (networkObject != null)
                {
                    networkObject.SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver);
                    EditorUtility.SetDirty(networkObject);
                    PrefabUtility.SavePrefabAsset(saved);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        private static Transform Find(string name) =>
            _root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static Vector3 V(float x, float y, float z) => new(x, y, z);

        private static void Set(Object target, string name, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BodyCollider(GameObject prefab, Vector3 center, Vector3 size)
        {
            var collider = prefab.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = prefab.AddComponent<BoxCollider>();
            }
            collider.center = center;
            collider.size = size;
        }

        private static void ConnectRepair(GameObject prefab)
        {
            var mission = prefab.GetComponent<RepairMission>();
            Set(mission, "_progressBar", Progress("Repair progress", V(-.08f, 1.81f, .438f), .30f));
            Set(mission, "_lamp", Find("Status lamp").GetComponent<Renderer>());
            BodyCollider(prefab, V(0, 1.34f, -.25f), V(.96f, 1.16f, .34f));
        }

        private static void ConnectValve(GameObject prefab)
        {
            var mission = prefab.GetComponent<ValveMission>();
            Set(mission, "_pressureText", Find("Plate 42").GetComponent<TMP_Text>());
            Set(mission, "_lamp", Find("Valve status lens").GetComponent<Renderer>());
            var wheel = Find("Pressure wheel pivot");
            Set(mission, "_wheel", wheel);
            Set(mission, "_pressureNeedle", Find("Pressure gauge needle"));
            ValveButton(
                prefab,
                mission,
                "Raise pressure",
                wheel.localPosition,
                V(.48f, .48f, .16f),
                ValveMission.Action.Raise
            );
            ValveButton(
                prefab,
                mission,
                "Bleed pressure",
                V(.51f, 1.14f, .42f),
                V(.32f, .14f, .16f),
                ValveMission.Action.Lower
            );
            ValveButton(
                prefab,
                mission,
                "Confirm pressure",
                V(-.55f, 1.27f, .46f),
                V(.20f, .20f, .14f),
                ValveMission.Action.Confirm
            );
            BodyCollider(prefab, V(0, 1.3f, -.16f), V(1.55f, 2.6f, .25f));
        }

        private static void ValveButton(
            GameObject prefab,
            ValveMission mission,
            string name,
            Vector3 position,
            Vector3 size,
            ValveMission.Action action
        )
        {
            var go = Control(name, position, size);
            var control = go.AddComponent<ValveControl>();
            var data = new SerializedObject(control);
            data.FindProperty("_mission").objectReferenceValue = mission;
            data.FindProperty("_kind").enumValueIndex = (int)action;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConnectKeypad(GameObject prefab)
        {
            var mission = prefab.GetComponent<SecurityCodeMission>();
            Set(mission, "_display", Find("Plate 12__").GetComponent<TMP_Text>());
            Set(mission, "_lamp", Find("Access lamp lens").GetComponent<Renderer>());
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                var go = Control(
                    "Key " + keys[i],
                    V((1 - i % 3) * .13f, 1.46f - (i / 3) * .135f, .365f),
                    V(.112f, .112f, .07f)
                );
                var key = go.AddComponent<KeypadButton>();
                var data = new SerializedObject(key);
                data.FindProperty("_mission").objectReferenceValue = mission;
                var kind = i switch
                {
                    9 => KeypadButton.Key.Clear,
                    11 => KeypadButton.Key.Enter,
                    _ => KeypadButton.Key.Digit,
                };
                data.FindProperty("_key").enumValueIndex = (int)kind;
                data.FindProperty("_digit").intValue =
                    kind == KeypadButton.Key.Digit ? int.Parse(keys[i]) : 0;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            BodyCollider(prefab, V(0, 1.38f, -.20f), V(.55f, .88f, .20f));
        }

        private static void ConnectGenerator(GameObject prefab)
        {
            var mission = prefab.GetComponent<GeneratorMission>();
            Set(mission, "_statusText", Find("Plate 0 / 4").GetComponent<TMP_Text>());
            Set(mission, "_lamp", Find("Starter switch").GetComponent<Renderer>());
            Set(mission, "_progressBar", Progress("Starter progress", V(.81f, 1.36f, .73f), .24f));
            var data = new SerializedObject(mission);
            var sockets = data.FindProperty("_sockets");
            sockets.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var insert = Find("Inserted module " + (i + 1)).gameObject;
                sockets.GetArrayElementAtIndex(i).objectReferenceValue = insert;
                insert.SetActive(false);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            BodyCollider(prefab, V(0, .73f, -.47f), V(2.12f, 1.46f, .94f));
        }

        private static GameObject Control(string name, Vector3 position, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            go.AddComponent<BoxCollider>().size = size;
            var hint = new SerializedObject(go.AddComponent<InteractionHint>());
            hint.FindProperty("_requiresAim").boolValue = true;
            hint.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        private static Transform Progress(string name, Vector3 left, float width)
        {
            var bar = new GameObject(name).transform;
            bar.SetParent(_root, false);
            bar.localPosition = left;
            var fill = Box(
                "Progress fill",
                left - V(width / 2, 0, 0),
                V(width, .024f, .012f),
                _amber
            );
            fill.transform.SetParent(bar, true);
            bar.localScale = V(0, 1, 1);
            return bar;
        }

        private static Material Mat(string name, Color color, float glow = 0)
        {
            var material = RepairDeviceArt.Material(Materials, name, color, glow);
            return material;
        }

        private static GameObject Shape(
            string name,
            PrimitiveType type,
            Vector3 position,
            Vector3 size,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (type == PrimitiveType.Cube)
            {
                go.GetComponent<MeshFilter>().sharedMesh = _beveledBox;
            }
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Box(
            string name,
            Vector3 position,
            Vector3 size,
            Material material
        ) => Shape(name, PrimitiveType.Cube, position, size, material);

        private static void Disk(
            string name,
            Vector3 position,
            float diameter,
            float depth,
            Material material
        )
        {
            var go = Shape(
                name,
                PrimitiveType.Cylinder,
                position,
                V(diameter, depth / 2, diameter),
                material
            );
            go.transform.localEulerAngles = V(90, 0, 0);
        }

        private static void Label(
            string text,
            Vector3 position,
            float size,
            Color color,
            float width = 1.1f
        )
        {
            var go = new GameObject("Plate " + text);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = V(0, 180, 0);
            var label = go.AddComponent<TextMeshPro>();
            label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(width, .15f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.ForceMeshUpdate();
        }

        private static void Cable(
            string name,
            Vector3 start,
            Vector3 end,
            Material material,
            float sag = .15f,
            float width = .025f
        )
        {
            var previous = start;
            for (int i = 1; i <= 24; i++)
            {
                float t = i / 24f;
                var p = Vector3.Lerp(start, end, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * sag;
                p.z += Mathf.Sin(t * Mathf.PI) * .12f;
                Rod(name, previous, p, width, material);
                previous = p;
            }
        }
    }
}
