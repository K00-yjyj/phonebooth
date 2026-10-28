using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // Modular Horror Kit 부품으로 계단실(Stairwell_A, 2 x 2칸 = 12 x 12m, 2개 층)을 새로 짓는다.
    // 문 자리는 기존 SciFi 계단실과 같아서 생성기가 똑같이 연결한다. Build Horror Kit Modules를 먼저 실행해야 한다.
    //
    // 동선 (방 기준, x 서→동, z 남→북)
    //   1층 문(북쪽 x 3) → 동쪽 벽을 따라 남쪽으로 오르는 계단 1 → 남동쪽 중간 층계참(4.5m)
    //   → 남쪽 벽을 따라 서쪽으로 오르는 계단 2 → 서쪽 위층 층계참(9m) → 2층 문(서쪽 z 3)
    // 키트 계단(Steel_ladder)은 1.85m 폭에 8.2m 동안 4.85m 오른다. 방에 맞게 7m 동안 4.5m 오르도록 줄였다(약 34도).
    // 오르는 면이 매끈한 경사 충돌체라 플레이어(경사 45도)와 괴물 NavMesh(경사 45도) 모두 다닐 수 있다.
    public static class HorrorKitStairwellBuilder
    {
        public const string RoomName = "Stairwell_A";

        private const string OutputPath =
            "Assets/_Project/Prefabs/Rooms/HorrorKit/Rooms/Stairwell_A.prefab";
        private const string ModuleFolder = "Assets/_Project/Prefabs/Rooms/HorrorKit/";
        private const string KitPrefabs = "Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/";

        private const float Tile = 6f;
        private const float FloorHeight = 9f;
        private const float WallHeight = 6f;
        private const float MidHeight = 4.5f;
        private const float SlabThickness = 0.1f; // 바닥·천장 모듈 두께

        // 키트 계단의 걷는 면 높이(4.85m)에서 4.5m를 오르도록 줄이고, 첫 단 턱이 낮아지게 0.1m 묻는다.
        private const float StairSink = 0.1f;
        private const float StairRiseScale = (MidHeight + StairSink) / 4.85f;
        private const float StairRun = 7f;

        // 층계참 범위
        private const float MidLandingMinX = 9.6f;
        private const float MidLandingMaxZ = 3.65f;
        private const float TopLandingMaxX = 3.4f;

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build Horror Kit Stairwell")]
        public static void Build()
        {
            var wallPlain = LoadModule("Wall Plain (Horror)");
            var wallDoor = LoadModule("Wall Door (Horror)");
            var floor = LoadModule("Floor Tile (Horror)");
            var ceiling = LoadModule("Ceiling (Horror)");
            if (wallPlain == null || wallDoor == null || floor == null || ceiling == null)
            {
                Debug.LogError(
                    "[HorrorKit] 모듈이 없습니다. Build Horror Kit Modules를 먼저 실행하세요."
                );
                return;
            }

            var root = new GameObject(RoomName);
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
                    // 천장 모듈은 아랫면이 기준점 +6m이고 두께가 0.1m다. 위층 방 바닥판(17.9~18m)과 겹치면
                    // 그 방 바닥 위로 10cm 턱이 솟으므로, 윗면이 17.9m에 오도록 바닥판 두께 둘만큼 내린다.
                    Instance(
                        structure,
                        ceiling,
                        cell + Vector3.up * (2 * FloorHeight - WallHeight - 2 * SlabThickness),
                        0f
                    ).name = $"Ceiling ({x}-{z})";
                }
            }

            BuildWalls(structure, wallPlain, wallDoor);
            BuildStairs(structure);
            BuildRails(props);
            BuildLights(lights);

            Marker(points, "DoorPoint_01", new Vector3(3f, 0f, 12f), 0f);
            Marker(points, "DoorPoint_02", new Vector3(0f, FloorHeight, 3f), 270f);
            Marker(points, "ItemSpawnPoint_01", new Vector3(11f, MidHeight, 2.5f), 0f);

            PrefabUtility.SaveAsPrefabAsset(root, OutputPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HorrorKit] 계단실을 {OutputPath}에 만들었습니다.");
        }

        // 두 층의 벽(각 6m)과 그 위 3m 띠로 18m를 막는다. 문은 1층 북쪽 서편, 2층 서쪽 남편.
        private static void BuildWalls(
            Transform structure,
            GameObject wallPlain,
            GameObject wallDoor
        )
        {
            for (int level = 0; level < 2; level++)
            {
                float y = level * FloorHeight;
                for (int i = 0; i < 2; i++)
                {
                    float along = i * Tile;
                    bool westDoor = level == 1 && i == 0;
                    bool northDoor = level == 0 && i == 0;
                    Wall(
                        structure,
                        westDoor ? wallDoor : wallPlain,
                        new Vector3(0f, y, along),
                        0f,
                        westDoor
                    );
                    Wall(structure, wallPlain, new Vector3(2 * Tile, y, along), 0f, false);
                    Wall(structure, wallPlain, new Vector3(along, y, 0f), 90f, false);
                    Wall(
                        structure,
                        northDoor ? wallDoor : wallPlain,
                        new Vector3(along, y, 2 * Tile),
                        90f,
                        northDoor
                    );
                }
            }

            // 띠도 Structure 아래에 붙으므로, 붙이기 전에 벽 목록을 먼저 떠 둔다.
            // 돌면서 붙이면 새 띠(이름이 Wall로 시작)에도 띠를 붙이며 끝없이 늘어난다.
            var walls = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in structure)
            {
                if (child.name.StartsWith("Wall"))
                {
                    walls.Add(child);
                }
            }

            foreach (var wall in walls)
            {
                var strip = (GameObject)PrefabUtility.InstantiatePrefab(wallPlain, structure);
                strip.name = "Wall Upper";
                strip.transform.localPosition = wall.localPosition + Vector3.up * WallHeight;
                strip.transform.localRotation = wall.localRotation;
                strip.transform.localScale = new Vector3(
                    1f,
                    (FloorHeight - WallHeight) / WallHeight,
                    1f
                );
            }
        }

        private static void Wall(
            Transform parent,
            GameObject module,
            Vector3 position,
            float yaw,
            bool door
        )
        {
            Instance(parent, module, position, yaw).name = door ? "Wall Door" : "Wall Plain";
        }

        private static void BuildStairs(Transform structure)
        {
            // 계단 1: 동쪽 벽을 따라 북 → 남으로 오른다(키트 계단은 +Z로 오르므로 180도).
            // 첫 단 앞에 1.4m를 비워 북쪽 벽에 막히지 않고 돌아 올라설 수 있게 한다(괴물 반경 0.5m 포함).
            var first = Kit(structure, "Steel_ladder", 180f, StairScale());
            first.name = "Stairs (Ground to Mid)";
            Align(first, maxX: 2 * Tile - 0.1f, maxZ: 2 * Tile - 1.4f, minY: -StairSink);

            // 계단 2: 남쪽 벽을 따라 동 → 서로 오른다(270도). 걷는 면은 모델 끝보다 약 0.4m 안쪽에서 시작하므로
            // 모델을 층계참 안으로 0.5m 들여 걷는 면이 층계참에 겹치게 한다.
            var second = Kit(structure, "Steel_ladder", 270f, StairScale());
            second.name = "Stairs (Mid to Top)";
            Align(second, maxX: MidLandingMinX + 0.5f, minZ: 0.2f, minY: MidHeight - StairSink);

            Landing(
                structure,
                "Landing (Mid)",
                MidLandingMinX,
                2 * Tile,
                0f,
                MidLandingMaxZ,
                MidHeight
            );
            Landing(structure, "Landing (Top)", 0f, TopLandingMaxX, 0f, Tile, FloorHeight);

            // 키트 계단은 디딤판 사이가 뚫려 있고 난간 기둥이 걸려 괴물 NavMesh가 계단 중간에서 끊긴다.
            // 키트 계단의 충돌체는 지워 겉모습만 남기고, 걷는 선을 따라 보이지 않는 경사판과 옆 막이를 깐다.
            // 플레이어와 괴물이 같은 면으로 오른다.
            foreach (var stairs in new[] { first, second })
            {
                foreach (var collider in stairs.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(collider);
                }
            }

            Ramp(
                structure,
                "Stairs Ramp (Ground to Mid)",
                new Vector3(10.98f, 0f, 10.4f),
                new Vector3(10.98f, MidHeight, MidLandingMaxZ)
            );
            Ramp(
                structure,
                "Stairs Ramp (Mid to Top)",
                new Vector3(9.9f, MidHeight, 1.125f),
                new Vector3(TopLandingMaxX, FloorHeight, 1.125f)
            );
        }

        // 아래 끝에서 위 끝까지 윗면이 이어지는 얇은 경사판과, 난간 대신 떨어지지 않게 막는 양옆 막이.
        // 계단 난간 안쪽 폭(1.7m)에 맞춘다. 양 끝은 비워 위아래로 드나든다.
        private static void Ramp(Transform parent, string name, Vector3 low, Vector3 high)
        {
            const float Thickness = 0.1f;
            const float Width = 1.7f;
            const float GuardHeight = 1.1f;
            var ramp = new GameObject(name);
            ramp.transform.SetParent(parent, false);
            var run = high - low;
            ramp.transform.localRotation = Quaternion.LookRotation(run.normalized, Vector3.up);
            ramp.transform.localPosition =
                (low + high) / 2f - ramp.transform.localRotation * Vector3.up * (Thickness / 2f);
            ramp.AddComponent<BoxCollider>().size = new Vector3(Width, Thickness, run.magnitude);

            // 옆 막이는 경사를 따라 기울어 있어서 양 끝에서 윗부분이 바닥·층계참 위로 튀어나와 드나드는 길을 막는다.
            // 양 끝 1m씩 줄인다. 끝 쪽은 바닥 높이이거나 옆이 층계참이라 떨어질 곳이 없다.
            const float GuardTrim = 1f;
            foreach (float side in new[] { -1f, 1f })
            {
                var guard = ramp.AddComponent<BoxCollider>();
                guard.center = new Vector3(
                    side * (Width / 2f + 0.05f),
                    (Thickness + GuardHeight) / 2f,
                    0f
                );
                guard.size = new Vector3(0.1f, GuardHeight, run.magnitude - 2f * GuardTrim);
            }
        }

        // 폭은 그대로, 높이·길이만 줄인다.
        private static Vector3 StairScale()
        {
            return new Vector3(1f, StairRiseScale, StairRun / 8.24f);
        }

        // 키트 발판(3.58 x 9.1m)을 층계참 크기로 늘이고 윗면을 지정 높이에 맞춘다.
        private static void Landing(
            Transform parent,
            string name,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float top
        )
        {
            var go = Kit(
                parent,
                "Steel_platform ",
                0f,
                new Vector3((maxX - minX) / 3.58f, 1f, (maxZ - minZ) / 9.1f)
            );
            go.name = name;
            var bounds = WorldBounds(go);
            go.transform.localPosition += new Vector3(
                (minX + maxX) / 2f - bounds.center.x,
                top - bounds.max.y,
                (minZ + maxZ) / 2f - bounds.center.z
            );
        }

        // 층계참의 열린 가장자리 난간. 계단이 닿는 쪽은 비운다.
        private static void BuildRails(Transform props)
        {
            Rail(
                props,
                new Vector3(MidLandingMinX, MidHeight, (2.15f + MidLandingMaxZ) / 2f),
                90f,
                MidLandingMaxZ - 2.15f
            );
            Rail(
                props,
                new Vector3(TopLandingMaxX, FloorHeight, (2.15f + Tile) / 2f),
                90f,
                Tile - 2.15f
            );
            Rail(props, new Vector3(TopLandingMaxX / 2f, FloorHeight, Tile), 0f, TopLandingMaxX);
        }

        private static void Rail(Transform parent, Vector3 center, float yaw, float length)
        {
            var go = Kit(parent, "Steel_fencing", yaw, new Vector3(length / 4.02f, 1f, 1f));
            var bounds = WorldBounds(go);
            go.transform.localPosition += new Vector3(
                center.x - bounds.center.x,
                center.y - bounds.min.y,
                center.z - bounds.center.z
            );
        }

        private static void BuildLights(Transform lights)
        {
            var spots = new[]
            {
                (new Vector3(6f, 4.5f, 11.8f), 180f),
                (new Vector3(11.8f, 7.5f, 2.5f), 270f),
                (new Vector3(0.2f, 13f, 4.5f), 90f),
            };
            foreach (var (position, yaw) in spots)
            {
                var lamp = Kit(lights, "Wall_lamp", yaw, Vector3.one);
                lamp.transform.localPosition = position;
                var light = new GameObject("PointLight").AddComponent<Light>();
                light.transform.SetParent(lights, false);
                light.transform.localPosition =
                    position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.6f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.85f, 0.6f);
                light.intensity = 2.5f;
                light.range = 10f;
                light.shadows = LightShadows.None;
            }
        }

        // 키트 부품은 기준점이 제각각이라 실제 크기로 한쪽 끝을 맞춘다. 지정하지 않은 축은 그대로 둔다.
        private static void Align(
            GameObject go,
            float? maxX = null,
            float? minZ = null,
            float? maxZ = null,
            float? minY = null
        )
        {
            var bounds = WorldBounds(go);
            var shift = Vector3.zero;
            if (maxX.HasValue)
            {
                shift.x = maxX.Value - bounds.max.x;
            }

            if (minZ.HasValue)
            {
                shift.z = minZ.Value - bounds.min.z;
            }
            else if (maxZ.HasValue)
            {
                shift.z = maxZ.Value - bounds.max.z;
            }

            if (minY.HasValue)
            {
                shift.y = minY.Value - bounds.min.y;
            }

            go.transform.localPosition += shift;
        }

        private static GameObject Kit(Transform parent, string name, float yaw, Vector3 scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabs + name + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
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

        private static GameObject LoadModule(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(ModuleFolder + name + ".prefab");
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

        // 방을 원점에서 만들기 때문에 월드 경계가 곧 방 기준 좌표다.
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
    }
}
