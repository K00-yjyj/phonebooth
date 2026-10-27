using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // Modular Horror Kit 부품으로 SciFi 원본이 없는 새 방(긴 복도·실험실·창고 홀)을 짓고 RoomCatalog_Horror에 넣는다.
    // 넓어진 맵이 같은 방으로만 채워지지 않게 하고, 문이 2개 이상이라 생성기가 구역·고리를 이을 때도 쓴다.
    // Build Horror Kit Modules를 먼저 실행해야 한다. 이미 있는 방은 손으로 다듬었을 수 있어 덮어쓰지 않는다.
    // 다시 지으려면 프리팹을 지운 뒤 실행한다.
    //
    // 방 프리팹 약속은 TempMapGenerator 머리말과 같다(6m 격자, 남서쪽 바닥 모서리 기준, 이름 규칙).
    // 벽 기준점: 서·동쪽 벽은 회전 0으로 z축을 따라 6m, 남·북쪽 벽은 회전 90으로 x축을 따라 6m 뻗는다.
    public static class HorrorKitExtraRoomBuilder
    {
        private const string ModuleFolder = "Assets/_Project/Prefabs/Rooms/HorrorKit/";
        private const string OutputFolder = ModuleFolder + "Rooms/";
        private const string CatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string HorrorProps = "Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/";
        private const string SciFiProps = "Assets/ThirdParty/SciFiWarehouseKit/Prefabs/";

        private const float Tile = 6f;

        private enum Side
        {
            West,
            East,
            South,
            North,
        }

        private sealed class Spec
        {
            public string Name;
            public int Width;
            public int Depth;
            public float Weight = 1f;
            public int MaxPerMap;
            public (Side Side, int Index)[] Doors;
            public (string Path, Vector3 Position, float Yaw, float Scale)[] Props;
            public Vector3[] Lights;
            public Color LightColor;
            public float LightRange;
            public float LightIntensity;
            public LightShadows Shadows;
            public (string Name, Vector3 Position, float Yaw)[] Points;
        }

        // 벽에 거는 소품은 +z가 벽 바깥(방 안)을 본다. 서쪽 벽 90, 동쪽 벽 270, 북쪽 벽 180도로 돌린다.
        private static readonly Spec[] _specs =
        {
            new Spec
            {
                Name = "LongCorridor_A",
                Width = 1,
                Depth = 4,
                Doors = new[] { (Side.South, 0), (Side.North, 0), (Side.West, 1), (Side.East, 2) },
                Props = new[]
                {
                    (HorrorProps + "Wall_lamp.prefab", new Vector3(0f, 4f, 3f), 90f, 1f),
                    (HorrorProps + "Wall_lamp.prefab", new Vector3(6f, 4f, 9f), 270f, 1f),
                    (HorrorProps + "Wall_lamp.prefab", new Vector3(0f, 4f, 15f), 90f, 1f),
                    (HorrorProps + "Wall_lamp.prefab", new Vector3(6f, 4f, 21f), 270f, 1f),
                    (
                        SciFiProps + "Structures/Structure Props/Exit Sign.prefab",
                        new Vector3(3f, 5.2f, 0f),
                        270f,
                        1f
                    ),
                    (HorrorProps + "Bulletin_board.prefab", new Vector3(0.05f, 2f, 21f), 90f, 1f),
                    (HorrorProps + "Bucket.prefab", new Vector3(5.2f, 0f, 1f), 0f, 1f),
                    (HorrorProps + "plastic barrel.prefab", new Vector3(0.9f, 0f, 23f), 0f, 1f),
                    (
                        SciFiProps + "Props/Misc Props/Fire Extinguisher.prefab",
                        new Vector3(6f, 0f, 4f),
                        180f,
                        1f
                    ),
                },
                Lights = new[]
                {
                    new Vector3(0.8f, 4f, 3f),
                    new Vector3(5.2f, 4f, 9f),
                    new Vector3(0.8f, 4f, 15f),
                    new Vector3(5.2f, 4f, 21f),
                },
                LightColor = new Color(0.85f, 0.92f, 1f),
                LightRange = 6f,
                LightIntensity = 0.7f,
                Shadows = LightShadows.None,
                Points = new[]
                {
                    ("TelephoneSpawnPoint_01", new Vector3(5.2f, 0f, 21.5f), 270f),
                    ("ItemSpawnPoint_01", new Vector3(0.9f, 0f, 2f), 0f),
                    ("MonsterSpawnPoint_01", new Vector3(3f, 0f, 14f), 180f),
                },
            },
            new Spec
            {
                Name = "Lab_A",
                Width = 2,
                Depth = 3,
                MaxPerMap = 2,
                Doors = new[] { (Side.South, 0), (Side.North, 1) },
                Props = new[]
                {
                    (HorrorProps + "Giant_flask.prefab", new Vector3(6f, 0f, 10.5f), 0f, 0.5f),
                    (HorrorProps + "Rack.prefab", new Vector3(0.5f, 0f, 5f), 90f, 1f),
                    (HorrorProps + "Rack.prefab", new Vector3(0.5f, 0f, 12f), 90f, 1f),
                    (HorrorProps + "Glass_vial.prefab", new Vector3(8.2f, 0f, 7.4f), 0f, 1f),
                    (HorrorProps + "Glass_bottle.prefab", new Vector3(8.7f, 0f, 7.9f), 0f, 1f),
                    (HorrorProps + "Glass_bottle.prefab", new Vector3(3.6f, 0f, 13.6f), 0f, 1f),
                    (HorrorProps + "Stool.prefab", new Vector3(3f, 0f, 6f), 0f, 1f),
                    (HorrorProps + "Stool.prefab", new Vector3(9.5f, 0f, 14f), 0f, 1f),
                    (HorrorProps + "Plastic_container.prefab", new Vector3(10.8f, 0f, 4f), 0f, 1f),
                    (HorrorProps + "Сabinet.prefab", new Vector3(11.4f, 0f, 14.5f), 270f, 1f),
                    (HorrorProps + "Bulletin_board.prefab", new Vector3(3f, 2f, 17.95f), 180f, 1f),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(6f, 5.4f, 4.5f),
                        0f,
                        1f
                    ),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(6f, 5.4f, 15f),
                        0f,
                        1f
                    ),
                },
                Lights = new[] { new Vector3(6f, 5.4f, 4.5f), new Vector3(6f, 5.4f, 15f) },
                // 실험실은 다른 방보다 차갑고 푸르스름하게 둔다.
                LightColor = new Color(0.8f, 1f, 0.9f),
                LightRange = 7f,
                LightIntensity = 0.8f,
                Shadows = LightShadows.Soft,
                Points = new[]
                {
                    ("MissionSpawnPoint_01", new Vector3(11.3f, 0f, 9f), 90f),
                    ("ItemSpawnPoint_01", new Vector3(0.9f, 0f, 16.8f), 0f),
                    ("ItemSpawnPoint_02", new Vector3(11f, 0f, 1.2f), 0f),
                    ("MonsterSpawnPoint_01", new Vector3(3f, 0f, 9f), 0f),
                },
            },
            new Spec
            {
                Name = "StorageHall_A",
                Width = 3,
                Depth = 3,
                Weight = 0.8f,
                MaxPerMap = 2,
                Doors = new[] { (Side.South, 1), (Side.North, 1), (Side.West, 1), (Side.East, 1) },
                Props = new[]
                {
                    (HorrorProps + "SteelBox.prefab", new Vector3(4.5f, 0f, 13.2f), 0f, 1f),
                    (HorrorProps + "SteelBox.prefab", new Vector3(13f, 0f, 3.5f), 0f, 1f),
                    (HorrorProps + "plastic barrel.prefab", new Vector3(16.6f, 0f, 4.6f), 0f, 1f),
                    (HorrorProps + "plastic barrel.prefab", new Vector3(15.4f, 0f, 5.6f), 0f, 1f),
                    (HorrorProps + "plastic barrel.prefab", new Vector3(16.8f, 0f, 6.1f), 0f, 1f),
                    (HorrorProps + "Сargo_trolley.prefab", new Vector3(9f, 0f, 12f), 0f, 1f),
                    (
                        HorrorProps + "Plastic_container.prefab",
                        new Vector3(3.5f, 0f, 3.5f),
                        30f,
                        1f
                    ),
                    (HorrorProps + "Rack.prefab", new Vector3(4f, 0f, 17.4f), 0f, 1f),
                    (HorrorProps + "Bucket.prefab", new Vector3(5.2f, 0f, 9f), 0f, 1f),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(4.5f, 5.4f, 4.5f),
                        0f,
                        1f
                    ),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(13.5f, 5.4f, 4.5f),
                        0f,
                        1f
                    ),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(4.5f, 5.4f, 13.5f),
                        0f,
                        1f
                    ),
                    (
                        SciFiProps + "Props/Misc Props/Hanging Light.prefab",
                        new Vector3(13.5f, 5.4f, 13.5f),
                        0f,
                        1f
                    ),
                },
                Lights = new[]
                {
                    new Vector3(4.5f, 5.4f, 4.5f),
                    new Vector3(13.5f, 5.4f, 4.5f),
                    new Vector3(4.5f, 5.4f, 13.5f),
                    new Vector3(13.5f, 5.4f, 13.5f),
                },
                LightColor = new Color(1f, 0.92f, 0.8f),
                LightRange = 7f,
                LightIntensity = 0.8f,
                Shadows = LightShadows.Soft,
                Points = new[]
                {
                    ("TelephoneSpawnPoint_01", new Vector3(17.2f, 0f, 15.5f), 270f),
                    ("MissionSpawnPoint_01", new Vector3(0.7f, 0f, 3f), 270f),
                    ("ItemSpawnPoint_01", new Vector3(16.5f, 0f, 1.2f), 0f),
                    ("ItemSpawnPoint_02", new Vector3(1.2f, 0f, 16.8f), 0f),
                    ("MonsterSpawnPoint_01", new Vector3(9f, 0f, 7f), 0f),
                },
            },
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build Horror Kit Extra Rooms")]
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

            var built = new List<GameObject>();
            foreach (var spec in _specs)
            {
                string path = OutputFolder + spec.Name + ".prefab";
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null)
                {
                    Debug.Log(
                        $"[HorrorKit] {spec.Name}은 이미 있어 그대로 둡니다. 다시 지으려면 지운 뒤 실행하세요."
                    );
                    built.Add(existing);
                    continue;
                }

                var root = BuildRoom(spec, wallPlain, wallDoor, floor, ceiling);
                built.Add(PrefabUtility.SaveAsPrefabAsset(root, path));
                Object.DestroyImmediate(root);
                Debug.Log($"[HorrorKit] {spec.Name}을 {path}에 만들었습니다.");
            }

            Register(built);
            AssetDatabase.SaveAssets();
        }

        private static GameObject BuildRoom(
            Spec spec,
            GameObject wallPlain,
            GameObject wallDoor,
            GameObject floor,
            GameObject ceiling
        )
        {
            var root = new GameObject(spec.Name);
            var structure = Group(root.transform, "Structure");
            var props = Group(root.transform, "Props");
            var lights = Group(root.transform, "Lights");
            var points = Group(root.transform, "Points");

            for (int x = 0; x < spec.Width; x++)
            {
                for (int z = 0; z < spec.Depth; z++)
                {
                    var cell = new Vector3(x * Tile, 0f, z * Tile);
                    // 생성기가 "Floor Tile" 이름으로 방 크기를 잰다.
                    Instance(structure, floor, cell, 0f).name = "Floor Tile";
                    Instance(structure, ceiling, cell, 0f).name = "Ceiling Closed";
                }
            }

            BuildWalls(spec, structure, points, wallPlain, wallDoor);

            foreach (var (path, position, yaw, scale) in spec.Props)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[HorrorKit] {spec.Name}: 소품 {path}이 없어 건너뜁니다.");
                    continue;
                }

                var prop = Instance(props, prefab, position, yaw);
                prop.transform.localScale = Vector3.one * scale;
            }

            foreach (var position in spec.Lights)
            {
                var go = new GameObject("PointLight");
                go.transform.SetParent(lights, false);
                go.transform.localPosition = position;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = spec.LightColor;
                light.range = spec.LightRange;
                light.intensity = spec.LightIntensity;
                light.shadows = spec.Shadows;
            }

            foreach (var (name, position, yaw) in spec.Points)
            {
                Marker(points, name, position, yaw);
            }

            return root;
        }

        // 바깥 벽을 칸마다 하나씩 세우고, 문 자리는 문 벽과 그 가운데에서 바깥을 보는 DoorPoint를 둔다.
        private static void BuildWalls(
            Spec spec,
            Transform structure,
            Transform points,
            GameObject wallPlain,
            GameObject wallDoor
        )
        {
            int doorNumber = 0;
            foreach (Side side in System.Enum.GetValues(typeof(Side)))
            {
                bool alongZ = side == Side.West || side == Side.East;
                int count = alongZ ? spec.Depth : spec.Width;
                for (int i = 0; i < count; i++)
                {
                    float along = i * Tile;
                    Vector3 position = side switch
                    {
                        Side.West => new Vector3(0f, 0f, along),
                        Side.East => new Vector3(spec.Width * Tile, 0f, along),
                        Side.South => new Vector3(along, 0f, 0f),
                        _ => new Vector3(along, 0f, spec.Depth * Tile),
                    };
                    bool door = System.Array.IndexOf(spec.Doors, (side, i)) >= 0;
                    Instance(
                        structure,
                        door ? wallDoor : wallPlain,
                        position,
                        alongZ ? 0f : 90f
                    ).name = door ? "Wall Door" : "Wall Plain";
                    if (!door)
                    {
                        continue;
                    }

                    var center =
                        position + (alongZ ? Vector3.forward : Vector3.right) * (Tile / 2f);
                    float facing = side switch
                    {
                        Side.West => 270f,
                        Side.East => 90f,
                        Side.South => 180f,
                        _ => 0f,
                    };
                    Marker(points, $"DoorPoint_{++doorNumber:00}", center, facing);
                }
            }
        }

        // 방 목록과 등장 규칙에 없는 방만 덧붙인다. 이미 있는 항목의 값은 손으로 바꿨을 수 있어 그대로 둔다.
        private static void Register(List<GameObject> rooms)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[HorrorKit] {CatalogPath}이 없어 방 목록에 넣지 못했습니다.");
                return;
            }

            var serialized = new SerializedObject(catalog);
            var list = serialized.FindProperty("_rooms");
            var rules = serialized.FindProperty("_roomRules");
            for (int i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                if (!Contains(list, room))
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = room;
                }

                bool hasRule = false;
                for (int r = 0; r < rules.arraySize; r++)
                {
                    hasRule |=
                        rules
                            .GetArrayElementAtIndex(r)
                            .FindPropertyRelative("Room")
                            .objectReferenceValue == room;
                }

                if (!hasRule)
                {
                    rules.InsertArrayElementAtIndex(rules.arraySize);
                    var rule = rules.GetArrayElementAtIndex(rules.arraySize - 1);
                    rule.FindPropertyRelative("Room").objectReferenceValue = room;
                    rule.FindPropertyRelative("Weight").floatValue = _specs[i].Weight;
                    rule.FindPropertyRelative("MinPerMap").intValue = 0;
                    rule.FindPropertyRelative("MaxPerMap").intValue = _specs[i].MaxPerMap;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        private static bool Contains(SerializedProperty list, Object item)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item)
                {
                    return true;
                }
            }

            return false;
        }

        private static GameObject Instance(
            Transform parent,
            GameObject prefab,
            Vector3 position,
            float yaw
        )
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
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
    }
}
