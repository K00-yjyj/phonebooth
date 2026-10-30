using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        private const string Models = "Assets/_Project/Art/Models/CoreMissions";
        private static Material _olive,
            _rust,
            _redPaint,
            _yellowPaint,
            _ivory,
            _rubber,
            _ceramic;
        private static Mesh _beveledBox,
            _ring;

        private static void PrepareGeometry()
        {
            _workLamp = null;
            System.IO.Directory.CreateDirectory(Models);
            AssetDatabase.Refresh();
            _olive = Weathered("Worn olive enamel", new Color(.53f, .64f, .43f));
            _rust = Weathered("Weathered steel", new Color(.90f, .87f, .79f));
            _redPaint = Weathered("Valve red paint", new Color(1.2f, .13f, .075f));
            _yellowPaint = Weathered("Pipe ochre paint", new Color(1.4f, .98f, .24f));
            _steel = Weathered("Worn brass", new Color(1.2f, .96f, .54f));
            _ivory = Mat("Dial ivory", new Color(.72f, .68f, .54f));
            _rubber = Mat("Control rubber", new Color(.022f, .027f, .024f));
            _ceramic = Mat("Fuse ceramic", new Color(.64f, .58f, .44f));
            _beveledBox = SaveMesh("Beveled unit box", BeveledBox());
            _ring = SaveMesh("Unit torus", Torus());
        }

        private static Material Weathered(string name, Color color)
        {
            const string Source =
                "Assets/ThirdParty/MODULAR_HORROR_ASSET/Textures/Other_TExtures/metal-rusty/MetalRusty.mat";
            string path = Materials + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Source));
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(Source));
            material.name = name;
            material.SetColor("_BaseColor", color);
            material.SetTextureScale("_BaseMap", new Vector2(.65f, .65f));
            material.SetTextureScale("_BumpMap", new Vector2(.65f, .65f));
            material.SetFloat("_BumpScale", .45f);
            material.SetFloat("_Metallic", .55f);
            material.SetFloat("_Smoothness", .27f);
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = Models + "/" + name + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // Explicit setters invalidate Unity's cached graphics buffers as well as the asset data.
            saved.Clear();
            saved.indexFormat = mesh.indexFormat;
            saved.vertices = mesh.vertices;
            saved.normals = mesh.normals;
            saved.tangents = mesh.tangents;
            saved.uv = mesh.uv;
            saved.subMeshCount = mesh.subMeshCount;
            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                saved.SetTriangles(mesh.GetTriangles(subMesh), subMesh);
            }
            saved.bounds = mesh.bounds;
            EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(mesh);
            return saved;
        }

        private static void BakeStaticGeometry(string prefabName)
        {
            var movable = new[]
            {
                "Pressure wheel pivot",
                "Pressure gauge needle",
                "Repair progress",
                "Starter progress",
                "Status lamp",
                "Valve status lens",
                "Access lamp lens",
                "Starter switch",
                "Inserted module 1",
                "Inserted module 2",
                "Inserted module 3",
                "Inserted module 4",
            };
            var protectedRoots = _root
                .GetComponentsInChildren<Transform>(true)
                .Where(t =>
                    movable.Contains(t.name)
                    || t.name.StartsWith("Feedback moving", StringComparison.Ordinal)
                    || t.name.StartsWith("Feedback housing", StringComparison.Ordinal)
                )
                .ToArray();
            var filters = _root
                .GetComponentsInChildren<MeshFilter>(true)
                .Where(f =>
                    f.GetComponentInParent<TMP_Text>() == null
                    && f.GetComponent<MeshRenderer>() is { enabled: true }
                    && !protectedRoots.Any(t => f.transform.IsChildOf(t))
                )
                .ToArray();
            var batches = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in filters)
            {
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!batches.TryGetValue(materials[i], out var batch))
                    {
                        batch = new List<CombineInstance>();
                        batches.Add(materials[i], batch);
                    }
                    batch.Add(
                        new CombineInstance
                        {
                            mesh = filter.sharedMesh,
                            subMeshIndex = i,
                            transform =
                                _root.worldToLocalMatrix * filter.transform.localToWorldMatrix,
                        }
                    );
                }
            }
            foreach (var batch in batches)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(batch.Value.ToArray());
                var go = new GameObject("Baked " + batch.Key.name);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(
                    prefabName + "-" + batch.Key.name,
                    mesh
                );
                go.AddComponent<MeshRenderer>().sharedMaterial = batch.Key;
            }
            foreach (var filter in filters)
            {
                UnityEngine.Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
                UnityEngine.Object.DestroyImmediate(filter);
            }
        }

        private static Mesh BeveledBox(float edge = .44f)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            void Face(params Vector3[] points)
            {
                int first = vertices.Count;
                var normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
                Vector3 center = Vector3.zero;
                foreach (var point in points)
                {
                    center += point;
                }
                if (Vector3.Dot(normal, center) < 0)
                {
                    Array.Reverse(points);
                }
                for (int i = 0; i < points.Length; i++)
                {
                    vertices.Add(points[i]);
                    uv.Add(new Vector2(i == 1 || i == 2 ? 1 : 0, i >= 2 ? 1 : 0));
                }
                for (int i = 1; i < points.Length - 1; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + i);
                    triangles.Add(first + i + 1);
                }
            }
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            foreach (float sign in new[] { -1f, 1f })
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    var n = axes[axis] * sign * .5f;
                    var u = axes[(axis + 1) % 3] * edge;
                    var v = axes[(axis + 2) % 3] * edge;
                    Face(n - u - v, n + u - v, n + u + v, n - u + v);
                }
            }
            for (int axis = 0; axis < 3; axis++)
            {
                var a = axes[(axis + 1) % 3];
                var b = axes[(axis + 2) % 3];
                var span = axes[axis] * edge;
                foreach (float x in new[] { -1f, 1f })
                {
                    foreach (float y in new[] { -1f, 1f })
                    {
                        var p = a * x * .5f + b * y * edge;
                        var q = a * x * edge + b * y * .5f;
                        Face(p - span, p + span, q + span, q - span);
                    }
                }
            }
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float y in new[] { -1f, 1f })
                {
                    foreach (float z in new[] { -1f, 1f })
                    {
                        Face(
                            V(x * .5f, y * edge, z * edge),
                            V(x * edge, y * .5f, z * edge),
                            V(x * edge, y * edge, z * .5f)
                        );
                    }
                }
            }
            var mesh = new Mesh
            {
                vertices = vertices.ToArray(),
                triangles = triangles.ToArray(),
                uv = uv.ToArray(),
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Mesh Torus()
        {
            const int Segments = 40;
            const int Sides = 8;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2 / Segments;
                for (int j = 0; j <= Sides; j++)
                {
                    float b = j * Mathf.PI * 2 / Sides;
                    float radius = .45f + .05f * Mathf.Cos(b);
                    vertices.Add(
                        V(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, .05f * Mathf.Sin(b))
                    );
                    uv.Add(new Vector2(i / (float)Segments, j / (float)Sides));
                    if (i == Segments || j == Sides)
                    {
                        continue;
                    }
                    int n = i * (Sides + 1) + j;
                    triangles.AddRange(
                        new[] { n, n + Sides + 1, n + 1, n + 1, n + Sides + 1, n + Sides + 2 }
                    );
                }
            }
            var mesh = new Mesh
            {
                vertices = vertices.ToArray(),
                triangles = triangles.ToArray(),
                uv = uv.ToArray(),
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Transform Assembly(string name, Vector3 position, Action build)
        {
            var parent = _root;
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            _root = group;
            build();
            _root = parent;
            return group;
        }

        private static void Ring(string name, Vector3 p, float diameter, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = p;
            go.transform.localScale = Vector3.one * diameter;
            go.AddComponent<MeshFilter>().sharedMesh = _ring;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject Rod(
            string name,
            Vector3 a,
            Vector3 b,
            float width,
            Material material
        )
        {
            var rod = Shape(
                name,
                PrimitiveType.Cylinder,
                (a + b) / 2,
                V(width, Vector3.Distance(a, b) / 2, width),
                material
            );
            rod.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            return rod;
        }

        private static void Screw(Vector3 p)
        {
            Disk("Captive screw", p, .025f, .012f, _steel);
            Box("Screw slot", p + V(0, 0, .008f), V(.015f, .003f, .003f), _rubber);
        }

        private static void Corners(Vector3 center, float width, float height)
        {
            foreach (float x in new[] { -.5f, .5f })
            {
                foreach (float y in new[] { -.5f, .5f })
                {
                    Screw(center + V(x * width, y * height, 0));
                }
            }
        }

        private static void Vents(Vector3 p, int count, float width)
        {
            for (int i = 0; i < count; i++)
            {
                Box("Vent slot", p + V(0, -.032f * i, 0), V(width, .012f, .008f), _rubber);
            }
        }

        private static void Conduit(float x, float top, float bottom, float z)
        {
            Rod("Wall conduit", V(x, bottom, z), V(x, top, z), .045f, _rust);
            foreach (float y in new[] { bottom + .13f, top - .13f })
            {
                Box("Conduit clamp", V(x, y, z), V(.10f, .045f, .06f), _olive);
                Screw(V(x + .038f, y, z + .04f));
            }
        }

        private static void WorkLight(Vector3 p)
        {
            Box("Inspection lamp bracket", p + V(0, .035f, -.055f), V(.18f, .05f, .13f), _olive);
            var warm =
                _workLamp != null
                    ? _workLamp
                    : Mat("Warm work lamp", new Color(.8f, .38f, .08f), .7f);
            Disk("Inspection lamp glass", p, .105f, .06f, warm);
            Ring("Lamp guard rim", p + V(0, 0, .04f), .13f, _steel);
            for (int i = -1; i <= 1; i++)
            {
                Rod(
                    "Lamp guard",
                    p + V(i * .032f, -.055f, .046f),
                    p + V(i * .032f, .055f, .046f),
                    .008f,
                    _steel
                );
            }
            InspectionLight(p + V(0, -.08f, .24f), .015f);
        }

        private static void InspectionLight(Vector3 position, float intensity)
        {
            var go = new GameObject("Local inspection light");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .67f, .32f);
            light.intensity = intensity;
            light.range = 1.4f;
            light.shadows = LightShadows.None;
        }

        private static void RepairCore()
        {
            Box("Cabinet shell", V(0, 1.34f, .20f), V(.96f, 1.16f, .24f), _olive);
            Box("Open maintenance recess", V(0, 1.34f, .335f), V(.82f, .99f, .032f), _rubber);
            Box("Internal mounting plate", V(0, 1.34f, .36f), V(.74f, .91f, .018f), _rust);
            Corners(V(0, 1.34f, .38f), .69f, .84f);
            WorkLight(V(.19f, 1.78f, .45f));
            Disk("Status lamp bezel", V(.34f, 1.81f, .40f), .09f, .035f, _steel);
            Disk("Status lamp", V(.34f, 1.81f, .43f), .055f, .025f, _amber);
            Box("Repair progress glass", V(-.23f, 1.81f, .415f), V(.35f, .09f, .025f), _rubber);
            for (int i = 0; i < 3; i++)
            {
                float x = .25f - i * .24f;
                Box("Fuse holder", V(x, 1.37f, .405f), V(.17f, .47f, .06f), _rubber);
                Rod("Ceramic fuse", V(x, 1.22f, .47f), V(x, 1.52f, .47f), .095f, _ceramic);
                foreach (float y in new[] { 1.19f, 1.55f })
                {
                    Rod("Fuse contact", V(x, y - .035f, .47f), V(x, y + .035f, .47f), .12f, _steel);
                    Screw(V(x, y, .54f));
                }
                Label(
                    i == 1 ? "20A" : "16A",
                    V(x, 1.38f, .525f),
                    .22f,
                    new Color(.12f, .10f, .08f),
                    .12f
                );
                var insulation = i switch
                {
                    0 => _rubber,
                    1 => _redPaint,
                    _ => _yellowPaint,
                };
                Cable(
                    "Fuse service cable",
                    V(x, 1.14f, .47f),
                    V(-.32f, .99f + i * .045f, .43f),
                    insulation,
                    .10f,
                    .025f
                );
            }
            Box("Terminal rail", V(-.32f, 1.4f, .43f), V(.075f, .37f, .07f), _ceramic);
            for (int i = 0; i < 5; i++)
            {
                Screw(V(-.32f, 1.27f + i * .063f, .48f));
            }
            var door = Assembly(
                "Open hinged service door",
                V(.46f, 1.34f, .32f),
                () =>
                {
                    Box("Door folded rim", V(.40f, 0, 0), V(.83f, 1.09f, .055f), _rust);
                    Box("Door enamel face", V(.40f, 0, .034f), V(.75f, 1.01f, .02f), _olive);
                    Corners(V(.4f, 0, .05f), .67f, .92f);
                    Vents(V(.40f, -.32f, .05f), 4, .33f);
                    Rod("Door latch", V(.73f, -.08f, .09f), V(.73f, .08f, .09f), .035f, _rust);
                    Rod(
                        "Warning triangle",
                        V(.40f, .23f, .052f),
                        V(.24f, -.05f, .052f),
                        .012f,
                        _yellowPaint
                    );
                    Rod(
                        "Warning triangle",
                        V(.24f, -.05f, .052f),
                        V(.56f, -.05f, .052f),
                        .012f,
                        _yellowPaint
                    );
                    Rod(
                        "Warning triangle",
                        V(.56f, -.05f, .052f),
                        V(.40f, .23f, .052f),
                        .012f,
                        _yellowPaint
                    );
                    Rod(
                        "Voltage flash",
                        V(.37f, .14f, .058f),
                        V(.44f, .065f, .058f),
                        .025f,
                        _yellowPaint
                    );
                    Rod(
                        "Voltage flash",
                        V(.44f, .065f, .058f),
                        V(.37f, -.005f, .058f),
                        .025f,
                        _yellowPaint
                    );
                    var collider = new GameObject(
                        "Service door collision"
                    ).AddComponent<BoxCollider>();
                    collider.transform.SetParent(_root, false);
                    collider.center = V(.40f, 0, 0);
                    collider.size = V(.83f, 1.09f, .055f);
                }
            );
            door.localRotation = Quaternion.Euler(0, -52f, 0);
            foreach (float y in new[] { 1f, 1.67f })
            {
                Rod("Door hinge", V(.47f, y - .07f, .31f), V(.47f, y + .07f, .31f), .045f, _steel);
            }
            Conduit(.19f, .79f, .14f, .15f);
            Conduit(-.20f, 2.45f, 1.92f, .15f);
        }

        private static void ValveCore()
        {
            Rod("Main pipe", V(0, .02f, .16f), V(0, 2.65f, .16f), .23f, _yellowPaint);
            foreach (float y in new[] { .79f, 1.57f })
            {
                Rod(
                    "Bolted pipe flange",
                    V(0, y - .035f, .16f),
                    V(0, y + .035f, .16f),
                    .39f,
                    _yellowPaint
                );
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    Rod(
                        "Flange bolt",
                        V(Mathf.Cos(a) * .16f, y - .06f, .16f + Mathf.Sin(a) * .16f),
                        V(Mathf.Cos(a) * .16f, y + .06f, .16f + Mathf.Sin(a) * .16f),
                        .025f,
                        _steel
                    );
                }
            }
            Rod("Valve stem", V(0, 1.18f, .19f), V(0, 1.18f, .63f), .13f, _steel);
            Assembly(
                "Pressure wheel pivot",
                V(0, 1.18f, .65f),
                () =>
                {
                    Ring("Red cast handwheel", Vector3.zero, .49f, _redPaint);
                    Disk("Handwheel hub", Vector3.zero, .11f, .07f, _redPaint);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i * 120 + 30) * Mathf.Deg2Rad;
                        Rod(
                            "Handwheel spoke",
                            V(0, 0, 0),
                            V(Mathf.Cos(a) * .22f, Mathf.Sin(a) * .22f, 0),
                            .035f,
                            _redPaint
                        );
                    }
                    Screw(V(0, 0, .055f));
                }
            );
            Rod("Gauge feed pipe", V(0, 1.7f, .16f), V(.41f, 1.7f, .16f), .055f, _steel);
            Rod("Gauge feed riser", V(.41f, 1.7f, .16f), V(.41f, 1.89f, .34f), .055f, _steel);
            Assembly(
                "Analog pressure gauge",
                V(.41f, 1.98f, .38f),
                () =>
                {
                    Disk("Gauge casing", Vector3.zero, .51f, .12f, _rust);
                    Disk("Ivory pressure dial", V(0, 0, .065f), .455f, .012f, _ivory);
                    Ring("Gauge bezel", V(0, 0, .082f), .52f, _steel);
                    for (int i = 0; i <= 20; i++)
                    {
                        float angle = Mathf.Lerp(-135f, 135f, i / 20f);
                        float a = angle * Mathf.Deg2Rad;
                        float radius = i % 5 == 0 ? .18f : .19f;
                        var tick = Box(
                            "Pressure dial tick",
                            V(-Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, .08f),
                            V(.006f, i % 5 == 0 ? .033f : .015f, .005f),
                            _rubber
                        );
                        tick.transform.localEulerAngles = V(0, 0, angle);
                        if (i % 5 == 0)
                        {
                            Label(
                                (i * 5).ToString(),
                                V(-Mathf.Sin(a) * .137f, Mathf.Cos(a) * .137f, .083f),
                                .23f,
                                Color.black,
                                .09f
                            );
                        }
                    }
                    Label("bar", V(0, -.12f, .084f), .19f, Color.black, .12f);
                    Assembly(
                        "Pressure gauge needle",
                        V(0, 0, .092f),
                        () =>
                        {
                            Box("Pressure needle", V(0, .077f, 0), V(.012f, .18f, .006f), _rubber);
                            Disk("Pressure needle pin", V(0, 0, .007f), .034f, .014f, _steel);
                        }
                    );
                }
            );
            Rod("Bleed line", V(0, .94f, .16f), V(.58f, .94f, .16f), .075f, _steel);
            Rod("Bleed riser", V(.48f, .94f, .16f), V(.48f, 1.15f, .31f), .075f, _steel);
            Disk("Bleed valve hub", V(.48f, 1.14f, .34f), .11f, .07f, _steel);
            Box("Pressure release lever", V(.61f, 1.14f, .40f), V(.31f, .055f, .055f), _redPaint);
            Screw(V(.48f, 1.14f, .44f));
            Box("Confirm enclosure", V(-.55f, 1.38f, .24f), V(.37f, .62f, .19f), _olive);
            Corners(V(-.55f, 1.38f, .35f), .28f, .52f);
            Disk("Confirm bezel", V(-.55f, 1.27f, .365f), .18f, .055f, _steel);
            Disk("Confirm button", V(-.55f, 1.27f, .41f), .115f, .045f, _amber);
            Rod("Button guard", V(-.66f, 1.17f, .44f), V(-.66f, 1.38f, .44f), .016f, _steel);
            Rod("Button guard", V(-.44f, 1.17f, .44f), V(-.44f, 1.38f, .44f), .016f, _steel);
            Disk("Valve status bezel", V(-.55f, 1.59f, .35f), .08f, .035f, _steel);
            Disk("Valve status lens", V(-.55f, 1.59f, .38f), .047f, .025f, _green);
            Box("Current pressure screen", V(-.55f, 1.46f, .35f), V(.25f, .10f, .026f), _rubber);
            Label("42", V(-.55f, 1.46f, .37f), .45f, new Color(1f, .60f, .20f), .23f);
            Rod("Control conduit", V(-.55f, 1.73f, .21f), V(-.55f, 2.5f, .21f), .04f, _rust);
            foreach (float y in new[] { .40f, 2.4f })
            {
                Box("Pipe wall bracket", V(0, y, .08f), V(.48f, .09f, .15f), _olive);
                Screw(V(.2f, y, .17f));
                Screw(V(-.2f, y, .17f));
            }
        }

        private static void KeypadCore()
        {
            Box("Compact access enclosure", V(0, 1.38f, .20f), V(.55f, .88f, .20f), _olive);
            Box("Access terminal rim", V(0, 1.38f, .312f), V(.48f, .81f, .025f), _rust);
            Box("Inset keypad face", V(0, 1.38f, .332f), V(.43f, .76f, .02f), _olive);
            Box("Weather hood", V(0, 1.84f, .28f), V(.62f, .045f, .37f), _rust);
            Box("Hood left return", V(.29f, 1.76f, .28f), V(.035f, .17f, .36f), _olive);
            Box("Hood right return", V(-.29f, 1.76f, .28f), V(.035f, .17f, .36f), _olive);
            Corners(V(0, 1.38f, .354f), .40f, .72f);
            Box("Display bezel", V(-.015f, 1.65f, .35f), V(.37f, .15f, .035f), _steel);
            Box("Readout glass", V(-.015f, 1.65f, .374f), V(.33f, .115f, .02f), _rubber);
            Label("12__", V(-.015f, 1.65f, .391f), .61f, new Color(1f, .56f, .15f), .32f);
            Disk("Access lamp bezel", V(.205f, 1.70f, .35f), .06f, .025f, _steel);
            Disk("Access lamp lens", V(.205f, 1.70f, .375f), .037f, .02f, _green);
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                var p = V((1 - i % 3) * .13f, 1.46f - i / 3 * .135f, .35f);
                Box("Key socket", p, V(.119f, .119f, .018f), _steel);
                Box(
                    "Tactile rubber key " + keys[i],
                    p + V(0, 0, .023f),
                    V(.105f, .105f, .032f),
                    _rubber
                );
                Label(
                    keys[i],
                    p + V(0, 0, .042f),
                    i == 11 ? .32f : .46f,
                    new Color(.84f, .82f, .70f),
                    .10f
                );
            }
            Conduit(.38f, 2.45f, .30f, .13f);
            Box("Access junction box", V(.38f, .67f, .16f), V(.16f, .24f, .15f), _olive);
            Corners(V(.38f, .67f, .244f), .11f, .17f);
            Rod("Terminal conduit link", V(.38f, 1.02f, .13f), V(.18f, 1.02f, .13f), .04f, _rust);
            InspectionLight(V(0, 1.78f, .51f), .01f);
        }

        private static void GeneratorCore()
        {
            foreach (float z in new[] { .13f, .88f })
            {
                Box("Generator skid", V(0, .10f, z), V(2.18f, .14f, .14f), _rust);
            }
            foreach (float x in new[] { -.91f, .91f })
            {
                Box("Skid crossmember", V(x, .16f, .5f), V(.13f, .12f, .85f), _olive);
                Rod("Protective frame upright", V(x, .23f, .22f), V(x, 1.43f, .22f), .055f, _rust);
            }
            Rod("Protective frame top", V(-.91f, 1.43f, .22f), V(.91f, 1.43f, .22f), .055f, _rust);
            Rod("Alternator housing", V(-.45f, .95f, .49f), V(.38f, .95f, .49f), .58f, _olive);
            for (int i = 0; i < 15; i++)
            {
                Rod(
                    "Cooling fin",
                    V(-.40f + i * .048f, .95f, .49f),
                    V(-.385f + i * .048f, .95f, .49f),
                    .635f,
                    _rust
                );
            }
            Rod("Drive coupling", V(-.50f, .95f, .49f), V(-.68f, .95f, .49f), .30f, _rubber);
            Box("Motor block", V(-.67f, .94f, .48f), V(.45f, .65f, .63f), _olive);
            Box("Motor side recess", V(-.67f, .94f, .808f), V(.36f, .48f, .018f), _rubber);
            for (int i = 0; i < 7; i++)
            {
                Box(
                    "Motor cooling grille",
                    V(-.67f, .75f + i * .06f, .826f),
                    V(.33f, .025f, .018f),
                    _rust
                );
            }
            Box("Control enclosure", V(.69f, 1.19f, .54f), V(.44f, .57f, .31f), _olive);
            Corners(V(.69f, 1.19f, .705f), .34f, .47f);
            Box("Starter progress glass", V(.69f, 1.36f, .713f), V(.29f, .07f, .02f), _rubber);
            Box("Generator readout", V(.69f, 1.08f, .713f), V(.30f, .09f, .02f), _rubber);
            Label("0 / 4", V(.69f, 1.08f, .731f), .38f, new Color(1f, .58f, .17f), .29f);
            Disk("Starter bezel", V(.69f, 1.23f, .725f), .15f, .045f, _steel);
            Disk("Starter switch", V(.69f, 1.23f, .76f), .10f, .035f, _green);
            Vents(V(.69f, .99f, .713f), 2, .18f);
            Rod("Exhaust riser", V(-.72f, 1.25f, .38f), V(-.72f, 1.66f, .38f), .105f, _rust);
            Rod("Exhaust outlet", V(-.72f, 1.66f, .38f), V(-.87f, 1.72f, .38f), .105f, _rust);
            Disk("Exhaust darkness", V(-.87f, 1.72f, .386f), .08f, .008f, _rubber);
            Box("Module service rack", V(0, .42f, .79f), V(1.85f, .43f, .32f), _olive);
            for (int i = 0; i < 4; i++)
            {
                float x = .66f - i * .44f;
                Box("Part socket surround", V(x, .41f, .963f), V(.38f, .32f, .025f), _steel);
                Box("Empty service socket", V(x, .41f, .986f), V(.325f, .27f, .024f), _rubber);
                Box("Socket back", V(x, .41f, .993f), V(.25f, .19f, .012f), _dark);
                Label(
                    (i + 1).ToString(),
                    V(x, .625f, .97f),
                    .28f,
                    new Color(.8f, .76f, .61f),
                    .12f
                );
                Assembly(
                    "Inserted module " + (i + 1),
                    V(x, .41f, 1.025f),
                    () =>
                    {
                        Box("Fuse cartridge", Vector3.zero, V(.26f, .22f, .09f), _rust);
                        Box("Ceramic module face", V(0, 0, .052f), V(.18f, .13f, .015f), _ceramic);
                        Box(
                            "Module ID band",
                            V(0, .035f, .064f),
                            V(.13f, .018f, .008f),
                            _yellowPaint
                        );
                        Rod(
                            "Module pull handle",
                            V(-.10f, .08f, .09f),
                            V(.10f, .08f, .09f),
                            .018f,
                            _steel
                        );
                        Rod(
                            "Module pull handle",
                            V(-.10f, .02f, .05f),
                            V(-.10f, .08f, .09f),
                            .018f,
                            _steel
                        );
                        Rod(
                            "Module pull handle",
                            V(.10f, .02f, .05f),
                            V(.10f, .08f, .09f),
                            .018f,
                            _steel
                        );
                        Corners(V(0, 0, .065f), .20f, .15f);
                    }
                );
            }
            Cable(
                "Generator power cable",
                V(.76f, .9f, .54f),
                V(.26f, .58f, .68f),
                _rubber,
                .20f,
                .035f
            );
            Cable("Starter loom", V(.58f, .9f, .58f), V(.06f, .59f, .72f), _rubber, .16f, .027f);
        }
    }
}
