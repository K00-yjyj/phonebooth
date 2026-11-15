using FactoryEscape.Monster;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // SpiderCrab 기믹 테스트 씬을 만든다(S15P31E107-582). 다시 실행하면 같은 씬으로 덮어쓴다.
    // 천장 4.5 m 복도(선반·들보), 문틀(인방 2.3 m), 기둥이 있는 천장 4.5 m 방을 둔다.
    public static class SpiderCrabGimmicksTestBuilder
    {
        private const string Folder = "Assets/_Project/Sandbox/SpiderCrabGimmicks";
        private const string ScenePath = Folder + "/SpiderCrabGimmicksTest.unity";
        private const string MaterialPath = Folder + "/SpiderCrabTest_Concrete.mat";
        private const string MonsterPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";

        [MenuItem("Factory Escape/Testing/Build SpiderCrab Gimmicks Test")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material material = LoadOrCreateMaterial();

            var level = new GameObject("Level");
            // 바닥
            Box(level, "Floor", new Vector3(-5f, -0.5f, 0f), new Vector3(32f, 1f, 14f), material);

            // 복도 A: x -20~-2, z -3~3, 천장 4.5 m. 매달린 몸통(2.1 m) 아래에 플레이어(1.95 m)가 지나갈 공간이 남는 높이다.
            Box(
                level,
                "HallCeiling",
                new Vector3(-11f, 5f, 0f),
                new Vector3(18f, 1f, 6f),
                material
            );
            Box(
                level,
                "HallWallNorth",
                new Vector3(-11f, 2.25f, 3.5f),
                new Vector3(18f, 4.5f, 1f),
                material
            );
            Box(
                level,
                "HallWallSouth",
                new Vector3(-11f, 2.25f, -3.5f),
                new Vector3(18f, 4.5f, 1f),
                material
            );
            Box(
                level,
                "HallWallWest",
                new Vector3(-20.5f, 2.25f, 0f),
                new Vector3(1f, 4.5f, 8f),
                material
            );

            // 북쪽 벽 선반(벽에서 0.35 m 튀어나옴, 높이 2.6~3.0 m). 벽 레인이 여기서 끊겨야 한다.
            Box(
                level,
                "WallShelf",
                new Vector3(-8f, 2.8f, 2.825f),
                new Vector3(1.6f, 0.4f, 0.35f),
                material
            );

            // 복도 천장 들보(천장이 4.2 m로 낮아지는 곳). 천장 칸이 여기서 끊겨 양쪽이 다른 길이 된다.
            Box(
                level,
                "HallBeam",
                new Vector3(-16f, 4.35f, 0f),
                new Vector3(0.4f, 0.3f, 6f),
                material
            );

            // 복도와 방 사이 벽(문 폭 2 m, 인방 아래 2.3 m). 문틀을 넘지 않으므로 복도와 방은 다른 섬이다.
            Box(
                level,
                "DoorWallNorth",
                new Vector3(-2.1f, 2.25f, 2f),
                new Vector3(0.2f, 4.5f, 2f),
                material
            );
            Box(
                level,
                "DoorWallSouth",
                new Vector3(-2.1f, 2.25f, -2f),
                new Vector3(0.2f, 4.5f, 2f),
                material
            );
            Box(
                level,
                "DoorLintel",
                new Vector3(-2.1f, 3.4f, 0f),
                new Vector3(0.2f, 2.2f, 2f),
                material
            );

            // 방 B: x -2~10, z -6~6, 천장 4.5 m, 가운데 기둥(천장에서 돌아가야 한다).
            Box(level, "RoomCeiling", new Vector3(4f, 5f, 0f), new Vector3(12f, 1f, 12f), material);
            Box(
                level,
                "RoomWallNorth",
                new Vector3(4f, 2.25f, 6.5f),
                new Vector3(12.2f, 4.5f, 1f),
                material
            );
            Box(
                level,
                "RoomWallSouth",
                new Vector3(4f, 2.25f, -6.5f),
                new Vector3(12.2f, 4.5f, 1f),
                material
            );
            Box(
                level,
                "RoomWallEast",
                new Vector3(10.5f, 2.25f, 0f),
                new Vector3(1f, 4.5f, 14f),
                material
            );
            Box(
                level,
                "RoomWallWestNorth",
                new Vector3(-2.1f, 2.25f, 4.5f),
                new Vector3(0.2f, 4.5f, 3f),
                material
            );
            Box(
                level,
                "RoomWallWestSouth",
                new Vector3(-2.1f, 2.25f, -4.5f),
                new Vector3(0.2f, 4.5f, 3f),
                material
            );
            Box(
                level,
                "RoomPillar",
                new Vector3(5f, 2.25f, 0f),
                new Vector3(0.6f, 4.5f, 0.6f),
                material
            );

            var waypoints = new GameObject("Waypoints");
            Waypoint(waypoints, "HallWestNorth", new Vector3(-18.5f, 0f, 1.6f));
            Waypoint(waypoints, "HallEastNorth", new Vector3(-4f, 0f, 1.6f));
            Waypoint(waypoints, "HallWestSouth", new Vector3(-18.5f, 0f, -1.6f));
            Waypoint(waypoints, "HallEastSouth", new Vector3(-4f, 0f, -1.6f));
            Waypoint(waypoints, "RoomEast", new Vector3(8f, 0f, 3f));

            var playerStart = new GameObject("PlayerStart");
            playerStart.transform.position = new Vector3(8f, 0f, -4f);

            // 몸 시야·공격 보류 확인용 가짜 플레이어. 처음에는 꺼 둔다.
            var dummy = new GameObject("DummyPlayer");
            dummy.transform.position = new Vector3(-10f, 0f, 0f);
            dummy.AddComponent<MonsterTarget>();
            var capsule = dummy.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.height = 1.8f;
            capsule.radius = 0.3f;
            dummy.SetActive(false);

            var monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPath);
            var monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            monster.transform.SetPositionAndRotation(
                new Vector3(-18f, 0f, 1.6f),
                Quaternion.Euler(0f, 90f, 0f)
            );
            monster.SetActive(false);

            var navMesh = level.AddComponent<MonsterSandboxNavMesh>();
            var navData = new SerializedObject(navMesh);
            navData.FindProperty("_buildSize").vector3Value = new Vector3(60f, 20f, 30f);
            SerializedProperty activate = navData.FindProperty("_activateAfterBuild");
            activate.arraySize = 1;
            activate.GetArrayElementAtIndex(0).objectReferenceValue = monster;
            navData.ApplyModifiedPropertiesWithoutUndo();

            var networkObject = new GameObject("NetworkManager");
            networkObject.AddComponent<UnityTransport>();
            var network = networkObject.AddComponent<NetworkManager>();
            network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = networkObject.GetComponent<UnityTransport>(),
                // 빌드 목록에 없는 테스트 씬이라 씬 동기화를 끈다(켜 두면 Play 때 빌드 목록 추가 창이 뜬다).
                EnableSceneManagement = false,
            };
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath)
            );

            var harness = new GameObject(
                "SpiderCrabTestHarness"
            ).AddComponent<SpiderCrabGimmicksTestHarness>();
            var harnessData = new SerializedObject(harness);
            harnessData.FindProperty("_network").objectReferenceValue = network;
            harnessData.FindProperty("_monster").objectReferenceValue =
                monster.GetComponent<MonsterBrain>();
            harnessData.ApplyModifiedPropertiesWithoutUndo();

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.6f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var camera = new GameObject("Main Camera");
            camera.tag = "MainCamera";
            camera.AddComponent<Camera>();
            camera.AddComponent<AudioListener>();
            camera.transform.SetPositionAndRotation(
                new Vector3(-11f, 1.6f, -2.6f),
                Quaternion.Euler(-5f, 0f, 0f)
            );

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[SpiderCrabGimmicksTestBuilder] {ScenePath}를 만들었습니다.");
        }

        private static void Box(
            GameObject parent,
            string name,
            Vector3 center,
            Vector3 size,
            Material material
        )
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent.transform, false);
            box.transform.position = center;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void Waypoint(GameObject parent, string name, Vector3 position)
        {
            var waypoint = new GameObject(name);
            waypoint.transform.SetParent(parent.transform, false);
            waypoint.transform.position = position;
            waypoint.AddComponent<MonsterWaypoint>();
        }

        private static Material LoadOrCreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
            {
                return material;
            }

            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.45f, 0.45f, 0.47f));
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
