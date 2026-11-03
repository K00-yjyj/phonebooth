using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FactoryEscape.Telephone.Editor
{
    public static class TelephoneGlassDamageBuilder
    {
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private const string Folder = "Assets/_Project/Art/Models/PhoneBooth/DamagedGlass";
        private const string DamageName = "DamagedGlass";

        [MenuItem("Factory Escape/Telephone/Build Damaged Glass")]
        public static void Build()
        {
            var booth = PrefabUtility.LoadPrefabContents(BoothPath);
            try
            {
                Configure(booth);
                PrefabUtility.SaveAsPrefabAsset(booth, BoothPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(booth);
            }
        }

        internal static void Configure(GameObject booth)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art/Models/PhoneBooth", "DamagedGlass");
            }
            var edgeMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Fracture.mat");
            if (edgeMaterial == null)
            {
                edgeMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                edgeMaterial.name = "Glass fracture edges";
                edgeMaterial.SetColor("_BaseColor", new Color(0.55f, 0.64f, 0.62f));
                edgeMaterial.SetFloat("_Smoothness", 0.8f);
                edgeMaterial.SetFloat("_Metallic", 0.15f);
                edgeMaterial.SetFloat("_Cull", (float)CullMode.Off);
                AssetDatabase.CreateAsset(edgeMaterial, Folder + "/Fracture.mat");
            }
            var originals = new List<Renderer>();
            var damaged = new List<GameObject>();
            foreach (var name in new[] { "DoorGlass", "SideGlass_-0.46" })
            {
                var pane = booth
                    .GetComponentsInChildren<Transform>(true)
                    .Single(t => t.name == name);
                var previous = pane.Find(DamageName);
                if (previous != null)
                {
                    Object.DestroyImmediate(previous.gameObject);
                }
                var source = pane.GetComponent<MeshRenderer>();
                var dust = pane.GetComponentsInChildren<MeshRenderer>(true)
                    .Single(r => r.name == "LightDustOverlay");
                originals.Add(source);
                originals.Add(dust);
                source.enabled = dust.enabled = true;
                bool front = name == "DoorGlass";
                var bounds = pane.GetComponent<MeshFilter>().sharedMesh.bounds;
                var half = new Vector2(
                    front ? bounds.extents.x : bounds.extents.z,
                    bounds.extents.y
                );
                var random = new System.Random(front ? 430 : 431);
                var center = front ? new Vector2(-0.065f, 0.40f) : new Vector2(0.055f, 0.35f);
                var radius = front ? new Vector2(0.20f, 0.31f) : new Vector2(0.16f, 0.26f);
                var angles = Enumerable.Range(0, 32).Select(i => i * Mathf.PI * 2f / 32f).ToList();
                foreach (float x in new[] { -half.x, half.x })
                {
                    foreach (float y in new[] { -half.y, half.y })
                    {
                        float angle = Mathf.Atan2(y - center.y, x - center.x);
                        angles.Add(Mathf.Repeat(angle, Mathf.PI * 2f));
                    }
                }
                angles.Sort();
                var inner = new List<Vector2>();
                var outer = new List<Vector2>();
                foreach (float angle in angles)
                {
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float jagged = 0.70f + (float)random.NextDouble() * 0.50f;
                    inner.Add(center + Vector2.Scale(direction, radius) * jagged);
                    float horizontal = direction.x > 0f ? half.x - center.x : -half.x - center.x;
                    float vertical = direction.y > 0f ? half.y - center.y : -half.y - center.y;
                    float distance = Mathf.Min(
                        Mathf.Abs(horizontal / direction.x),
                        Mathf.Abs(vertical / direction.y)
                    );
                    outer.Add(center + direction * distance);
                }
                var glassVertices = new List<Vector3>();
                var glassTriangles = new List<int>();
                var uv = new List<Vector2>();
                var crackVertices = new List<Vector3>();
                var crackTriangles = new List<int>();
                for (int i = 0; i < inner.Count; i++)
                {
                    int next = (i + 1) % inner.Count;
                    foreach (var point in new[] { inner[i], outer[i], outer[next], inner[next] })
                    {
                        glassVertices.Add(Point(point, front, 0f));
                        float u = (point.x + half.x) / (half.x * 2f);
                        uv.Add(new Vector2(front ? 1f - u : u, (point.y + half.y) / (half.y * 2f)));
                    }
                    Quad(glassTriangles, glassVertices.Count - 4);
                    Line(inner[i], inner[next], 0.0032f, front, crackVertices, crackTriangles);
                    if (i % 4 == 1)
                    {
                        var middle = Vector2.Lerp(inner[i], outer[i], 0.48f);
                        middle.x += ((float)random.NextDouble() - 0.5f) * 0.06f;
                        Line(inner[i], middle, 0.0022f, front, crackVertices, crackTriangles);
                        Line(middle, outer[i], 0.0012f, front, crackVertices, crackTriangles);
                        var branch = Vector2.Lerp(inner[next], outer[next], 0.75f);
                        Line(middle, branch, 0.0009f, front, crackVertices, crackTriangles);
                    }
                    if (i % 5 < 2)
                    {
                        var start = Vector2.Lerp(inner[i], outer[i], 0.20f);
                        var end = Vector2.Lerp(inner[next], outer[next], 0.24f);
                        Line(start, end, 0.0011f, front, crackVertices, crackTriangles);
                    }
                }
                string id = front ? "Door" : "Side";
                var glass = SaveMesh(id + "Glass", glassVertices, glassTriangles, uv);
                var cracks = SaveMesh(id + "Fractures", crackVertices, crackTriangles, null);
                var root = new GameObject(DamageName);
                root.transform.SetParent(pane, false);
                CreatePart(
                    root.transform,
                    "Remaining glass",
                    glass,
                    source.sharedMaterial,
                    Vector3.zero
                );
                CreatePart(
                    root.transform,
                    "Remaining dust",
                    glass,
                    dust.sharedMaterial,
                    front ? Vector3.forward * 0.002f : Vector3.right * 0.002f
                );
                CreatePart(root.transform, "Fracture edges", cracks, edgeMaterial, Vector3.zero);
                root.SetActive(false);
                damaged.Add(root);
            }
            var data = new SerializedObject(booth.GetComponent<TelephoneRepairVisual>());
            var intact = data.FindProperty("_intactGlass");
            intact.arraySize = originals.Count;
            for (int i = 0; i < originals.Count; i++)
            {
                intact.GetArrayElementAtIndex(i).objectReferenceValue = originals[i];
            }
            var broken = data.FindProperty("_damagedGlass");
            broken.arraySize = damaged.Count;
            for (int i = 0; i < damaged.Count; i++)
            {
                broken.GetArrayElementAtIndex(i).objectReferenceValue = damaged[i];
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Vector3 Point(Vector2 point, bool front, float depth)
        {
            return front
                ? new Vector3(point.x, point.y, depth)
                : new Vector3(depth, point.y, -point.x);
        }

        private static void Quad(List<int> triangles, int start)
        {
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        private static void Line(
            Vector2 start,
            Vector2 end,
            float width,
            bool front,
            List<Vector3> vertices,
            List<int> triangles
        )
        {
            var direction = (end - start).normalized;
            var side = new Vector2(-direction.y, direction.x) * width * 0.5f;
            foreach (var point in new[] { start - side, end - side, end + side, start + side })
            {
                vertices.Add(Point(point, front, 0.005f));
            }
            Quad(triangles, vertices.Count - 4);
        }

        private static Mesh SaveMesh(
            string name,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector2> uv
        )
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            if (uv != null)
            {
                mesh.SetUVs(0, uv);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        private static void CreatePart(
            Transform parent,
            string name,
            Mesh mesh,
            Material material,
            Vector3 offset
        )
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }
    }
}
