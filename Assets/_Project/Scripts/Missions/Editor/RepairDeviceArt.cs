using System.IO;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Missions.Editor
{
    // Shared by the two independent repair builders; source meshes and textures stay unchanged.
    internal static class RepairDeviceArt
    {
        internal const string ElectricalPanel =
            "Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/Electrical_panel.prefab";
        internal const string Fusebox =
            "Assets/ThirdParty/SciFiWarehouseKit/Prefabs/Structures/Structure Props/Fusebox 02.prefab";
        internal const string PipeFolder =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/";

        internal static GameObject Model(
            Transform parent,
            string path,
            Vector3 position,
            Vector3 rotation,
            float scale = 1f
        )
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                throw new FileNotFoundException("Required project asset is missing.", path);
            }
            var model = Object.Instantiate(source, parent);
            model.name = source.name;
            model.transform.localPosition = position;
            model.transform.localEulerAngles = rotation;
            model.transform.localScale *= scale;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
            return model;
        }

        internal static void Fit(GameObject model, Vector3 center, Vector3 size)
        {
            var wrapper = new GameObject(model.name + " mount").transform;
            wrapper.SetParent(model.transform.parent, false);
            model.transform.SetParent(wrapper, true);
            var bounds = BoundsOf(model);
            wrapper.localScale = new Vector3(
                size.x / bounds.size.x,
                size.y / bounds.size.y,
                size.z / bounds.size.z
            );
            bounds = BoundsOf(model);
            wrapper.position += wrapper.parent.TransformPoint(center) - bounds.center;
        }

        private static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        internal static GameObject Box(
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
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static GameObject Disk(
            Transform parent,
            string name,
            Vector3 position,
            float diameter,
            float depth,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = new Vector3(90, 0, 0);
            go.transform.localScale = new Vector3(diameter, depth / 2f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static GameObject Hitbox(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 size
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        internal static TMP_Text Label(
            Transform parent,
            string value,
            Vector3 position,
            Vector2 size,
            float fontSize,
            Material plate
        )
        {
            if (plate != null)
            {
                Box(
                    parent,
                    "Equipment plate",
                    position + Vector3.forward * 0.016f,
                    new Vector3(size.x, size.y, 0.02f),
                    plate
                );
            }
            var go = new GameObject("Label " + value, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = Vector3.one * 0.001f;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = size * 1000;
            var textObject = new GameObject(
                "Text",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)
            );
            textObject.transform.SetParent(go.transform, false);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.rectTransform.sizeDelta = size * 1000;
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Frontend-Korean-Static.asset"
            );
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * 0.55f;
            text.fontSizeMax = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.85f, 0.84f, 0.72f);
            text.text = value;
            text.raycastTarget = false;
            textObject.AddComponent<LocalizedFontBinding>();
            return text;
        }

        internal static Material Material(
            string folder,
            string name,
            Color color,
            float emission = 0f
        )
        {
            string path = folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0.25f);
            material.SetFloat("_Smoothness", 0.22f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
