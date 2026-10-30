using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FactoryEscape.Missions.Editor
{
    public static class PairedDeviceFloorLabelBuilder
    {
        private const string MarkingName = "Paired device floor marking";
        private const string PrefabDirectory = "Assets/_Project/Prefabs/Missions/";
        private static readonly string[] _prefabs =
        {
            "InfoTerminal",
            "SecurityKeypad",
            "InfoTerminalValve",
            "ValveStation",
            "Switchboard/SwitchboardMission",
            "Switchboard/SwitchboardRemote",
        };

        [MenuItem("Factory Escape/Missions/Apply Paired Device Floor Markings")]
        public static void Build()
        {
            foreach (string name in _prefabs)
            {
                string path = PrefabDirectory + name + ".prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Apply(prefab);
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefab);
                }
            }
            AssetDatabase.SaveAssets();
        }

        internal static void Apply(GameObject prefab)
        {
            Vector3 headerPosition;
            Vector3 floorPosition;
            float width = .24f;
            float headerSize = .58f;
            float floorSize = 1.75f;
            string headerText = "PAIRED\nDEVICE";
            Color ink = new(.74f, .68f, .56f);
            switch (prefab.name)
            {
                case "InfoTerminal":
                case "InfoTerminalValve":
                    headerPosition = new Vector3(0, .88f, .037f);
                    floorPosition = new Vector3(0, .70f, .037f);
                    headerSize = .62f;
                    floorSize = 1.95f;
                    break;
                case "SecurityKeypad":
                    headerPosition = new Vector3(-.465f, .76f, -.249f);
                    floorPosition = new Vector3(-.465f, .59f, -.249f);
                    headerSize = .54f;
                    floorSize = 1.6f;
                    ink = new Color(.29f, .12f, .075f);
                    break;
                case "SwitchboardMission":
                case "SwitchboardRemote":
                    headerPosition = new Vector3(-.68f, 1.92f, -.256f);
                    floorPosition = new Vector3(-.68f, 1.74f, -.256f);
                    ink = new Color(.29f, .12f, .075f);
                    break;
                case "ValveStation":
                    headerPosition = new Vector3(-.55f, .74f, -.256f);
                    floorPosition = new Vector3(-.55f, .56f, -.256f);
                    width = .30f;
                    headerSize = .62f;
                    floorSize = 1.95f;
                    break;
                default:
                    return;
            }

            var previous = prefab.transform.Find(MarkingName);
            if (previous != null)
            {
                Object.DestroyImmediate(previous.gameObject);
            }
            var marking = new GameObject(MarkingName);
            marking.transform.SetParent(prefab.transform, false);
            if (prefab.name == "ValveStation")
            {
                marking.transform.localPosition = new Vector3(0, 0, .30f);
                CoreMissionArtBuilder.AddPairedValveCabinet(marking.transform);
            }
            AddText(
                marking.transform,
                "Header",
                headerText,
                headerPosition,
                width,
                headerSize,
                ink
            );
            var floor = AddText(
                marking.transform,
                "Floor",
                "--",
                floorPosition,
                width,
                floorSize,
                ink
            );
            if (!prefab.TryGetComponent<PairedDeviceFloorLabel>(out var label))
            {
                label = prefab.AddComponent<PairedDeviceFloorLabel>();
            }
            var serialized = new SerializedObject(label);
            serialized.FindProperty("_floorText").objectReferenceValue = floor;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_Text AddText(
            Transform parent,
            string name,
            string text,
            Vector3 position,
            float width,
            float size,
            Color color
        )
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = position;
            child.transform.localScale = new Vector3(name == "Header" ? .82f : .9f, 1f, 1f);
            var label = child.AddComponent<TextMeshPro>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"
            );
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.rectTransform.sizeDelta = new Vector2(width, .2f);
            label.raycastTarget = false;
            label.ForceMeshUpdate();
            return label;
        }
    }
}
