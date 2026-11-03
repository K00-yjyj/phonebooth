using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Localization.Components;

namespace FactoryEscape.Telephone.Editor
{
    public static class TelephoneBatteryDisplayBuilder
    {
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private static readonly Color _amber = new(1f, 0.68f, 0.22f);

        [MenuItem("Factory Escape/Telephone/Build Battery Screen")]
        public static void Build()
        {
            var root = PrefabUtility.LoadPrefabContents(BoothPath);
            try
            {
                var phone = root.GetComponent<TelephoneScreen>();
                var phoneData = new SerializedObject(phone);
                var screen = (Transform)phoneData.FindProperty("_screen").objectReferenceValue;
                // Preserve the existing display and its references when regenerating.
                if (screen.GetComponentInChildren<TelephoneBatteryDisplay>(true) != null)
                {
                    return;
                }

                var bounds = screen.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 size = Vector3.Scale(bounds.size, screen.lossyScale);
                float height = 640f * size.y / size.x;
                var display = new GameObject(
                    "BatteryDisplay",
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(TelephoneBatteryDisplay)
                );
                var rect = (RectTransform)display.transform;
                rect.SetParent(screen, false);
                rect.sizeDelta = new Vector2(640f, height);
                rect.localPosition = new Vector3(
                    bounds.center.x,
                    bounds.center.y,
                    bounds.max.z + 0.003f
                );
                rect.localRotation = Quaternion.Euler(0f, 180f, 0f);
                rect.localScale = new Vector3(bounds.size.x / 640f, bounds.size.y / height, 1f);
                display.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

                var content = Panel(
                    "Warning",
                    rect,
                    Vector2.zero,
                    rect.sizeDelta,
                    new Color(0.014f, 0.033f, 0.027f)
                );
                content.gameObject.SetActive(false);
                var icon = Panel(
                    "BatteryOutline",
                    content,
                    new Vector2(-7f, 92f),
                    new Vector2(190f, 92f),
                    _amber
                );
                Panel(
                    "BatteryInterior",
                    icon,
                    Vector2.zero,
                    new Vector2(176f, 78f),
                    content.GetComponent<UnityEngine.UI.Image>().color
                );
                Panel(
                    "BatteryTerminal",
                    content,
                    new Vector2(95f, 92f),
                    new Vector2(14f, 40f),
                    _amber
                );
                var charge = Panel("Charge", icon, Vector2.zero, new Vector2(160f, 62f), _amber);
                charge.pivot = new Vector2(0f, 0.5f);
                charge.anchoredPosition = new Vector2(-80f, 0f);
                charge.localScale = new Vector3(0f, 1f, 1f);
                Label("LowBattery", content, new Vector2(0f, -15f), 52f, _amber, "phoneBatteryLow");
                var remaining = Label(
                    "Remaining",
                    content,
                    new Vector2(0f, -91f),
                    34f,
                    new Color(0.66f, 0.8f, 0.73f),
                    "phoneBatteryRemaining"
                );
                var data = new SerializedObject(display.GetComponent<TelephoneBatteryDisplay>());
                data.FindProperty("_booth").objectReferenceValue =
                    root.GetComponent<TelephoneBooth>();
                data.FindProperty("_content").objectReferenceValue = content.gameObject;
                data.FindProperty("_remainingText").objectReferenceValue = remaining;
                data.FindProperty("_charge").objectReferenceValue = charge;
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach (var child in display.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = screen.gameObject.layer;
                }
                PrefabUtility.SaveAsPrefabAsset(root, BoothPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static RectTransform Panel(
            string name,
            Transform parent,
            Vector2 position,
            Vector2 size,
            Color color
        )
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = item.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static LocalizeStringEvent Label(
            string name,
            Transform parent,
            Vector2 position,
            float size,
            Color color,
            string entry
        )
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var text = item.GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = new Vector2(580f, 70f);
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Monoplex/Telephone-MonoplexKR.asset"
            );
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = color;
            text.raycastTarget = false;
            item.AddComponent<LocalizedFontBinding>().SetFontEntry("Telephone");
            var localization = item.AddComponent<LocalizeStringEvent>();
            localization.StringReference.SetReference("Frontend", entry);
            UnityEventTools.AddPersistentListener(localization.OnUpdateString, text.SetText);
            return localization;
        }
    }
}
