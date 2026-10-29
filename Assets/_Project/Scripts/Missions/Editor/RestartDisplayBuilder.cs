using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Missions.Editor
{
    public static class RestartDisplayBuilder
    {
        private static readonly Color _green = new(.12f, .55f, .18f);

        public static RestartDisplay Build(Transform root)
        {
            var housing = new GameObject("Electronic display");
            housing.transform.SetParent(root, false);
            housing.transform.localPosition = new Vector3(.16f, 2.3f, -.34f);
            var metal = RepairDeviceArt.Material(
                "Assets/_Project/Prefabs/Missions/SynchronizedRestart",
                "DisplayBezel",
                new Color(.055f, .075f, .07f)
            );
            metal.color = new Color(.055f, .075f, .07f);
            metal.SetFloat("_Metallic", .65f);
            metal.SetFloat("_Smoothness", .32f);
            var bezel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(bezel.GetComponent<Collider>());
            bezel.name = "Recessed steel bezel";
            bezel.transform.SetParent(housing.transform, false);
            bezel.transform.localScale = new Vector3(1.2f, .48f, .085f);
            bezel.GetComponent<Renderer>().sharedMaterial = metal;
            var screen = new GameObject("Phosphor screen", typeof(RectTransform), typeof(Canvas));
            screen.transform.SetParent(housing.transform, false);
            screen.transform.localPosition = new Vector3(0, 0, -.045f);
            screen.transform.localScale = Vector3.one * .001f;
            screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)screen.transform).sizeDelta = new Vector2(1120, 400);
            Block(
                screen.transform,
                "Glass",
                Vector2.zero,
                new Vector2(1120, 400),
                new Color(.006f, .008f, .006f)
            );
            Block(
                screen.transform,
                "Header rule",
                new Vector2(0, 100),
                new Vector2(1050, 2),
                new Color(.1f, .30f, .22f)
            );
            Block(
                screen.transform,
                "Timer divider",
                new Vector2(130, -25),
                new Vector2(2, 230),
                new Color(.1f, .30f, .22f)
            );
            Text(
                screen.transform,
                "Header",
                "MCC / A     DRIVE CONTROL",
                new Vector2(-10, 148),
                new Vector2(1030, 45),
                30,
                new Color(.45f, .67f, .56f)
            );
            Text(
                screen.transform,
                "State",
                "준비 완료",
                new Vector2(-200, 31),
                new Vector2(600, 72),
                55,
                _green
            );
            Text(
                screen.transform,
                "Channels",
                "A  READY     B  READY",
                new Vector2(-205, -49),
                new Vector2(600, 42),
                27,
                _green
            );
            Text(
                screen.transform,
                "Footer",
                "SYNC LINK  /  ONLINE",
                new Vector2(-205, -139),
                new Vector2(600, 36),
                23,
                new Color(.28f, .55f, .42f)
            );
            Text(
                screen.transform,
                "Timer caption",
                "SYNC / SEC",
                new Vector2(341, -139),
                new Vector2(350, 36),
                23,
                new Color(.45f, .67f, .56f)
            );
            int[] masks = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };
            int[] digits = { 0, 5, 0 };
            for (int d = 0; d < 3; d++)
            {
                float x = 225 + d * 100 + (d == 2 ? 22 : 0);
                Vector2[] pos =
                {
                    new Vector2(x, 66),
                    new Vector2(x + 34, 32),
                    new Vector2(x + 34, -40),
                    new Vector2(x, -74),
                    new Vector2(x - 34, -40),
                    new Vector2(x - 34, 32),
                    new Vector2(x, -4),
                };
                for (int s = 0; s < 7; s++)
                {
                    Block(
                        screen.transform,
                        "Segment " + (d * 7 + s),
                        pos[s],
                        s == 0 || s == 3 || s == 6 ? new Vector2(57, 9) : new Vector2(9, 57),
                        (masks[digits[d]] & (1 << s)) != 0 ? _green : new Color(.025f, .085f, .055f)
                    );
                }
            }
            Block(screen.transform, "Decimal", new Vector2(390, -73), new Vector2(10, 10), _green);
            for (int row = -185; row < 200; row += 9)
            {
                Block(
                    screen.transform,
                    "Scanline",
                    new Vector2(0, row),
                    new Vector2(1120, 1),
                    new Color(0, 0, 0, .14f)
                );
            }
            foreach (float x in new[] { -.575f, .575f })
            {
                foreach (float y in new[] { -.215f, .215f })
                {
                    var screw = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    UnityEngine.Object.DestroyImmediate(screw.GetComponent<Collider>());
                    screw.name = "Display screw";
                    screw.transform.SetParent(housing.transform, false);
                    screw.transform.localPosition = new Vector3(x, y, -.048f);
                    screw.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    screw.transform.localScale = new Vector3(.018f, .006f, .018f);
                    screw.GetComponent<Renderer>().sharedMaterial = metal;
                }
            }
            var display = housing.AddComponent<RestartDisplay>();
            var data = new SerializedObject(display);
            foreach (
                var pair in new[]
                {
                    ("_header", "Header"),
                    ("_state", "State"),
                    ("_channels", "Channels"),
                    ("_footer", "Footer"),
                }
            )
            {
                data.FindProperty(pair.Item1).objectReferenceValue = screen
                    .transform.Find(pair.Item2)
                    .GetComponent<TMP_Text>();
            }
            var segments = data.FindProperty("_segments");
            segments.arraySize = 21;
            for (int i = 0; i < 21; i++)
            {
                segments.GetArrayElementAtIndex(i).objectReferenceValue = screen
                    .transform.Find("Segment " + i)
                    .GetComponent<Image>();
            }
            data.FindProperty("_decimal").objectReferenceValue = screen
                .transform.Find("Decimal")
                .GetComponent<Image>();
            data.ApplyModifiedPropertiesWithoutUndo();
            return display;
        }

        public static Image Block(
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
                typeof(Image)
            );
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TMP_Text Text(
            Transform parent,
            string name,
            string value,
            Vector2 position,
            Vector2 size,
            int fontSize,
            Color color
        )
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)
            );
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-Korean-Static.asset"
            );
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = color;
            text.text = value;
            text.raycastTarget = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * .65f;
            text.fontSizeMax = fontSize;
            go.AddComponent<LocalizedFontBinding>();
            return text;
        }
    }
}
