using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        private const string ReferenceTextures = "Assets/_Project/Art/Textures/DeviceFeedback";
        private static Material _socketSteel;

        private static void PrepareReferenceSurfaces()
        {
            Directory.CreateDirectory(ReferenceTextures);
            AssetDatabase.Refresh();
            _olive = ReferenceSurface(
                "Feedback olive enamel",
                new Color(.20f, .225f, .125f),
                .08f,
                .25f,
                .16f
            );
            _rust = ReferenceSurface(
                "Feedback rust steel",
                new Color(.20f, .215f, .205f),
                .72f,
                .40f,
                .05f
            );
            _steel = ReferenceSurface(
                "Feedback worn brass",
                new Color(.48f, .36f, .19f),
                .64f,
                .35f,
                .12f
            );
            _junction = ReferenceSurface(
                "Feedback grey painted steel",
                new Color(.52f, .54f, .49f),
                .16f,
                .29f,
                .13f
            );
            _pedestal = ReferenceSurface(
                "Feedback pedestal rust",
                new Color(.30f, .22f, .13f),
                .36f,
                .24f,
                .35f
            );
            _redPaint = ReferenceSurface(
                "Feedback red paint",
                new Color(.42f, .065f, .026f),
                .12f,
                .31f,
                .09f
            );
            _yellowPaint = ReferenceSurface(
                "Feedback ochre paint",
                new Color(.48f, .33f, .085f),
                .36f,
                .33f,
                .12f
            );
            _ceramic = ReferenceSurface(
                "Feedback fuse ceramic",
                new Color(.72f, .70f, .59f),
                .02f,
                .35f,
                .035f
            );
            _socketSteel = ReferenceSurface(
                "Feedback socket steel",
                new Color(.38f, .45f, .41f),
                .64f,
                .39f,
                .035f
            );
            _ivory = Mat("Feedback dial ivory", new Color(.38f, .35f, .27f));
            _ivory.SetFloat("_Metallic", 0f);
            _ivory.SetFloat("_Smoothness", .18f);
            _rubber = Mat("Feedback control rubber", new Color(.033f, .037f, .032f));
            _rubber.SetFloat("_Metallic", .02f);
            _rubber.SetFloat("_Smoothness", .25f);
            _copper = Mat("Exposed copper", new Color(.48f, .20f, .075f));
            _copper.SetTexture("_BaseMap", null);
            _copper.SetTexture("_BumpMap", null);
            _copper.SetTexture("_MetallicGlossMap", null);
            _copper.DisableKeyword("_NORMALMAP");
            _copper.SetFloat("_Metallic", .55f);
            _copper.SetFloat("_Smoothness", .25f);
            _copper.SetFloat("_SpecularHighlights", 1f);
            _copper.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }

        // Bake separate colour and response maps: a roughness map is not a painted-metal albedo.
        private static Material ReferenceSurface(
            string name,
            Color paint,
            float metallic,
            float smoothness,
            float wear
        )
        {
            const int Size = 1024;
            var albedo = new Color32[Size * Size];
            var response = new Color32[Size * Size];
            var normal = new Color32[Size * Size];
            var heights = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)(Size - 1);
                    float v = y / (float)(Size - 1);
                    float broad = Mathf.PerlinNoise(u * 13f + 31.7f, v * 13f + 7.1f);
                    float fine = Mathf.PerlinNoise(u * 117f + 9.3f, v * 117f + 52.7f);
                    float grain = Mathf.PerlinNoise(u * 301f, v * 301f + 19.1f);
                    float edge = Mathf.Min(u, 1f - u, v, 1f - v);
                    float edgeWear = Mathf.Clamp01((.026f - edge) * 43f) * (.35f + fine);
                    float chip = Mathf.Clamp01(
                        Mathf.Clamp01((broad - .57f) * 6f)
                            * Mathf.Clamp01((fine - .48f) * 8f)
                            * wear
                            * 4f
                            + edgeWear * .65f
                    );
                    float speck = Mathf.Clamp01((grain - .73f) * 12f) * wear * .7f;
                    chip = Mathf.Clamp01(chip + speck);
                    Color rust = Color.Lerp(
                        new Color(.18f, .095f, .035f),
                        new Color(.42f, .255f, .105f),
                        fine
                    );
                    Color baseColor = paint * (.90f + broad * .12f + grain * .05f);
                    Color color = Color.Lerp(baseColor, rust, chip);
                    color.a = 1f;
                    int index = y * Size + x;
                    albedo[index] = color;
                    response[index] = new Color(
                        Mathf.Lerp(metallic, .18f, chip),
                        0,
                        0,
                        Mathf.Lerp(smoothness, .15f, chip)
                    );
                    heights[index] = fine * .16f + grain * .05f - chip * .22f;
                }
            }
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx =
                        heights[y * Size + Mathf.Min(x + 1, Size - 1)]
                        - heights[y * Size + Mathf.Max(x - 1, 0)];
                    float dy =
                        heights[Mathf.Min(y + 1, Size - 1) * Size + x]
                        - heights[Mathf.Max(y - 1, 0) * Size + x];
                    var n = new Vector3(-dx * 2f, -dy * 2f, 1f).normalized;
                    normal[y * Size + x] = new Color(
                        n.x * .5f + .5f,
                        n.y * .5f + .5f,
                        n.z * .5f + .5f,
                        1f
                    );
                }
            }
            var material = Mat(name, new Color(.52f, .52f, .52f, 1f));
            material.shaderKeywords = Array.Empty<string>();
            material.SetTexture(
                "_BaseMap",
                SaveReferenceTexture(name + " Albedo", albedo, Size, false, true)
            );
            material.SetTexture(
                "_MetallicGlossMap",
                SaveReferenceTexture(name + " Metal Smooth", response, Size, false, false)
            );
            material.SetTexture(
                "_BumpMap",
                SaveReferenceTexture(name + " Normal", normal, Size, true, false)
            );
            material.SetTexture("_OcclusionMap", null);
            material.SetTexture("_ParallaxMap", null);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_BumpScale", .45f);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureScale("_BumpMap", Vector2.one);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_NORMALMAP");
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D SaveReferenceTexture(
            string name,
            Color32[] pixels,
            int size,
            bool normal,
            bool srgb
        )
        {
            string path = ReferenceTextures + "/" + name + ".png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void ReferenceFrame(
            string name,
            Vector3 p,
            Vector2 size,
            float thickness,
            Material material
        )
        {
            Box(
                name + " top",
                p + V(0, size.y * .5f, 0),
                V(size.x + thickness, thickness, .025f),
                material
            );
            Box(
                name + " bottom",
                p - V(0, size.y * .5f, 0),
                V(size.x + thickness, thickness, .025f),
                material
            );
            Box(name + " left", p + V(size.x * .5f, 0, 0), V(thickness, size.y, .025f), material);
            Box(name + " right", p - V(size.x * .5f, 0, 0), V(thickness, size.y, .025f), material);
        }

        private static void Junction(Vector3 p, Vector2 size)
        {
            Box("Junction folded steel case", p, V(size.x, size.y, .13f), _rust);
            Box(
                "Junction painted door",
                p + V(0, 0, .075f),
                V(size.x - .025f, size.y - .025f, .035f),
                _junction
            );
            ReferenceFrame(
                "Door seam",
                p + V(0, 0, .096f),
                size - Vector2.one * .07f,
                .005f,
                _rust
            );
            Corners(p + V(0, 0, .102f), size.x - .06f, size.y - .06f);
            foreach (float y in new[] { -.25f, .25f })
            {
                Rod(
                    "Door hinge",
                    p + V(size.x * .5f - .025f, y * size.y - .025f, .105f),
                    p + V(size.x * .5f - .025f, y * size.y + .025f, .105f),
                    .018f,
                    _rust
                );
            }
            Box(
                "Door latch",
                p + V(-size.x * .5f + .048f, -.04f, .112f),
                V(.031f, .036f, .017f),
                _rust
            );
        }

        private static void ReferencePipe(
            Vector3 start,
            Vector3 end,
            float diameter,
            Material material
        )
        {
            Rod("Service pipe", start, end, diameter, material);
            var direction = (end - start).normalized;
            foreach (float fraction in new[] { .12f, .88f })
            {
                Vector3 center = Vector3.Lerp(start, end, fraction);
                Rod(
                    "Pipe union",
                    center - direction * .022f,
                    center + direction * .022f,
                    diameter * 1.28f,
                    _steel
                );
                Screw(center + V(diameter * .58f, 0, diameter * .5f));
            }
        }

        private static void ReferenceServices(string kind)
        {
            Box("Rusted equipment pedestal", V(0, .30f, .12f), V(.40f, .58f, .26f), _pedestal);
            Box("Pedestal foot", V(0, .035f, .13f), V(.51f, .07f, .37f), _pedestal);
            Vents(V(0, .38f, .259f), 4, .23f);
            for (int side = -1; side <= 1; side += 2)
            {
                int count = side == 1 ? 3 : 2;
                float x = kind switch
                {
                    "keypad" => .45f,
                    "switchboard" => .80f,
                    _ => .62f,
                };
                for (int i = 0; i < count; i++)
                {
                    ReferencePipe(
                        V(side * (x + i * .058f), .14f, .075f),
                        V(side * (x + i * .058f), 2.72f - i * .028f, .075f),
                        .042f,
                        _rust
                    );
                }
                if (kind == "switchboard")
                {
                    if (side == 1)
                    {
                        Junction(V(.91f, 1.77f, .16f), new Vector2(.31f, .72f));
                    }
                }
                else
                {
                    Junction(V(side * x, .64f, .15f), new Vector2(.30f, .59f));
                }
            }
            ReferencePipe(V(.12f, 2.17f, .08f), V(.12f, 2.88f, .08f), .065f, _steel);
            if (kind == "switchboard")
            {
                ReferencePipe(V(-.81f, 1.13f, .18f), V(-.81f, 2.03f, .18f), .065f, _steel);
                Rod("Return pipe top", V(-.68f, 2.03f, .18f), V(-.81f, 2.03f, .18f), .065f, _steel);
                Rod(
                    "Return pipe bottom",
                    V(-.68f, 1.13f, .18f),
                    V(-.81f, 1.13f, .18f),
                    .065f,
                    _steel
                );
            }
        }
    }
}
