using System.IO;
using FactoryEscape.Player;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // 괴물별 얼굴 방향(MonsterJumpscareProfile._faceForward) 검증용. 실제 괴물 프리팹을 기본 자세(bind pose)로 놓고
    // 머리를 모델 +Z, -Z, +X, -X와 프로필 얼굴 방향에서 찍는다. 마지막 칸에 얼굴 정면이 보여야 값이 맞다.
    // DeathJumpscarePresenter.HeadForwardAtRest와 같은 bind pose 기준이다.
    public static class JumpscareFaceAxisCheck
    {
        private const int Size = 320;

        private static readonly (string Name, string Prefab)[] _monsters =
        {
            ("Worker", "Assets/_Project/Prefabs/Monsters/Monster.prefab"),
            ("BigEyes", "Assets/_Project/Prefabs/Monsters/Variants/Monster_BigEyes.prefab"),
            ("LongNeck", "Assets/_Project/Prefabs/Monsters/Variants/Monster_LongNeck.prefab"),
            ("TwistedHead", "Assets/_Project/Prefabs/Monsters/Variants/Monster_TwistedHead.prefab"),
            ("SpiderCrab", "Assets/_Project/Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab"),
            (
                "FacilityStalker",
                "Assets/_Project/Prefabs/Monsters/Variants/Monster_FacilityStalker.prefab"
            ),
            ("OfficeGirl", "Assets/_Project/Prefabs/Monsters/Variants/Monster_OfficeGirl.prefab"),
        };

        // 프로필마다 얼굴점(_faceAnchor)과 얼굴 정면(_faceNormal)을 머리 뼈 기준으로 구워 넣고, 그 자리에서 찍어 확인한다.
        // 뼈 축이나 bind 행렬 계산을 믿지 않고, bind pose로 실제 놓은 머리 Transform과 메시 정점으로 정한다.
        [MenuItem("Factory Escape/Testing/Bake Monster Face Anchors")]
        public static void BakeMenu()
        {
            Debug.Log(Bake("Temp/FaceAnchorCheck"));
        }

        public static string Bake(string folder)
        {
            Directory.CreateDirectory(folder);
            var report = new System.Text.StringBuilder();
            foreach (var (name, path) in _monsters)
            {
                var profile = AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                    $"Assets/_Project/Data/Player/DeathJumpscare/MonsterJumpscare_{name}.asset"
                );
                var model = (GameObject)
                    PrefabUtility.InstantiatePrefab(
                        AssetDatabase.LoadAssetAtPath<GameObject>(path)
                    );
                model.transform.SetPositionAndRotation(
                    new Vector3(0f, -500f, 0f),
                    Quaternion.identity
                );
                PoseBind(model);
                var head = FindHead(model, profile.HeadBone);
                var front = model.transform.rotation * profile.FaceForward.normalized;
                var anchor = FaceCenter(model, head, front, out int headVerts, out int faceVerts);
                var anchorLocal = head.InverseTransformPoint(anchor);
                var normalLocal = head.InverseTransformDirection(front).normalized;
                var data = new SerializedObject(profile);
                data.FindProperty("_faceAnchor").vector3Value = anchorLocal;
                data.FindProperty("_faceNormal").vector3Value = normalLocal;
                data.ApplyModifiedPropertiesWithoutUndo();
                report.AppendLine(
                    $"{name}: head {head.name} head verts {headVerts} face verts {faceVerts} anchor {anchorLocal:F3} normal {normalLocal:F2}"
                );
                SaveAnchorView(head, anchor, front, Path.Combine(folder, $"anchor_{name}.png"));
                Object.DestroyImmediate(model);
            }

            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        // 머리 뼈와 그 자식에 반 이상 묶인 정점 중 front 쪽으로 가장 앞선 15%의 중심(월드). bind pose에서 부른다.
        private static Vector3 FaceCenter(
            GameObject model,
            Transform head,
            Vector3 front,
            out int headVerts,
            out int faceVerts
        )
        {
            var group = new System.Collections.Generic.HashSet<Transform>(
                head.GetComponentsInChildren<Transform>(true)
            );
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                var baked = new Mesh();
                renderer.BakeMesh(baked, true);
                var toWorld = Matrix4x4.TRS(
                    renderer.transform.position,
                    renderer.transform.rotation,
                    Vector3.one
                );
                var vertices = baked.vertices;
                var perVertex = mesh.GetBonesPerVertex();
                var weights = mesh.GetAllBoneWeights();
                var bones = renderer.bones;
                int read = 0;
                for (int v = 0; v < vertices.Length; v++)
                {
                    float onHead = 0f;
                    for (int k = 0; k < perVertex[v]; k++, read++)
                    {
                        if (group.Contains(bones[weights[read].boneIndex]))
                        {
                            onHead += weights[read].weight;
                        }
                    }

                    if (onHead >= 0.5f)
                    {
                        points.Add(toWorld.MultiplyPoint3x4(vertices[v]));
                    }
                }

                perVertex.Dispose();
                weights.Dispose();
                Object.DestroyImmediate(baked);
            }

            headVerts = points.Count;
            points.Sort((a, b) => Vector3.Dot(b, front).CompareTo(Vector3.Dot(a, front)));
            faceVerts = Mathf.Max(1, points.Count * 15 / 100);
            var center = Vector3.zero;
            for (int i = 0; i < faceVerts; i++)
            {
                center += points[i];
            }

            return center / faceVerts;
        }

        private static void SaveAnchorView(
            Transform head,
            Vector3 anchor,
            Vector3 front,
            string path
        )
        {
            var lightObject = new GameObject("FaceCheckLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2f;
            lightObject.transform.rotation = Quaternion.LookRotation(
                -front + (Vector3.down * 0.3f)
            );
            var cameraObject = new GameObject("FaceCheckCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.gray;
            camera.transform.position = anchor + (front * 0.4f);
            camera.transform.LookAt(anchor);
            var target = new RenderTexture(Size, Size, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            target.Release();
            Object.DestroyImmediate(target);
        }

        public static string Render(string folder)
        {
            Directory.CreateDirectory(folder);
            var report = new System.Text.StringBuilder();
            foreach (var (name, path) in _monsters)
            {
                var profile = AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                    $"Assets/_Project/Data/Player/DeathJumpscare/MonsterJumpscare_{name}.asset"
                );
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                model.transform.SetPositionAndRotation(
                    new Vector3(0f, -500f, 0f),
                    Quaternion.identity
                );
                PoseBind(model);
                var head = FindHead(model, profile.HeadBone);
                var face = profile.FaceForward.normalized;
                report.AppendLine($"{name}: head {head.name} face {face}");
                var directions = new[]
                {
                    Vector3.forward,
                    Vector3.back,
                    Vector3.right,
                    Vector3.left,
                    face,
                };
                SaveViews(model, head, directions, Path.Combine(folder, $"face_{name}.png"));
                Object.DestroyImmediate(model);
            }

            return report.ToString();
        }

        // 스킨 뼈를 bind pose 자리로 옮긴다. 부모부터 정해야 자식이 맞는 자리에 간다.
        private static void PoseBind(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bindposes = renderer.sharedMesh.bindposes;
                var bones = renderer.bones;
                var rendererMatrix = renderer.transform.localToWorldMatrix;
                foreach (var bone in model.GetComponentsInChildren<Transform>(true))
                {
                    int index = System.Array.IndexOf(bones, bone);
                    if (index < 0 || index >= bindposes.Length)
                    {
                        continue;
                    }

                    var world = rendererMatrix * bindposes[index].inverse;
                    bone.SetPositionAndRotation(world.GetColumn(3), world.rotation);
                }
            }
        }

        private static Transform FindHead(GameObject model, string headBone)
        {
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
            {
                if (!string.IsNullOrEmpty(headBone) && bone.name == headBone)
                {
                    return bone;
                }
            }

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                return animator.GetBoneTransform(HumanBodyBones.Head);
            }

            return model.transform;
        }

        private static void SaveViews(
            GameObject model,
            Transform head,
            Vector3[] directions,
            string path
        )
        {
            var lightObject = new GameObject("FaceCheckLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2f;
            var cameraObject = new GameObject("FaceCheckCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 35f;
            camera.nearClipPlane = 0.02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.gray;
            var target = new RenderTexture(Size, Size, 24);
            camera.targetTexture = target;
            var sheet = new Texture2D(Size * directions.Length, Size, TextureFormat.RGB24, false);
            for (int i = 0; i < directions.Length; i++)
            {
                var direction = model.transform.rotation * directions[i];
                camera.transform.position = head.position + (direction * 1f);
                camera.transform.LookAt(head.position);
                lightObject.transform.rotation = Quaternion.LookRotation(
                    -direction + (Vector3.down * 0.3f)
                );
                camera.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, Size, Size), i * Size, 0);
            }

            sheet.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
