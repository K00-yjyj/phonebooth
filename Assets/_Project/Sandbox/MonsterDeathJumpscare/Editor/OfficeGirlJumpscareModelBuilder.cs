using System.Collections.Generic;
using System.IO;
using FactoryEscape.Player;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // OfficeGirl 점프스케어 전용 프리팹을 만든다. 정점 위치·UV·뼈·가중치는 원본 FBX 그대로 두고, 아래 두 단계만 더한다.
    // 1단계 얼굴: 원본 노멀은 같은 위치에서 30도 넘게 갈라진 곳이 1만 7천여 곳이라 Lit 조명에서는 각진 면으로 깨지고,
    //   Unlit은 음영이 없어 평면적이다. 부드럽게 다시 계산한 노멀(.bytes)과 카메라 기준 부드러운 음영 셰이더로 굴곡만 드러낸다.
    // 2단계 머리카락: 머리에서 나오는 Bone 체인 촉수(JumpscareHairTendrils)를 붙인다. IncludeHairTendrils로 따로 끌 수 있다.
    // 원본 FBX·머티리얼은 바꾸지 않는다.
    public static class OfficeGirlJumpscareModelBuilder
    {
        public const string PrefabPath = Folder + "/Monster_OfficeGirl_Jumpscare.prefab";
        private const string Folder = "Assets/_Project/Data/Player/DeathJumpscare/OfficeGirlModel";
        private const string MaterialPath = Folder + "/Monster_OfficeGirl_Jumpscare.mat";
        private const string NormalsPath = Folder + "/Monster_OfficeGirl_Jumpscare_Normals.bytes";
        private const string ShaderName = "FactoryEscape/JumpscareStylizedSkin";
        private const string SourceModel =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Models/Monster_OfficeGirl.fbx";
        private const string Albedo =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Models/Monster_OfficeGirl_Albedo.png";

        private const bool IncludeHairTendrils = true;

        // 같은 위치로 볼 거리(1mm)와 이어서 부드럽게 할 최대 면 각도. 100도면 코·턱 가운데 경계까지 이어진다.
        private const float WeldScale = 1000f;
        private const float CreaseDegrees = 100f;

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder(
                    "Assets/_Project/Data/Player/DeathJumpscare",
                    "OfficeGirlModel"
                );
            }

            var material = BuildMaterial();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                PrefabUtility.UnpackPrefabInstance(
                    instance,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                var body = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var materials = new Material[body.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = material;
                }

                body.sharedMaterials = materials;
                AddSmoothNormals(instance, body);
                if (IncludeHairTendrils)
                {
                    AddHairTendrils(instance, body, material);
                }

                instance.name = "Monster_OfficeGirl_Jumpscare";
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static Material BuildMaterial()
        {
            var shader = Shader.Find(ShaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo));
            material.SetColor("_BaseColor", Color.white);
            // 그림자도 피부색이 남게 밝은 보라 기운으로 두고, 경계를 넓게 풀어 애니풍 얼굴이 무너지지 않게 한다.
            material.SetColor("_ShadowColor", new Color(0.78f, 0.7f, 0.76f));
            material.SetVector("_LightDirView", new Vector4(-0.35f, 0.45f, -0.85f, 0f));
            material.SetFloat("_ShadeSoftness", 0.85f);
            material.SetFloat("_ShadeOffset", 0f);
            material.SetColor("_RimColor", new Color(0.22f, 0.16f, 0.2f));
            material.SetFloat("_RimPower", 4.5f);
            material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AddSmoothNormals(GameObject instance, SkinnedMeshRenderer body)
        {
            var normals = SmoothNormals(body.sharedMesh);
            var bytes = new byte[normals.Length * 6];
            for (int i = 0; i < normals.Length; i++)
            {
                WriteShort(bytes, i * 6, normals[i].x);
                WriteShort(bytes, (i * 6) + 2, normals[i].y);
                WriteShort(bytes, (i * 6) + 4, normals[i].z);
            }

            File.WriteAllBytes(NormalsPath, bytes);
            AssetDatabase.ImportAsset(NormalsPath);
            var component = instance.AddComponent<JumpscareSmoothNormals>();
            var data = new SerializedObject(component);
            data.FindProperty("_renderer").objectReferenceValue = body;
            data.FindProperty("_normals").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<TextAsset>(NormalsPath);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteShort(byte[] bytes, int offset, float value)
        {
            short packed = (short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 32767f);
            bytes[offset] = (byte)(packed & 0xff);
            bytes[offset + 1] = (byte)((packed >> 8) & 0xff);
        }

        // 같은 위치(1mm 이내)를 쓰는 면들의 노멀을 면적 가중으로 모은다. 정점이 원래 붙은 면과 CreaseDegrees 넘게 꺾인 면은 뺀다.
        private static Vector3[] SmoothNormals(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var original = mesh.normals;
            var triangles = mesh.triangles;
            int faceCount = triangles.Length / 3;
            var groupOf = new int[vertices.Length];
            var groups = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * WeldScale);
                if (!groups.TryGetValue(key, out int group))
                {
                    group = groups.Count;
                    groups[key] = group;
                }

                groupOf[i] = group;
            }

            var faceNormals = new Vector3[faceCount];
            var own = new Vector3[vertices.Length];
            var start = new int[groups.Count + 1];
            for (int f = 0; f < faceCount; f++)
            {
                for (int c = 0; c < 3; c++)
                {
                    start[groupOf[triangles[(f * 3) + c]] + 1]++;
                }
            }

            for (int g = 0; g < groups.Count; g++)
            {
                start[g + 1] += start[g];
            }

            var groupFaces = new int[faceCount * 3];
            var filled = new int[groups.Count];
            for (int f = 0; f < faceCount; f++)
            {
                int a = triangles[f * 3];
                int b = triangles[(f * 3) + 1];
                int c = triangles[(f * 3) + 2];
                var cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                faceNormals[f] = cross;
                own[a] += cross;
                own[b] += cross;
                own[c] += cross;
                for (int k = 0; k < 3; k++)
                {
                    int g = groupOf[triangles[(f * 3) + k]];
                    groupFaces[start[g] + filled[g]++] = f;
                }
            }

            float minDot = Mathf.Cos(CreaseDegrees * Mathf.Deg2Rad);
            var result = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var reference = own[i];
                if (reference.sqrMagnitude < 1e-20f)
                {
                    result[i] = original[i];
                    continue;
                }

                reference.Normalize();
                var sum = Vector3.zero;
                int g = groupOf[i];
                for (int k = start[g]; k < start[g + 1]; k++)
                {
                    var face = faceNormals[groupFaces[k]];
                    float length = face.magnitude;
                    if (length > 1e-12f && Vector3.Dot(face / length, reference) >= minDot)
                    {
                        sum += face;
                    }
                }

                result[i] = sum.sqrMagnitude > 1e-20f ? sum.normalized : reference;
            }

            return result;
        }

        // 머리 옆·뒤·아래에서 나와 화면 여섯 곳을 붙잡는 가닥. 모델 +X는 카메라에서 왼쪽에 보인다.
        private static readonly JumpscareHairTendrils.Strand[] _strands =
        {
            Strand(
                new Vector3(0.07f, 0.11f, -0.04f),
                new Vector3(-0.88f, 0.2f, 0.32f),
                new Vector3(-1.5f, 0.4f, 0.14f),
                0f
            ),
            Strand(
                new Vector3(-0.07f, 0.11f, -0.04f),
                new Vector3(0.88f, 0.1f, 0.32f),
                new Vector3(1.5f, 0.25f, 0.14f),
                0.04f
            ),
            Strand(
                new Vector3(0.06f, 0.04f, -0.04f),
                new Vector3(-0.6f, -0.88f, 0.32f),
                new Vector3(-0.95f, -1.5f, 0.14f),
                0.09f
            ),
            Strand(
                new Vector3(-0.06f, 0.04f, -0.04f),
                new Vector3(0.62f, -0.86f, 0.32f),
                new Vector3(1f, -1.5f, 0.14f),
                0.06f
            ),
            Strand(
                new Vector3(0.04f, 0.17f, -0.06f),
                new Vector3(-0.55f, 0.88f, 0.32f),
                new Vector3(-0.85f, 1.5f, 0.14f),
                0.12f
            ),
            Strand(
                new Vector3(-0.04f, 0.17f, -0.06f),
                new Vector3(0.5f, 0.9f, 0.32f),
                new Vector3(0.8f, 1.5f, 0.14f),
                0.15f
            ),
        };

        private static JumpscareHairTendrils.Strand Strand(
            Vector3 root,
            Vector3 grip,
            Vector3 hook,
            float delay
        )
        {
            return new JumpscareHairTendrils.Strand
            {
                Root = root,
                Grip = grip,
                Hook = hook,
                Delay = delay,
            };
        }

        private static void AddHairTendrils(
            GameObject instance,
            SkinnedMeshRenderer body,
            Material material
        )
        {
            var component = instance.AddComponent<JumpscareHairTendrils>();
            var data = new SerializedObject(component);
            data.FindProperty("_material").objectReferenceValue = material;
            data.FindProperty("_uvCenter").vector2Value = HairUv(body);
            var strands = data.FindProperty("_strands");
            strands.arraySize = _strands.Length;
            for (int i = 0; i < _strands.Length; i++)
            {
                var element = strands.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Root").vector3Value = _strands[i].Root;
                element.FindPropertyRelative("Grip").vector3Value = _strands[i].Grip;
                element.FindPropertyRelative("Hook").vector3Value = _strands[i].Hook;
                element.FindPropertyRelative("Delay").floatValue = _strands[i].Delay;
            }

            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // 뒷머리 가닥(Hair_Tail) 정점 중 텍스처가 어두운 쪽(밝기 30번째 백분위) 정점의 UV. 촉수가 원래 머리카락 색으로 보인다.
        // 중앙값을 쓰면 머리카락 하이라이트 쪽이 걸려 살색에 가까운 분홍이 나왔다.
        private static Vector2 HairUv(SkinnedMeshRenderer body)
        {
            var mesh = body.sharedMesh;
            var weights = mesh.boneWeights;
            var uv = mesh.uv;
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(Albedo));
            var samples = new List<KeyValuePair<float, Vector2>>();
            for (int i = 0; i < weights.Length; i += 7)
            {
                var bone = body.bones[weights[i].boneIndex0];
                if (weights[i].weight0 > 0.6f && bone.name.StartsWith("Hair_Tail"))
                {
                    float luma = texture.GetPixelBilinear(uv[i].x, uv[i].y).grayscale;
                    samples.Add(new KeyValuePair<float, Vector2>(luma, uv[i]));
                }
            }

            Object.DestroyImmediate(texture);
            if (samples.Count == 0)
            {
                return new Vector2(0.5f, 0.5f);
            }

            samples.Sort((x, y) => x.Key.CompareTo(y.Key));
            return samples[samples.Count * 3 / 10].Value;
        }
    }
}
