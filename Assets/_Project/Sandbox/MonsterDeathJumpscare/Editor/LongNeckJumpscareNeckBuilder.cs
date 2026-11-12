using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // LongNeck 점프스케어에서 목을 늘이기 위한 가중치를 굽는다(JumpscareNeckReach가 읽는다).
    // 원래 목 정점은 4마디 뼈에 몰려 있어 뼈 사이를 벌리면 찢어진다. 목 뼈에 걸린 가중치만 모아
    // 목 축(NeckLong_01 → 머리 NeckLong_04) 위의 새 뼈 Segments+1개에 위치 비율대로 나눈다. 머리 쪽 끝을 넘는 정점은 머리 뼈로 보낸다.
    // 정점 위치·UV·다른 뼈 가중치와 원본 FBX·실제 괴물 메시는 바꾸지 않는다. 결과는 .bytes 하나다.
    public static class LongNeckJumpscareNeckBuilder
    {
        public const string OutputPath =
            "Assets/_Project/Data/Player/DeathJumpscare/LongNeckModel/Monster_LongNeck_JumpscareNeck.bytes";
        public const string NeckBones = "NeckLong_01,NeckLong_02,NeckLong_03";

        // 얼굴·헬멧 정점은 대부분 NeckLong_04에 묶여 있어 이 뼈가 머리다(spine.005·006은 가중치 0.5 이상인 정점이 없다).
        public const string HeadBone = "NeckLong_04";

        private const string Prefab =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_LongNeck.prefab";
        private const int Version = 1;
        private const int Segments = 12;
        private const int MaxInfluences = 4;

        // 목이 아닌 뼈 가중치가 이 이상이면 목 가운데로 보내지 않는다.
        private const float MixedLimit = 0.2f;

        [MenuItem("Factory Escape/Testing/Build LongNeck Jumpscare Neck")]
        public static void Build()
        {
            var renderer = AssetDatabase
                .LoadAssetAtPath<GameObject>(Prefab)
                .GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = renderer.sharedMesh;
            var bones = renderer.bones;
            var bindposes = mesh.bindposes;
            var neck = new HashSet<int>();
            foreach (var name in NeckBones.Split(','))
            {
                neck.Add(System.Array.FindIndex(bones, bone => bone.name == name));
            }

            int baseIndex = System.Array.FindIndex(bones, bone => bone.name == "NeckLong_01");
            int headIndex = System.Array.FindIndex(bones, bone => bone.name == HeadBone);
            var baseBind = bindposes[baseIndex].inverse;
            var headBind = bindposes[headIndex].inverse;
            Vector3 basePoint = baseBind.GetColumn(3);
            Vector3 headPoint = headBind.GetColumn(3);
            var neckRotation = baseBind.rotation;

            var allBindposes = new Matrix4x4[bones.Length + Segments + 1];
            System.Array.Copy(bindposes, allBindposes, bones.Length);
            for (int j = 0; j <= Segments; j++)
            {
                var point = Vector3.Lerp(basePoint, headPoint, j / (float)Segments);
                allBindposes[bones.Length + j] = Matrix4x4
                    .TRS(point, neckRotation, Vector3.one)
                    .inverse;
            }

            var vertices = mesh.vertices;
            var perVertex = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var span = headPoint - basePoint;
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Version);
            writer.Write(mesh.vertexCount);
            writer.Write(bones.Length);
            writer.Write(Segments);
            Write(writer, basePoint);
            Write(writer, headPoint);
            writer.Write(neckRotation.x);
            writer.Write(neckRotation.y);
            writer.Write(neckRotation.z);
            writer.Write(neckRotation.w);
            writer.Write(allBindposes.Length);
            foreach (var matrix in allBindposes)
            {
                for (int m = 0; m < 16; m++)
                {
                    writer.Write(matrix[m]);
                }
            }

            int read = 0;
            int moved = 0;
            var entries = new List<(int Bone, float Weight)>();
            for (int v = 0; v < vertices.Length; v++)
            {
                entries.Clear();
                float neckWeight = 0f;
                for (int k = 0; k < perVertex[v]; k++, read++)
                {
                    var weight = weights[read];
                    if (neck.Contains(weight.boneIndex))
                    {
                        neckWeight += weight.weight;
                    }
                    else
                    {
                        Add(entries, weight.boneIndex, weight.weight);
                    }
                }

                if (neckWeight > 0f)
                {
                    moved++;
                    float along = Vector3.Dot(vertices[v] - basePoint, span) / span.sqrMagnitude;
                    // 몸·머리 뼈와 섞인 정점을 목 가운데 뼈에 두면 목이 늘어날 때 몸(또는 머리)과 목 사이가 얇은 막처럼 늘어난다.
                    // 그래서 몸이 섞이면 목 뿌리, 머리가 섞이면 목 끝에 붙인다.
                    float other = 1f - neckWeight;
                    if (other >= MixedLimit)
                    {
                        along = HasBone(entries, headIndex, bones) ? 1f : 0f;
                    }

                    if (along >= 1f)
                    {
                        Add(entries, headIndex, neckWeight);
                    }
                    else
                    {
                        float scaled = Mathf.Clamp01(along) * Segments;
                        int lower = Mathf.Min(Mathf.FloorToInt(scaled), Segments - 1);
                        float upper = scaled - lower;
                        Add(entries, bones.Length + lower, neckWeight * (1f - upper));
                        Add(entries, bones.Length + lower + 1, neckWeight * upper);
                    }
                }

                // Unity는 정점당 영향 뼈를 무거운 순서로 요구하고 품질 설정은 4개까지 쓴다.
                entries.Sort((a, b) => b.Weight.CompareTo(a.Weight));
                int count = Mathf.Min(MaxInfluences, entries.Count);
                float total = 0f;
                for (int k = 0; k < count; k++)
                {
                    total += entries[k].Weight;
                }

                writer.Write((byte)count);
                for (int k = 0; k < count; k++)
                {
                    writer.Write((ushort)entries[k].Bone);
                    writer.Write(entries[k].Weight / Mathf.Max(total, 1e-6f));
                }
            }

            weights.Dispose();
            perVertex.Dispose();
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.WriteAllBytes(OutputPath, stream.ToArray());
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log(
                $"[LongNeckJumpscareNeck] 목 정점 {moved}개를 새 뼈 {Segments + 1}개에 나눴습니다: {OutputPath}"
            );
        }

        // 머리 뼈(또는 그 자식)에 묶인 가중치가 있는지. 없으면 몸 쪽 정점이다.
        private static bool HasBone(
            List<(int Bone, float Weight)> entries,
            int head,
            Transform[] bones
        )
        {
            foreach (var entry in entries)
            {
                if (entry.Bone == head || bones[entry.Bone].IsChildOf(bones[head]))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Add(List<(int Bone, float Weight)> entries, int bone, float weight)
        {
            if (weight <= 0f)
            {
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Bone == bone)
                {
                    entries[i] = (bone, entries[i].Weight + weight);
                    return;
                }
            }

            entries.Add((bone, weight));
        }

        private static void Write(BinaryWriter writer, Vector3 vector)
        {
            writer.Write(vector.x);
            writer.Write(vector.y);
            writer.Write(vector.z);
        }
    }
}
