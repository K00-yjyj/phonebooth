using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    internal sealed class BigEyesFaceImporter : AssetPostprocessor
    {
        private const string ModelPath =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Models/Monster_BigEyes_Rigged.fbx";

        private static readonly Vector3 _jawHinge = new Vector3(0f, 1.695f, .059f);
        private static readonly Quaternion _jawOpen = Quaternion.AngleAxis(55f, Vector3.right);
        private static readonly Vector3 _jawTravel = new Vector3(0f, -.054f, .008f);

        public override uint GetVersion() => 7;

        private void OnPostprocessModel(GameObject model)
        {
            if (assetPath != ModelPath)
            {
                return;
            }

            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = renderer.sharedMesh;
            var points = mesh.vertices;
            SmoothFaceNormals(mesh, points);
            BindFaceToHead(renderer, mesh, points);
            var blink = new Vector3[points.Length];
            var leftSmile = new Vector3[points.Length];
            var rightSmile = new Vector3[points.Length];
            var eyeContactSmile = new Vector3[points.Length];
            var jawOpen = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                blink[i] = Blink(points[i]);
                leftSmile[i] = Smile(points[i], -1f);
                rightSmile[i] = Smile(points[i], 1f);
                jawOpen[i] = OpenJaw(points[i]);
                eyeContactSmile[i] =
                    Smile(points[i], -1f, true) + Smile(points[i], 1f, true) + jawOpen[i] * .055f;
            }

            mesh.AddBlendShapeFrame(BigEyesHideoutPeek.BlinkShape, 100f, blink, null, null);
            mesh.AddBlendShapeFrame(BigEyesHideoutPeek.LeftGrinShape, 100f, leftSmile, null, null);
            mesh.AddBlendShapeFrame(
                BigEyesHideoutPeek.RightGrinShape,
                100f,
                rightSmile,
                null,
                null
            );
            mesh.AddBlendShapeFrame(
                BigEyesHideoutPeek.EyeContactGrinShape,
                100f,
                eyeContactSmile,
                null,
                null
            );
            mesh.AddBlendShapeFrame(BigEyesDeathMouth.Shape, 100f, jawOpen, null, null);
        }

        // Weld the shading across split vertices around the eyes without changing the surface.
        private static void SmoothFaceNormals(Mesh mesh, Vector3[] points)
        {
            var original = mesh.normals;
            var shared = new Dictionary<Vector3Int, Vector3>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]];
                Vector3 b = points[triangles[i + 1]];
                Vector3 c = points[triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                AddNormal(shared, a, normal);
                AddNormal(shared, b, normal);
                AddNormal(shared, c, normal);
            }

            for (int i = 0; i < points.Length; i++)
            {
                float face = FaceWeight(points[i]);
                if (
                    face > 0f
                    && shared.TryGetValue(Vector3Int.RoundToInt(points[i] * 2500f), out var sum)
                    && sum.sqrMagnitude > 1e-12f
                )
                {
                    original[i] = Vector3.Slerp(original[i], sum.normalized, face * .88f);
                }
            }

            mesh.normals = original;
        }

        private static void AddNormal(
            Dictionary<Vector3Int, Vector3> shared,
            Vector3 point,
            Vector3 normal
        )
        {
            if (FaceWeight(point) <= 0f)
            {
                return;
            }

            var key = Vector3Int.RoundToInt(point * 2500f);
            shared.TryGetValue(key, out var sum);
            shared[key] = sum + normal;
        }

        // Nearby eyelid surfaces must follow the same bone during a head tilt.
        private static void BindFaceToHead(
            SkinnedMeshRenderer renderer,
            Mesh mesh,
            Vector3[] points
        )
        {
            int head = Array.FindIndex(renderer.bones, bone => bone.name == "Head");
            if (head < 0)
            {
                return;
            }

            var source = mesh.GetAllBoneWeights();
            var counts = mesh.GetBonesPerVertex().ToArray();
            var weights = new BoneWeight1[source.Length + points.Length];
            int read = 0;
            int write = 0;
            for (int i = 0; i < points.Length; i++)
            {
                float bind = FaceWeight(points[i]);
                int count = counts[i];
                int start = write++;
                float headWeight = bind;
                for (int j = 0; j < count; j++)
                {
                    var weight = source[read++];
                    if (weight.boneIndex == head)
                    {
                        headWeight += weight.weight * (1f - bind);
                    }
                    else if (bind < 1f)
                    {
                        weight.weight *= 1f - bind;
                        weights[write++] = weight;
                    }
                }

                if (headWeight > 0f)
                {
                    weights[start] = new BoneWeight1 { boneIndex = head, weight = headWeight };
                    for (
                        int j = start;
                        j + 1 < write && weights[j].weight < weights[j + 1].weight;
                        j++
                    )
                    {
                        var swap = weights[j];
                        weights[j] = weights[j + 1];
                        weights[j + 1] = swap;
                    }
                }
                else
                {
                    for (int j = start; j + 1 < write; j++)
                    {
                        weights[j] = weights[j + 1];
                    }

                    write--;
                }

                counts[i] = (byte)(write - start);
            }

            using var nativeCounts = new NativeArray<byte>(counts, Allocator.Temp);
            using var nativeWeights = new NativeArray<BoneWeight1>(weights, Allocator.Temp);
            mesh.SetBoneWeights(nativeCounts, nativeWeights.GetSubArray(0, write));
        }

        private static float FaceWeight(Vector3 point) =>
            Ease(1.545f, 1.655f, point.y) * Ease(.038f, .143f, point.z);

        private static Vector3 Blink(Vector3 point)
        {
            float x = Mathf.Abs(point.x);
            float eyeWidth = 1f - Ease(.036f, .064f, Mathf.Abs(x - .071f));
            float front = Ease(.098f, .17f, point.z);
            float vertical = Ease(1.686f, 1.711f, point.y) * (1f - Ease(1.755f, 1.795f, point.y));
            float closedLine = 1.716f + .09f * (x - .071f);
            float closure = eyeWidth * vertical * front;
            float upperLid = Ease(closedLine, closedLine + .036f, point.y);
            return new Vector3(0f, (closedLine - point.y) * .99f, -.004f * upperLid) * closure;
        }

        private static Vector3 Smile(Vector3 point, float side, bool eyeContact = false)
        {
            float x = point.x * side;
            float front = Ease(.085f, .176f, point.z);
            float lipHeight = 1.60f + .057f * Mathf.Pow(Mathf.Clamp01(x / .127f), 1.65f);
            float lip =
                (1f - Ease(.008f, .053f, Mathf.Abs(point.y - lipHeight)))
                * Ease(.032f, .091f, x)
                * (1f - Ease(.121f, .166f, x))
                * front;
            float cheek =
                (1f - Ease(.018f, .070f, Mathf.Abs(x - .106f)))
                * (1f - Ease(.011f, .048f, Mathf.Abs(point.y - 1.671f)))
                * front;
            float lowerLid =
                (1f - Ease(.012f, .052f, Mathf.Abs(x - .073f)))
                * (1f - Ease(.004f, .022f, Mathf.Abs(point.y - 1.700f)))
                * front;
            if (eyeContact)
            {
                float strength = side < 0f ? 1f : .82f;
                return new Vector3(
                        side * (.014f * lip + .003f * cheek),
                        .034f * lip + .016f * cheek + .008f * lowerLid,
                        .009f * cheek - .004f * lip
                    ) * strength;
            }
            return new Vector3(
                side * (.008f * lip + .002f * cheek),
                .013f * lip + .006f * cheek + .0035f * lowerLid,
                .004f * cheek - .002f * lip
            );
        }

        // Move the two sides of the curved lip seam apart, with a soft falloff at the corners.
        private static Vector3 OpenJaw(Vector3 point)
        {
            float x = Mathf.Abs(point.x);
            float arc = Mathf.Pow(Mathf.Clamp01(x / .128f), 1.65f);
            float lipLine = 1.595f + .061f * arc;
            float fromSeam = point.y - lipLine;
            float corner = 1f - .87f * Ease(.077f, .143f, x);

            float lowerLip = 1f - Ease(-.014f, .002f, fromSeam);
            float chin = Ease(1.44f, 1.544f, point.y);
            float jawDepth = Ease(.02f, .136f, point.z);
            Vector3 opened = _jawHinge + _jawOpen * (point - _jawHinge) + _jawTravel;
            Vector3 lower = (opened - point) * (lowerLip * chin * jawDepth);

            float upperLip = Ease(.001f, .011f, fromSeam);
            float upperDepth = Ease(.058f, .148f, point.z);
            // Stop the lift below the nose and eyes.
            float lift = Mathf.Min(.056f, Mathf.Max(0f, 1.671f - point.y) * .85f);
            Vector3 upper = new Vector3(0f, lift, -lift * .25f) * (upperLip * upperDepth);
            return (lower + upper) * corner;
        }

        private static float Ease(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }
}
