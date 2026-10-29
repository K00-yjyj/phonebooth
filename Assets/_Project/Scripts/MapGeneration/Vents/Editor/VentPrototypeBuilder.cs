using System;
using System.Collections.Generic;
using FactoryEscape.Monster;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Vents.Editor
{
    public static class VentPrototypeBuilder
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/Environment/Vents";
        private const string PrefabPath = PrefabFolder + "/VentModule.prefab";
        private const string MaterialPath = PrefabFolder + "/VentPrototype.mat";
        private const string EnvironmentMaterialPath = PrefabFolder + "/VentTestEnvironment.mat";
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/VentTest.unity";
        private const string AirductPath =
            "Assets/ThirdParty/Airduct BMT/_Prefabs/Airduct/AirductStraight01.prefab";
        private const string MonsterPrefabPath = "Assets/_Project/Prefabs/Monsters/Monster.prefab";

        // 괴물이 환풍구 앞에 서는 거리. NavMesh는 Agent Radius(0.5m)만큼 벽에서 물러나 생긴다.
        private const float NavAccessDistance = 1f;

        private const float VentFrameTopHeight = 2f;
        private const float AirductGap = 0.02f;

        // 기본 높이 20m는 중심 y=0 기준 ±10m라 2층 바닥(9m) 위로 Agent Height 2m가 들어가지 않는다.
        private static readonly Vector3 _navMeshBuildVolume = new Vector3(120f, 40f, 80f);

        [MenuItem("Tools/PHONE BOOTH/Vents/Build Prototype")]
        public static void BuildAll()
        {
            EnsureFolders();
            Material ventMaterial = CreateMaterial(
                MaterialPath,
                new Color(0.35f, 0.42f, 0.48f),
                0.8f,
                0.35f
            );
            Material environmentMaterial = CreateMaterial(
                EnvironmentMaterialPath,
                new Color(0.42f, 0.44f, 0.46f),
                0.1f,
                0.2f
            );
            GameObject prefab = CreatePrefab(ventMaterial);
            CreateTestScene(prefab, environmentMaterial);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VentPrototype] Wrapper Prefab과 VentTest 씬 생성 완료");
        }

        private static void EnsureFolders()
        {
            CreateFolder("Assets/_Project/Prefabs/Environment", "Vents");
            CreateFolder("Assets/_Project/Scripts/MapGeneration", "Vents");
            CreateFolder("Assets/_Project/Scripts/MapGeneration/Vents", "Editor");
        }

        private static void CreateFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static Material CreateMaterial(
            string path,
            Color color,
            float metallic,
            float smoothness
        )
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader =
                    Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject CreatePrefab(Material material)
        {
            var root = new GameObject("VentRoot");
            try
            {
                VentModule module = root.AddComponent<VentModule>();
                AudioSource scrapeSound = root.AddComponent<AudioSource>();
                scrapeSound.playOnAwake = false;
                scrapeSound.spatialBlend = 1f;

                Transform visual = NewChild(root.transform, "Visual", Vector3.zero);
                AddFramePart(
                    visual,
                    "FrameLeft",
                    new Vector3(-0.62f, 1f, -0.05f),
                    new Vector3(0.14f, 2f, 0.18f),
                    material
                );
                AddFramePart(
                    visual,
                    "FrameRight",
                    new Vector3(0.62f, 1f, -0.05f),
                    new Vector3(0.14f, 2f, 0.18f),
                    material
                );
                AddFramePart(
                    visual,
                    "FrameTop",
                    new Vector3(0f, 1.93f, -0.05f),
                    new Vector3(1.38f, 0.14f, 0.18f),
                    material
                );
                Transform cover = AddFramePart(
                    visual,
                    "Cover",
                    new Vector3(0f, 1f, 0f),
                    new Vector3(1.12f, 1.72f, 0.08f),
                    material
                );

                PlaceAirduct(visual, material);

                // 괴물이 걸어와 사라지고 다시 나타나는 자리. 벽면인 루트에 두면 NavMesh 밖이다.
                Transform navAccess = NewChild(
                    root.transform,
                    "NavAccess",
                    new Vector3(0f, 0f, NavAccessDistance)
                );
                MonsterVent monsterVent = navAccess.gameObject.AddComponent<MonsterVent>();
                Transform facing = NewChild(
                    root.transform,
                    "FacingDirection",
                    new Vector3(0f, 0.1f, 0.75f)
                );
                Transform clearance = NewChild(
                    root.transform,
                    "ClearanceCheck",
                    new Vector3(0f, 1f, 0.75f)
                );
                Transform collisionRoot = NewChild(root.transform, "CollisionRoot", Vector3.zero);
                BoxCollider collision = collisionRoot.gameObject.AddComponent<BoxCollider>();
                collision.center = new Vector3(0f, 1f, -0.28f);
                collision.size = new Vector3(1.4f, 2f, 0.5f);

                module.Setup(monsterVent, navAccess, navAccess, facing, clearance, collision);
                module.Configure("prefab-template", -1);
                var serializedVent = new SerializedObject(monsterVent);
                serializedVent.FindProperty("_scrapeSound").objectReferenceValue = scrapeSound;
                serializedVent.FindProperty("_cover").objectReferenceValue = cover;
                serializedVent.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Transform NewChild(Transform parent, string name, Vector3 localPosition)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        private static Transform AddFramePart(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Material material
        )
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            return part.transform;
        }

        // 원본 메시의 피벗을 알 수 없으므로 렌더러 경계를 재서 배치한다.
        // 벽 뒤에 두면 테스트 씬의 벽이 막혀 있어 전혀 보이지 않는다. 틀 위쪽, 방 안쪽으로 뺀다.
        private static void PlaceAirduct(Transform visual, Material material)
        {
            GameObject airductPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AirductPath);
            if (airductPrefab == null)
            {
                Debug.LogWarning(
                    $"[VentPrototype] Airduct 에셋이 없어 비주얼을 건너뜁니다: {AirductPath}"
                );
                return;
            }

            var airduct = (GameObject)PrefabUtility.InstantiatePrefab(airductPrefab, visual);
            airduct.name = "AirductVisual";
            airduct.transform.SetLocalPositionAndRotation(
                Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f)
            );

            foreach (Collider collider in airduct.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            foreach (Renderer renderer in airduct.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
            }

            if (!TryGetLocalBounds(visual, airduct.transform, out Bounds bounds))
            {
                Debug.LogWarning(
                    "[VentPrototype] Airduct에 Renderer가 없어 위치를 맞추지 못했습니다."
                );
                return;
            }

            var target = new Vector3(
                0f,
                VentFrameTopHeight + bounds.extents.y + AirductGap,
                bounds.extents.z + AirductGap
            );
            airduct.transform.localPosition += target - bounds.center;
            Debug.Log(
                $"[VentPrototype] Airduct 크기 {bounds.size:F2}, "
                    + $"로컬 위치 {airduct.transform.localPosition:F2}"
            );
        }

        private static bool TryGetLocalBounds(Transform space, Transform target, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                Bounds world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? world.min.x : world.max.x,
                        (corner & 2) == 0 ? world.min.y : world.max.y,
                        (corner & 4) == 0 ? world.min.z : world.max.z
                    );
                    Vector3 local = space.InverseTransformPoint(point);
                    if (found)
                    {
                        bounds.Encapsulate(local);
                    }
                    else
                    {
                        bounds = new Bounds(local, Vector3.zero);
                        found = true;
                    }
                }
            }

            return found;
        }

        private static void CreateTestScene(GameObject ventPrefab, Material material)
        {
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single
            );
            var environment = new GameObject("TestEnvironment").transform;
            CreateLevel(environment, 0, 0f, material);
            CreateLevel(environment, 1, 9f, material);

            var pointsRoot = new GameObject("VentPlacementPoints").transform;
            CreateFloorPoints(pointsRoot, 0, 0f);
            CreateFloorPoints(pointsRoot, 1, 9f);

            Transform generated = new GameObject("GeneratedVents").transform;
            var generatorObject = new GameObject("VentPlacementGenerator");
            VentPlacementGenerator generator =
                generatorObject.AddComponent<VentPlacementGenerator>();
            generator.Setup(ventPrefab, pointsRoot, generated, 2, 214, true);

            CreateObstacle(environment, new Vector3(-4f, 1f, 4.65f), material);
            CreateMonsterTest(environment);
            CreateCameraAndLight();
            Physics.SyncTransforms();
            ValidateSeeds(generator);
            generator.TryGenerate(214, out _);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void CreateLevel(
            Transform parent,
            int floorIndex,
            float height,
            Material material
        )
        {
            Transform level = new GameObject($"Floor{floorIndex + 1}").transform;
            level.SetParent(parent, false);
            CreateBox(
                level,
                "Floor",
                new Vector3(0f, height - 0.25f, 0f),
                new Vector3(14f, 0.5f, 12f),
                material
            );
            CreateBox(
                level,
                "NorthWall",
                new Vector3(0f, height + 1.5f, 6f),
                new Vector3(14f, 3f, 0.3f),
                material
            );
            CreateBox(
                level,
                "WestWall",
                new Vector3(-7f, height + 1.5f, 0f),
                new Vector3(0.3f, 3f, 12f),
                material
            );
        }

        private static void CreateFloorPoints(Transform parent, int floorIndex, float height)
        {
            var definitions = new List<(string Name, Vector3 Position, Vector3 Forward)>
            {
                ("NorthA", new Vector3(-4f, height, 5.7f), Vector3.back),
                ("NorthB", new Vector3(2f, height, 5.7f), Vector3.back),
                ("WestA", new Vector3(-6.7f, height, -2f), Vector3.right),
                ("WestB", new Vector3(-6.7f, height, 2f), Vector3.right),
            };

            foreach ((string name, Vector3 position, Vector3 forward) in definitions)
            {
                var pointObject = new GameObject($"F{floorIndex}_{name}");
                pointObject.transform.SetParent(parent, false);
                pointObject.transform.SetPositionAndRotation(
                    position,
                    Quaternion.LookRotation(forward, Vector3.up)
                );
                VentPlacementPoint point = pointObject.AddComponent<VentPlacementPoint>();
                // 단독 프로토타입 씬에는 GeneratedMap 이 없다. 씬 전체를 장애물로 본다.
                point.Setup($"floor-{floorIndex}-{name}", floorIndex, null, null);
            }
        }

        private static void CreateObstacle(Transform parent, Vector3 position, Material material)
        {
            CreateBox(
                parent,
                "BlockedCandidateObstacle",
                position,
                new Vector3(1.2f, 2f, 1.2f),
                material
            );
        }

        private static void CreateMonsterTest(Transform environment)
        {
            GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
            if (monsterPrefab == null)
            {
                throw new InvalidOperationException(
                    $"괴물 Prefab을 찾을 수 없습니다: {MonsterPrefabPath}"
                );
            }

            var monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            monster.name = "VentTestMonster";
            monster.transform.position = new Vector3(0f, 0.1f, 0f);
            monster.SetActive(false);

            CreateWaypoint("Floor1Waypoint", new Vector3(2f, 0f, 2f));
            CreateWaypoint("Floor2Waypoint", new Vector3(2f, 9f, 2f));

            MonsterSandboxNavMesh navMesh =
                environment.gameObject.AddComponent<MonsterSandboxNavMesh>();
            var serializedNavMesh = new SerializedObject(navMesh);
            SerializedProperty activateAfterBuild = serializedNavMesh.FindProperty(
                "_activateAfterBuild"
            );
            activateAfterBuild.arraySize = 1;
            activateAfterBuild.GetArrayElementAtIndex(0).objectReferenceValue = monster;
            serializedNavMesh.FindProperty("_buildSize").vector3Value = _navMeshBuildVolume;
            serializedNavMesh.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateWaypoint(string name, Vector3 position)
        {
            var waypoint = new GameObject(name);
            waypoint.transform.position = position;
            waypoint.AddComponent<MonsterWaypoint>();
        }

        private static void CreateBox(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 scale,
            Material material
        )
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void CreateCameraAndLight()
        {
            var cameraObject = new GameObject("Main Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(13f, 13f, -17f),
                Quaternion.identity
            );
            cameraObject.transform.LookAt(new Vector3(0f, 4.5f, 1f));
            camera.farClipPlane = 100f;
            camera.fieldOfView = 48f;

            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.8f;
            lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
        }

        private static void ValidateSeeds(VentPlacementGenerator generator)
        {
            VentPlacementPoint blocked = GameObject
                .Find("F0_NorthA")
                .GetComponent<VentPlacementPoint>();
            if (blocked.IsValid(out _))
            {
                throw new InvalidOperationException(
                    "장애물이 있는 환풍구 후보가 유효 처리되었습니다."
                );
            }

            var layouts = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 1; seed <= 20; seed++)
            {
                if (!generator.TryGenerate(seed, out string firstReport))
                {
                    throw new InvalidOperationException(firstReport);
                }

                string firstSignature = generator.CurrentLayoutSignature();
                layouts.Add(firstSignature);
                if (!generator.TryGenerate(seed, out string secondReport))
                {
                    throw new InvalidOperationException(secondReport);
                }

                if (
                    !string.Equals(
                        firstSignature,
                        generator.CurrentLayoutSignature(),
                        StringComparison.Ordinal
                    )
                )
                {
                    throw new InvalidOperationException(
                        $"Seed {seed} 재생성 결과가 일치하지 않습니다."
                    );
                }
            }

            if (layouts.Count < 2)
            {
                throw new InvalidOperationException(
                    "Seed를 변경해도 환풍구 배치가 바뀌지 않습니다."
                );
            }

            Debug.Log(
                $"[VentPrototype] 장애물 거절, Seed 1~20 배치, 동일 Seed 재현성 검증 통과 "
                    + $"(서로 다른 배치 {layouts.Count}개)"
            );
        }
    }
}
