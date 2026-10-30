using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // Modular Horror Kit(유료 에셋)을 맵 생성기 6m 격자에 맞춘 모듈 프리팹과 예시 방을 만든다.
    // 다시 실행하면 같은 경로의 프리팹을 덮어쓰며 GUID는 유지된다.
    //
    // 크기 맞추기 (키트 원본 → 6m 격자)
    //   - 벽 8 x 8m → 0.75배 = 6 x 6m. 문 구멍(폭 2.6m, 가운데)은 1.95m가 되고 벽 가운데(3m)에 온다.
    //   - 바닥 10 x 10m → 가로세로 0.6배 = 6 x 6m. 두께는 그대로 둔다.
    //   - 문짝은 벽과 같은 0.75배라 구멍에 맞는다.
    //
    // 모듈 규칙은 기존 SciFi 킷 벽과 같다(생성기가 그대로 쓸 수 있게)
    //   - 벽: 기준점은 한쪽 끝 바닥, 로컬 +Z로 6m 뻗고 두께는 로컬 X 가운데. 문 중앙 = 기준점 + 회전 * (0, 0, 3).
    //   - 이름 앞부분으로 종류를 구분한다(Wall Plain / Wall Door / Wall DoorClosed / Wall Window).
    //   - 바닥: 기준점은 칸의 남서쪽 모서리, 윗면이 y = 0. 방 안에서는 "Floor Tile"로 시작하는 이름이어야 한다.
    //   - 천장: 바닥과 같은 칸에 아랫면이 벽 높이(6m)에 오게 놓는다. 위층 바닥(9m)과의 3m는 비워 둔다.
    public static class HorrorKitModuleBuilder
    {
        private const string OutputFolder = "Assets/_Project/Prefabs/Rooms/HorrorKit";
        private const string Kit = "Assets/ThirdParty/MODULAR_HORROR_ASSET";
        private const string KitPrefabs = Kit + "/Prefabs/";

        private const float Tile = 6f;
        private const float WallScale = 0.75f;
        private const float FloorScale = 0.6f;
        private const float WallHeight = 8f * WallScale;

        // 문 벽 구멍(6m 격자 기준으로 잰 값). 벽 가운데 z 2~4m, 높이 2.81m, 벽 두께 0.08m.
        private const float DoorHoleStart = 2f;
        private const float DoorHoleEnd = 4f;
        private const float DoorHoleTop = 2.81f;
        private const float WallThickness = 0.08f;

        // 모듈 이름은 생성기의 벽 종류 규칙을 따른다.
        private const string WallPlainName = "Wall Plain (Horror)";
        private const string WallDoorName = "Wall Door (Horror)";
        private const string WallDoorClosedName = "Wall DoorClosed (Horror)";
        private const string WallWindowName = "Wall Window (Horror)";
        private const string FloorName = "Floor Tile (Horror)";
        private const string CeilingName = "Ceiling (Horror)";

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build Horror Kit Modules")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Rooms", "HorrorKit");
            }

            var wallPlain = Save(BuildWall(WallPlainName, "Wall_Part"));
            var wallDoor = Save(BuildOpenDoorWall());
            var wallWindow = Save(BuildWall(WallWindowName, "Wall_Part_window"));
            var wallDoorClosed = Save(BuildClosedDoorWall());
            var floor = Save(BuildFloor(FloorName, "Floor_Part_Textures", 0f));
            var ceiling = Save(BuildFloor(CeilingName, "Concrete", WallHeight));

            var room = BuildSampleRoom(
                wallPlain,
                wallDoor,
                wallWindow,
                wallDoorClosed,
                floor,
                ceiling
            );
            Save(room);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HorrorKit] 모듈 6종과 예시 방을 {OutputFolder}에 만들었습니다.");
        }

        // ---------------------------------------------------------------- 모듈

        // 키트 벽은 기준점이 왼쪽 아래 모서리이고 +X로 뻗는다. Y축 -90도로 돌리면 +Z로 뻗는다.
        private static GameObject BuildWall(string name, string kitPrefab)
        {
            var root = new GameObject(name);
            var model = Place(root.transform, kitPrefab);
            model.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            model.transform.localScale = Vector3.one * WallScale;
            return root;
        }

        // 키트 문 벽의 충돌체는 모델 그대로라 문 구멍 바닥에 약 10cm 문지방 턱이 있다.
        // 플레이어가 덜컹거리고 NavMesh도 계단으로 읽으므로, 모델 충돌체를 끄고 양옆 벽과 구멍 위만 상자로 막는다.
        private static GameObject BuildOpenDoorWall()
        {
            var root = BuildWall(WallDoorName, "Wall_Part_SteelDoor");
            foreach (var meshCollider in root.GetComponentsInChildren<MeshCollider>())
            {
                meshCollider.enabled = false;
            }

            float upper = WallHeight - DoorHoleTop;
            AddWallBox(root, DoorHoleStart / 2f, DoorHoleStart, WallHeight / 2f, WallHeight);
            AddWallBox(
                root,
                (DoorHoleEnd + Tile) / 2f,
                Tile - DoorHoleEnd,
                WallHeight / 2f,
                WallHeight
            );
            AddWallBox(
                root,
                Tile / 2f,
                DoorHoleEnd - DoorHoleStart,
                DoorHoleTop + upper / 2f,
                upper
            );
            return root;
        }

        private static void AddWallBox(
            GameObject root,
            float centerZ,
            float length,
            float centerY,
            float height
        )
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, centerY, centerZ);
            box.size = new Vector3(WallThickness, height, length);
        }

        // 연결되지 않은 문 자리를 막는 벽. 문 벽 구멍에 닫힌 철문을 끼운다.
        private static GameObject BuildClosedDoorWall()
        {
            var root = BuildWall(WallDoorClosedName, "Wall_Part_SteelDoor");
            var door = Place(root.transform, "SteelDoor");
            door.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            door.transform.localScale = Vector3.one * WallScale;

            // 문짝 모델의 기준점이 가운데가 아니므로 실제 크기로 맞춘다: 가로 가운데는 벽 중앙, 아래는 바닥.
            var bounds = WorldBounds(door);
            door.transform.localPosition += new Vector3(
                -bounds.center.x,
                -bounds.min.y,
                Tile / 2f - bounds.center.z
            );
            return root;
        }

        // 키트 바닥은 기준점이 한 모서리이고 -X, +Z로 뻗는다. 칸의 남서쪽 모서리가 기준점이 되게 옮긴다.
        private static GameObject BuildFloor(string name, string materialName, float bottom)
        {
            var root = new GameObject(name);
            var model = Place(root.transform, "Floor_Part");
            model.transform.localScale = new Vector3(FloorScale, 1f, FloorScale);

            var bounds = WorldBounds(model);
            float targetY = bottom > 0f ? bottom - bounds.min.y : -bounds.max.y;
            model.transform.localPosition = new Vector3(-bounds.min.x, targetY, -bounds.min.z);

            var material = FindKitMaterial(materialName);
            if (material != null)
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterial = material;
                }
            }

            return root;
        }

        // ---------------------------------------------------------------- 예시 방

        // 2 x 2칸(12 x 12m). 생성기의 방 프리팹 규칙(Structure·Points·DoorPoint)을 따른다.
        // 서쪽 아래 칸에 열린 문, 북쪽 오른쪽 칸에 문 자리(생성기가 연결 못 하면 닫힌 문으로 바꾸는 자리), 동쪽에 창문 벽.
        private static GameObject BuildSampleRoom(
            GameObject wallPlain,
            GameObject wallDoor,
            GameObject wallWindow,
            GameObject wallDoorClosed,
            GameObject floor,
            GameObject ceiling
        )
        {
            var root = new GameObject("HK_SampleRoom_A");
            var structure = Group(root.transform, "Structure");
            var props = Group(root.transform, "Props");
            var lights = Group(root.transform, "Lights");
            var points = Group(root.transform, "Points");

            for (int x = 0; x < 2; x++)
            {
                for (int z = 0; z < 2; z++)
                {
                    var cell = new Vector3(x * Tile, 0f, z * Tile);
                    Instance(structure, floor, cell, 0f).name = $"Floor Tile ({x}-{z})";
                    Instance(structure, ceiling, cell, 0f).name = $"Ceiling ({x}-{z})";
                }
            }

            // 서쪽(x=0)과 동쪽(x=12)은 방향 0, 남쪽(z=0)과 북쪽(z=12)은 방향 90.
            Instance(structure, wallDoor, new Vector3(0f, 0f, 0f), 0f).name =
                "Wall Door (DoorPoint_01)";
            Instance(structure, wallPlain, new Vector3(0f, 0f, 6f), 0f).name = "Wall Plain";
            Instance(structure, wallPlain, new Vector3(12f, 0f, 0f), 0f).name = "Wall Plain";
            Instance(structure, wallWindow, new Vector3(12f, 0f, 6f), 0f).name = "Wall Window";
            Instance(structure, wallPlain, new Vector3(0f, 0f, 0f), 90f).name = "Wall Plain";
            Instance(structure, wallPlain, new Vector3(6f, 0f, 0f), 90f).name = "Wall Plain";
            Instance(structure, wallPlain, new Vector3(0f, 0f, 12f), 90f).name = "Wall Plain";
            Instance(structure, wallDoor, new Vector3(6f, 0f, 12f), 90f).name =
                "Wall Door (DoorPoint_02)";

            Marker(points, "DoorPoint_01", new Vector3(0f, 0f, 3f), -90f);
            Marker(points, "DoorPoint_02", new Vector3(9f, 0f, 12f), 0f);
            Marker(points, "MissionSpawnPoint_01", new Vector3(6f, 0f, 1.2f), 0f);
            Marker(points, "ItemSpawnPoint_01", new Vector3(10.5f, 0f, 1.5f), 0f);
            Marker(points, "MonsterSpawnPoint_01", new Vector3(6f, 0f, 6f), 0f);

            // 소품 몇 개로 분위기만 보여 준다. 키트 소품은 실제 크기 그대로 둔다.
            PlaceProp(props, "SteelBox", new Vector3(1.2f, 0f, 9f), 90f);
            PlaceProp(props, "Electrical_panel", new Vector3(11.65f, 0f, 2.5f), -90f);
            PlaceProp(props, "plastic barrel", new Vector3(10.8f, 0f, 10.8f), 0f);
            PlaceProp(props, "plastic barrel", new Vector3(9.9f, 0f, 11f), 35f);
            PlaceProp(props, "Rack", new Vector3(3f, 0f, 11.4f), 0f);

            foreach (var spot in new[] { new Vector3(3f, 0f, 3f), new Vector3(9f, 0f, 9f) })
            {
                var lamp = PlaceProp(lights, "Fluorescent_lamp", spot, 0f);
                var bounds = WorldBounds(lamp);
                lamp.transform.localPosition += Vector3.up * (WallHeight - 0.05f - bounds.max.y);
                PointLight(lights, spot + Vector3.up * (WallHeight - 0.6f));
            }

            return root;
        }

        // ---------------------------------------------------------------- 도우미

        private static GameObject Save(GameObject root)
        {
            string path = $"{OutputFolder}/{root.name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject Place(Transform parent, string kitPrefab)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                KitPrefabs + kitPrefab + ".prefab"
            );
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        private static GameObject PlaceProp(
            Transform parent,
            string kitPrefab,
            Vector3 position,
            float yaw
        )
        {
            var go = Place(parent, kitPrefab);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // 키트 소품의 기준점은 제각각이라 아랫면을 바닥(position.y)에 맞춘다.
            var bounds = WorldBounds(go);
            go.transform.localPosition = position + Vector3.up * -bounds.min.y;
            return go;
        }

        private static GameObject Instance(
            Transform parent,
            GameObject module,
            Vector3 position,
            float yaw
        )
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(module, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static void Marker(Transform parent, string name, Vector3 position, float yaw)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = position;
            marker.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void PointLight(Transform parent, Vector3 position)
        {
            var light = new GameObject("PointLight").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = new Color(0.85f, 0.95f, 1f);
            light.intensity = 3f;
            light.range = 9f;
            light.shadows = LightShadows.None;
        }

        // 부모 기준이 아니라 월드 기준이다. 모든 모듈은 원점에서 만들기 때문에 같은 값이 된다.
        private static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static Material FindKitMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{name} t:Material", new[] { Kit }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(
                    AssetDatabase.GUIDToAssetPath(guid)
                );
                if (material != null && material.name == name)
                {
                    return material;
                }
            }

            Debug.LogWarning(
                $"[HorrorKit] 키트에서 머티리얼 {name}을 찾지 못해 기본 머티리얼을 둡니다."
            );
            return null;
        }
    }
}
