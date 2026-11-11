using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // The downloaded models were exported with rigid (1-2 bone) skin weights, so joints tear when they bend.
    // Runs on the imported mesh only (see MonsterSixVariantsTestModelImporter); the FBX file stays untouched.
    public static class MonsterSixVariantsWeightSmoother
    {
        private const int Iterations = 40;
        private const int MaxInfluences = 4;
        private const float WeldPrecision = 20000f;

        public static void Apply(SkinnedMeshRenderer renderer)
        {
            var mesh = renderer.sharedMesh;
            ApplySmoothedWeights(
                mesh,
                mesh,
                renderer.bones.Select(bone => bone.name).ToArray(),
                renderer.bones.Select(StrandAnchorName).ToArray()
            );
        }

        // A hair or tentacle chain hangs from one body bone (Head or UpperChest); every other bone is its own anchor.
        private static string StrandAnchorName(Transform bone)
        {
            var current = bone;
            while (current.parent != null && IsStrandBone(current.name))
            {
                current = current.parent;
            }

            return current.name;
        }

        private static void ApplySmoothedWeights(
            Mesh source,
            Mesh target,
            string[] boneNames,
            string[] anchorNames
        )
        {
            var vertices = source.vertices;
            var count = vertices.Length;
            var canonical = WeldByPosition(vertices);
            var neighbours = BuildNeighbours(source.triangles, canonical, count);
            var weights = ReadWeights(source, count);
            MoveCrossSideLowerLegWeights(weights, vertices, boneNames, source.bindposes);
            StripStrandWeightsFromBody(weights, boneNames);
            HandSleeveToUpperArm(weights, vertices, boneNames, source.bindposes);
            var regions = ClassifyRegions(weights, boneNames, anchorNames);
            for (var v = 0; v < count; v++)
            {
                neighbours[v]
                    ?.RemoveAll(other =>
                        regions.Separates(v, other) || regions.Strand[v] != regions.Strand[other]
                    );
            }

            RemoveBridgingTriangles(target, regions);

            for (var iteration = 0; iteration < Iterations; iteration++)
            {
                var next = new Dictionary<int, float>[count];
                for (var i = 0; i < count; i++)
                {
                    if (canonical[i] != i)
                    {
                        continue;
                    }

                    next[i] =
                        neighbours[i] == null || neighbours[i].Count == 0
                            ? weights[i]
                            : Average(weights, i, neighbours[i]);
                }

                for (var i = 0; i < count; i++)
                {
                    next[i] ??= next[canonical[i]];
                }

                weights = next;
            }

            WriteWeights(target, weights);
        }

        // OfficeGirl's shoes are partly weighted 50/50 to LeftFoot and RightFoot, which stretches a web between the feet.
        // Below the knee no vertex should follow the other leg, so move that weight to the same-named bone on the nearer side.
        private static void MoveCrossSideLowerLegWeights(
            Dictionary<int, float>[] weights,
            Vector3[] vertices,
            string[] boneNames,
            Matrix4x4[] bindPoses
        )
        {
            var indexByName = new Dictionary<string, int>();
            for (var i = 0; i < boneNames.Length; i++)
            {
                indexByName[boneNames[i]] = i;
            }

            var counterpart = new Dictionary<int, int>();
            for (var i = 0; i < boneNames.Length; i++)
            {
                var mirrored = MirrorLowerLegName(boneNames[i]);
                if (mirrored != null && indexByName.TryGetValue(mirrored, out var other))
                {
                    counterpart[i] = other;
                }
            }

            for (var v = 0; v < weights.Length; v++)
            {
                var cross = -1;
                foreach (var bone in weights[v].Keys)
                {
                    if (
                        counterpart.TryGetValue(bone, out var other)
                        && weights[v].ContainsKey(other)
                    )
                    {
                        cross = bone;
                        break;
                    }
                }

                if (cross < 0)
                {
                    continue;
                }

                var nearer =
                    DistanceToBone(vertices[v], bindPoses[cross])
                    <= DistanceToBone(vertices[v], bindPoses[counterpart[cross]])
                        ? cross
                        : counterpart[cross];
                var keptSide = SideOf(boneNames[nearer]);
                var moved = new Dictionary<int, float>();
                foreach (var pair in weights[v])
                {
                    var wrongSide =
                        counterpart.ContainsKey(pair.Key)
                        && SideOf(boneNames[pair.Key]) != keptSide;
                    var bone = wrongSide ? counterpart[pair.Key] : pair.Key;
                    moved.TryGetValue(bone, out var current);
                    moved[bone] = current + pair.Value;
                }

                weights[v] = moved;
            }
        }

        // OfficeGirl's source rig weights 11-17% of the shoulder and sleeve skin to the side hair bones. Those bones
        // never move, so lowering the arm leaves that share of the shoulder at T-pose height and the shoulder bulges up.
        // Skin that belongs mostly to the body loses its hair/tentacle weights; strands keep theirs.
        private static void StripStrandWeightsFromBody(
            Dictionary<int, float>[] weights,
            string[] boneNames
        )
        {
            for (var v = 0; v < weights.Length; v++)
            {
                var strand = weights[v]
                    .Where(pair => IsStrandBone(boneNames[pair.Key]))
                    .Sum(pair => pair.Value);
                var body = weights[v]
                    .Where(pair => !IsStrandBone(boneNames[pair.Key]))
                    .Sum(pair => pair.Value);
                if (strand <= 0f || body < strand)
                {
                    continue;
                }

                weights[v] = weights[v]
                    .Where(pair => !IsStrandBone(boneNames[pair.Key]))
                    .ToDictionary(pair => pair.Key, pair => pair.Value / body);
            }
        }

        // The puffed sleeve is split about 50/50 between the clavicle (Shoulder) and the UpperArm. Lowering the arm
        // turns the UpperArm about 80 degrees while the clavicle barely moves, so those vertices land halfway and the
        // sleeve top folds flat and the shoulders stay T-pose wide. Skin past the shoulder joint follows the UpperArm;
        // the clavicle keeps its share only on a 6 cm ramp toward the neck.
        private static void HandSleeveToUpperArm(
            Dictionary<int, float>[] weights,
            Vector3[] vertices,
            string[] boneNames,
            Matrix4x4[] bindPoses
        )
        {
            const float Ramp = 0.06f;
            foreach (var side in new[] { "Left", "Right" })
            {
                var shoulder = Array.IndexOf(boneNames, side + "Shoulder");
                var upperArm = Array.IndexOf(boneNames, side + "UpperArm");
                if (shoulder < 0 || upperArm < 0)
                {
                    continue;
                }

                var shoulderPosition = bindPoses[shoulder].inverse.MultiplyPoint3x4(Vector3.zero);
                var jointPosition = bindPoses[upperArm].inverse.MultiplyPoint3x4(Vector3.zero);
                var outward = (jointPosition - shoulderPosition).normalized;
                for (var v = 0; v < weights.Length; v++)
                {
                    if (!weights[v].TryGetValue(shoulder, out var shoulderWeight))
                    {
                        continue;
                    }

                    var past = Vector3.Dot(vertices[v] - jointPosition, outward);
                    var keep = Mathf.Clamp01(-past / Ramp);
                    var moved = shoulderWeight * (1f - keep);
                    if (moved <= 0f)
                    {
                        continue;
                    }

                    weights[v][shoulder] = shoulderWeight - moved;
                    weights[v].TryGetValue(upperArm, out var armWeight);
                    weights[v][upperArm] = armWeight + moved;
                }
            }
        }

        private static bool IsStrandBone(string name)
        {
            return name.StartsWith("Hair_", StringComparison.Ordinal)
                || name.StartsWith("Tentacle_", StringComparison.Ordinal)
                || name.StartsWith("SeeThroughBangs", StringComparison.Ordinal)
                || name.StartsWith("Ribbon_", StringComparison.Ordinal);
        }

        private sealed class Regions
        {
            public char[] LowerLegSide;
            public char[] Limb;
            public bool[] Strand;
            public string[] Anchor;

            // Faces between the two shoes (OfficeGirl) or between a lowered hand and the thigh (TwistedHead)
            // always stretch once the limbs part, whatever the weights are.
            public bool Separates(int a, int b)
            {
                var feet =
                    LowerLegSide[a] != '\0'
                    && LowerLegSide[b] != '\0'
                    && LowerLegSide[a] != LowerLegSide[b];
                var armToLeg = Limb[a] != '\0' && Limb[b] != '\0' && Limb[a] != Limb[b];
                // OfficeGirl's hair and tentacles are fused to the sleeves, the back and the head. A face from a
                // strand to any body part other than the bone the strand hangs from stretches into a flat plank once
                // that part moves (lowered arm, head leaning in the run).
                var strandToOtherPart = Strand[a] != Strand[b] && Anchor[a] != Anchor[b];
                return feet || armToLeg || strandToOtherPart;
            }
        }

        private static Regions ClassifyRegions(
            Dictionary<int, float>[] weights,
            string[] boneNames,
            string[] anchorNames
        )
        {
            var regions = new Regions
            {
                LowerLegSide = new char[weights.Length],
                Limb = new char[weights.Length],
                Strand = new bool[weights.Length],
                Anchor = new string[weights.Length],
            };
            for (var v = 0; v < weights.Length; v++)
            {
                var lowerLeg = weights[v]
                    .Where(pair => MirrorLowerLegName(boneNames[pair.Key]) != null)
                    .ToList();
                regions.LowerLegSide[v] =
                    lowerLeg.Count == 0
                        ? '\0'
                        : SideOf(
                            boneNames[lowerLeg.OrderByDescending(pair => pair.Value).First().Key]
                        );
                regions.Strand[v] =
                    weights[v]
                        .Where(pair => IsStrandBone(boneNames[pair.Key]))
                        .Sum(pair => pair.Value) > 0.5f;
                if (weights[v].Count > 0)
                {
                    var dominant = weights[v].OrderByDescending(pair => pair.Value).First().Key;
                    regions.Limb[v] = LimbOf(boneNames[dominant]);
                    regions.Anchor[v] = anchorNames[dominant];
                }
            }

            return regions;
        }

        private static char LimbOf(string name)
        {
            string[] arm =
            {
                "Shoulder",
                "UpperArm",
                "LowerArm",
                "Hand",
                "Thumb",
                "Index",
                "Middle",
                "Ring",
                "Little",
                "shoulder.",
                "upper_arm.",
                "forearm.",
                "hand.",
                "thumb.",
                "f_",
            };
            string[] leg =
            {
                "UpperLeg",
                "LowerLeg",
                "Foot",
                "Toes",
                "thigh.",
                "shin.",
                "foot.",
                "toe.",
            };
            if (arm.Any(name.Contains))
            {
                return 'A';
            }

            if (leg.Any(name.Contains))
            {
                return 'G';
            }

            return '\0';
        }

        private static void RemoveBridgingTriangles(Mesh mesh, Regions regions)
        {
            for (var subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                var triangles = mesh.GetTriangles(subMesh);
                var kept = new List<int>(triangles.Length);
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    int a = triangles[t],
                        b = triangles[t + 1],
                        c = triangles[t + 2];
                    if (
                        regions.Separates(a, b)
                        || regions.Separates(b, c)
                        || regions.Separates(a, c)
                    )
                    {
                        continue;
                    }

                    kept.Add(a);
                    kept.Add(b);
                    kept.Add(c);
                }

                mesh.SetTriangles(kept, subMesh);
            }
        }

        private static string MirrorLowerLegName(string name)
        {
            var isLowerLeg =
                name.Contains("LowerLeg")
                || name.Contains("Foot")
                || name.Contains("Toes")
                || name.StartsWith("shin.")
                || name.StartsWith("foot.")
                || name.StartsWith("toe.");
            if (!isLowerLeg)
            {
                return null;
            }

            if (name.StartsWith("Left"))
            {
                return "Right" + name.Substring(4);
            }

            if (name.StartsWith("Right"))
            {
                return "Left" + name.Substring(5);
            }

            if (name.EndsWith(".L"))
            {
                return name.Substring(0, name.Length - 2) + ".R";
            }

            if (name.EndsWith(".R"))
            {
                return name.Substring(0, name.Length - 2) + ".L";
            }

            return null;
        }

        private static char SideOf(string name)
        {
            return name.StartsWith("Left") || name.EndsWith(".L") ? 'L' : 'R';
        }

        private static float DistanceToBone(Vector3 vertex, Matrix4x4 bindPose)
        {
            return Vector3.Distance(vertex, bindPose.inverse.MultiplyPoint3x4(Vector3.zero));
        }

        private static int[] WeldByPosition(Vector3[] vertices)
        {
            var canonical = new int[vertices.Length];
            var firstAtPosition = new Dictionary<Vector3Int, int>();
            for (var i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * WeldPrecision);
                if (!firstAtPosition.TryGetValue(key, out var first))
                {
                    first = i;
                    firstAtPosition[key] = i;
                }

                canonical[i] = first;
            }

            return canonical;
        }

        private static List<int>[] BuildNeighbours(int[] triangles, int[] canonical, int count)
        {
            var neighbours = new List<int>[count];
            for (var t = 0; t < triangles.Length; t += 3)
            {
                for (var edge = 0; edge < 3; edge++)
                {
                    var a = canonical[triangles[t + edge]];
                    var b = canonical[triangles[t + (edge + 1) % 3]];
                    if (a == b)
                    {
                        continue;
                    }

                    (neighbours[a] ??= new List<int>()).Add(b);
                    (neighbours[b] ??= new List<int>()).Add(a);
                }
            }

            return neighbours;
        }

        private static Dictionary<int, float>[] ReadWeights(Mesh mesh, int count)
        {
            var bonesPerVertex = mesh.GetBonesPerVertex();
            var boneWeights = mesh.GetAllBoneWeights();
            var weights = new Dictionary<int, float>[count];
            var offset = 0;
            for (var i = 0; i < count; i++)
            {
                weights[i] = new Dictionary<int, float>();
                for (var k = 0; k < bonesPerVertex[i]; k++)
                {
                    weights[i][boneWeights[offset + k].boneIndex] = boneWeights[offset + k].weight;
                }

                offset += bonesPerVertex[i];
            }

            return weights;
        }

        private static Dictionary<int, float> Average(
            Dictionary<int, float>[] weights,
            int index,
            List<int> neighbours
        )
        {
            var sum = new Dictionary<int, float>();
            foreach (var pair in weights[index])
            {
                sum[pair.Key] = pair.Value * 0.5f;
            }

            var neighbourShare = 0.5f / neighbours.Count;
            foreach (var neighbour in neighbours)
            {
                foreach (var pair in weights[neighbour])
                {
                    sum.TryGetValue(pair.Key, out var current);
                    sum[pair.Key] = current + pair.Value * neighbourShare;
                }
            }

            var strongest = sum.OrderByDescending(pair => pair.Value).Take(MaxInfluences).ToList();
            var total = strongest.Sum(pair => pair.Value);
            return strongest.ToDictionary(pair => pair.Key, pair => pair.Value / total);
        }

        private static void WriteWeights(Mesh mesh, Dictionary<int, float>[] weights)
        {
            var counts = new NativeArray<byte>(weights.Length, Allocator.Temp);
            var flat = new List<BoneWeight1>();
            for (var i = 0; i < weights.Length; i++)
            {
                var sorted = weights[i].OrderByDescending(pair => pair.Value).ToList();
                counts[i] = (byte)sorted.Count;
                flat.AddRange(
                    sorted.Select(pair => new BoneWeight1
                    {
                        boneIndex = pair.Key,
                        weight = pair.Value,
                    })
                );
            }

            var flatArray = new NativeArray<BoneWeight1>(flat.ToArray(), Allocator.Temp);
            mesh.SetBoneWeights(counts, flatArray);
            counts.Dispose();
            flatArray.Dispose();
        }
    }
}
