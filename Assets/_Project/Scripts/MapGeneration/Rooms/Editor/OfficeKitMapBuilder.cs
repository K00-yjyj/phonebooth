using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // Office and Police Station 팩으로 맵 모듈과 방을 만든다. 호러 맵(RoomCatalog_Horror)의 방 배치를 그대로 두고
    // 벽·바닥·천장을 오피스 모듈로 바꾼 방과 RoomCatalog_Office를 만든다. 다시 실행하면 같은 경로를 덮어쓰고 GUID는 유지된다.
    //
    // 크기 맞추기
    //   - 키트 벽(W_6x 계열)은 6 x 3m라 6m 격자에 그대로 맞는다. 층 간격(9m)은 그대로 두고 천장을 4m에 단다.
    //     엘리베이터 문(3.2m)·층 표시등(3.6m)이 3m 천장을 뚫기 때문이다. 벽 위 1m는 민짜 벽을 뒤집어 붙여 몰딩이 위로 가게 한다.
    //   - 문은 쌍문 벽(구멍 폭 2m)만 쓴다. 홑문(1m)은 괴물 NavMesh(반지름 0.5m)가 지나가지 못한다.
    //   - 바닥·천장은 6 x 3m 판 둘로 한 칸을 채운다. 판 하나가 윗면은 바닥, 아랫면은 천장 재질이다.
    //
    // 방 바꾸기 (호러 방 → 오피스 방)
    //   - Structure 아래 벽·바닥·천장만 같은 자리에 오피스 모듈로 바꾸고, 이름은 그대로 둔다(생성기가 이름으로 종류를 구분한다).
    //   - 위아래가 트인 방(계단실처럼 Wall Upper가 있는 방)은 천장 높이를 두고 벽 위를 9m까지 채운다.
    //   - 공장 소품만 있는 일반 방은 소품을 지우고 천장 형광등을 단다. 가구는 카탈로그 잡동사니(오피스 가구)로 판마다 채운다.
    //   - 미션·엘리베이터가 걸린 방은 소품을 두고, 4m 천장보다 높이 달린 조명만 천장 아래로 내린다.
    public static class OfficeKitMapBuilder
    {
        private const string SourceCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string OutputCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_Office.asset";
        private const string ModuleFolder = "Assets/_Project/Prefabs/Rooms/OfficeKit";
        private const string RoomFolder = ModuleFolder + "/Rooms";
        private const string Kit = "Assets/ThirdParty/OfficeAndPoliceStation/";

        // TempMapGenerator와 같은 값이어야 한다.
        private const float Tile = 6f;
        private const float FloorHeight = 9f;

        private const float HorrorWallHeight = 6f;
        private const float KitWallHeight = 3f;
        private const float WallHeight = 4f;
        private const float SlabThickness = 0.1f;

        // 쌍문 벽(W_6x_DoorDouble) 구멍. 가운데 기준 폭 2m, 높이 2.3m.
        private const float DoorHoleWidth = 2f;
        private const float DoorHoleHeight = 2.3f;

        // 천장 아래 조명 높이와, 내려 다는 소품의 윗면 높이.
        private const float LightHeight = WallHeight - 0.5f;

        // 흰 벽·대리석 바닥이라 호러 맵과 같은 조명 세기면 훨씬 밝아 보인다. 원본 방 조명에 이 배율을 곱한다.
        private const float LightIntensityScale = 0.65f;
        private const float HangTop = WallHeight - 0.05f;
        private const float MinHangBottom = 2.3f;

        // 공장 소품만 있어 오피스 가구(잡동사니)로 채우는 방.
        private static readonly HashSet<string> _plainRooms = new HashSet<string>
        {
            "ControlRoom_A",
            "Corridor_A",
            "MachineRoom_A",
            "Passage_A",
            "Warehouse_A",
            "LongCorridor_A",
            "Lab_A",
            "StorageHall_A",
        };

        // 방마다 바닥 재질. 목록에 없는 방은 카펫이다.
        private static readonly Dictionary<string, string> _roomFloors = new Dictionary<
            string,
            string
        >
        {
            { "Corridor_A", TilesFloor },
            { "LongCorridor_A", TilesFloor },
            { "Passage_A", TilesFloor },
            { "GlassMazeRoom_A", TilesFloor },
            { "ElevatorEntry_A", MarbleFloor },
            { "ElevatorShaft_A", MarbleFloor },
            { "Stairwell_A", ConcreteFloor },
            { "Warehouse_A", ConcreteFloor },
            { "StorageHall_A", ConcreteFloor },
            { "ValveRoom_A", ConcreteFloor },
            { "ValveRoom_Mission", ConcreteFloor },
        };

        private const string CarpetFloor = "Floor_CarpetBlue";
        private const string TilesFloor = "Floor_Plastic_Tiles";
        private const string MarbleFloor = "Floor_Marble";
        private const string ConcreteFloor = "Floor_PaintedGrey";

        // 판마다 방에 흩어 놓는 가구. (키트 경로, 가중치, 아무 방향으로 돌릴지)
        private static readonly (string Path, float Weight, bool FreeRotation)[] _clutter =
        {
            ("Prefabs/Props/Furniture/Desk_metal", 1f, false),
            ("Prefabs/Props/Furniture/Table_office", 0.8f, false),
            ("Prefabs/Props/Furniture/Chair_office_leather", 1f, true),
            ("Prefabs/Props/Furniture/Chair_spinning", 0.8f, true),
            ("Prefabs/Props/Furniture/Cabinet_A", 0.5f, false),
            ("Prefabs/Props/Furniture/Bookshelf_A", 0.4f, false),
            ("Prefabs/Props/Furniture/Shelf_metal_tall", 0.4f, false),
            ("Prefabs/Props/Furniture/Lockers", 0.3f, false),
            ("Prefabs/Props/Furniture/Closet_A", 0.3f, false),
            ("Prefabs/Props/Furniture/Dresser_B", 0.4f, false),
            ("Prefabs/Props/Furniture/Couch_2seat", 0.2f, false),
            ("Prefabs/Props/Furniture/Table_meeting", 0.2f, false),
            ("Prefabs/Props/Storage_cardboard_box_A", 0.8f, false),
            ("Prefabs/Props/Storage_cardboard_box_C", 0.6f, false),
            ("Prefabs/Props/Storage_cardboardbox", 0.6f, true),
            ("Prefabs/Props/Plant_A", 0.5f, true),
            ("Prefabs/Props/Water_dispenser", 0.3f, true),
            ("Prefabs/Props/Trashcan_plastic", 0.5f, true),
            ("Prefabs/Props/Whiteboard_standing", 0.3f, false),
            ("Prefabs/Props/Bulletinboard_standing", 0.2f, false),
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build Office Kit Map")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(ModuleFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Rooms", "OfficeKit");
            }

            if (!AssetDatabase.IsValidFolder(RoomFolder))
            {
                AssetDatabase.CreateFolder(ModuleFolder, "Rooms");
            }

            var modules = new Modules
            {
                WallPlain = Save(BuildWall("Wall Plain (Office)", "W_6x")),
                WallDoor = Save(BuildWall("Wall Door (Office)", "W_6x_DoorDouble")),
                WallDoorClosed = Save(BuildClosedDoorWall()),
                WallWindow = Save(BuildWindowWall()),
                Ceiling = Save(BuildSlab("Ceiling (Office)", null, WallHeight)),
            };
            foreach (var floor in new[] { CarpetFloor, TilesFloor, MarbleFloor, ConcreteFloor })
            {
                modules.Floors[floor] = Save(BuildSlab($"Floor Tile (Office {floor})", floor, 0f));
            }

            var source = AssetDatabase.LoadAssetAtPath<RoomCatalog>(SourceCatalogPath);
            var rooms = new Dictionary<string, GameObject>();
            foreach (var room in source.Rooms)
            {
                if (room != null)
                {
                    rooms[room.name] = Convert(room, modules);
                }
            }

            WriteCatalog(source, rooms, modules);
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[OfficeKit] 모듈과 방 {rooms.Count}개, {OutputCatalogPath}를 만들었습니다."
            );
        }

        private sealed class Modules
        {
            public GameObject WallPlain;
            public GameObject WallDoor;
            public GameObject WallDoorClosed;
            public GameObject WallWindow;
            public GameObject Ceiling;
            public readonly Dictionary<string, GameObject> Floors =
                new Dictionary<string, GameObject>();
        }

        // ---------------------------------------------------------------- 모듈

        // 생성기 벽 규칙: 기준점은 한쪽 끝 바닥, 로컬 +Z로 6m 뻗고 두께는 로컬 X 가운데.
        // 키트 벽은 가운데가 기준점이고 +X로 뻗으므로 Y축 -90도로 돌린 뒤 실제 크기로 맞춘다.
        private static GameObject BuildWall(string name, string kitWall)
        {
            var root = new GameObject(name);
            var model = Group(root.transform, "Model");
            AddFaces(model, kitWall);
            FitToWallSlot(model);
            return root;
        }

        // 키트 벽은 앞면(+Z)만 그려져 뒤에서 보면 투명하다. 방 사이 벽은 생성기가 한 장만 남기므로
        // 등을 맞댄 두 장으로 양쪽 면을 만든다. 키트 벽면은 z = 0.05~0.13에 있어 그대로 맞대면 0.26m로 두꺼워진다.
        // 호러 벽과 같은 두께(0.08m)가 되게 면이 가운데서 0.04m에 오도록 들인다.
        private const float FaceInset = 0.09f;

        private static void AddFaces(Transform model, string kitWall)
        {
            foreach (float yaw in new[] { 0f, 180f })
            {
                var face = Group(model, "Face");
                face.localRotation = Quaternion.Euler(0f, yaw, 0f);
                face.localPosition = face.localRotation * (Vector3.back * FaceInset);
                KitPart(face, "Prefabs/Walls/" + kitWall, Vector3.zero, Quaternion.identity);
                AddUpperStrip(face);
            }
        }

        // 창문 벽은 맵 바깥쪽에도 놓여 유리 너머로 빈 하늘이 보인다. 유리 재질을 닫힌 블라인드로 바꿔 막는다.
        private static GameObject BuildWindowWall()
        {
            var root = BuildWall("Wall Window (Office)", "W_6x_Window_Large_A");
            var blinds = AssetDatabase.LoadAssetAtPath<Material>(
                $"{Kit}Materials/WindowBlinds.mat"
            );
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null && materials[i].name == "Glass")
                    {
                        materials[i] = blinds;
                    }
                }

                renderer.sharedMaterials = materials;
            }

            return root;
        }

        // 3m 벽 위 1m 띠. 민짜 벽을 위아래로 뒤집어 줄이면 아래 굽도리가 천장 몰딩이 된다.
        private static void AddUpperStrip(Transform model)
        {
            var strip = KitPart(
                model,
                "Prefabs/Walls/W_6x",
                Vector3.up * WallHeight,
                Quaternion.Euler(0f, 0f, 180f)
            );
            strip.name = "Upper Strip";
            strip.transform.localScale = new Vector3(
                1f,
                (WallHeight - KitWallHeight) / KitWallHeight,
                1f
            );
        }

        private static void FitToWallSlot(Transform model)
        {
            model.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var bounds = WorldBounds(model.gameObject);
            model.localPosition = new Vector3(
                -bounds.center.x,
                -bounds.min.y,
                Tile / 2f - bounds.center.z
            );
        }

        // 연결되지 않은 문 자리를 막는 벽. 쌍문 벽 구멍에 닫힌 철문 두 짝을 끼운다.
        // 키트 문짝은 경첩이 기준점이고 -X로 1m 뻗는다. 한 짝은 그대로, 한 짝은 반 바퀴 돌려 구멍(-1~1m)을 채운다.
        private static GameObject BuildClosedDoorWall()
        {
            var root = new GameObject("Wall DoorClosed (Office)");
            var model = Group(root.transform, "Model");
            AddFaces(model, "W_6x_DoorDouble");
            foreach (float yaw in new[] { 0f, 180f })
            {
                var leaf = KitPart(
                    model,
                    "Prefabs/Doors/Door_Metal_Gray",
                    Vector3.zero,
                    Quaternion.Euler(0f, yaw, 0f)
                );
                // 열리지 않는 문이라 키트 문 애니메이터는 뺀다.
                PrefabUtility.UnpackPrefabInstance(
                    leaf,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                foreach (var animator in leaf.GetComponentsInChildren<Animator>())
                {
                    Object.DestroyImmediate(animator);
                }

                // 두 면이 맞닿은 z = 0에 문짝 두께 가운데를 둔다.
                leaf.transform.localPosition += Vector3.back * WorldBounds(leaf).center.z;
            }

            // 두 문짝 충돌체가 가운데서 맞닿기만 해서, 문 한가운데로 쏜 레이(환풍구 후보의 벽 표면 찾기)가 사이로 빠진다.
            // 구멍 전체를 한 상자로 막는다.
            var hole = model.gameObject.AddComponent<BoxCollider>();
            hole.center = new Vector3(0f, DoorHoleHeight / 2f, 0f);
            hole.size = new Vector3(DoorHoleWidth, DoorHoleHeight, 0.1f);

            FitToWallSlot(model);
            return root;
        }

        // 바닥·천장 한 칸(6 x 6m). 기준점은 칸의 남서쪽 모서리이고 판의 면이 기준점 + height에 온다.
        // 키트 판은 두께가 없는 면이라 충돌체를 상자로 바꾼다. 바닥은 면 아래로, 천장은 면 위로 두께를 준다.
        private static GameObject BuildSlab(string name, string floorMaterial, float height)
        {
            var root = new GameObject(name);
            var material =
                floorMaterial != null
                    ? AssetDatabase.LoadAssetAtPath<Material>($"{Kit}Materials/{floorMaterial}.mat")
                    : null;

            // 키트 판(6 x 3m)은 기준점이 한 모서리이고 -X, -Z로 뻗는다.
            foreach (float z in new[] { Tile / 2f, Tile })
            {
                var part = KitPart(
                    root.transform,
                    "Prefabs/Floors_Ceilings/Floor_6x3",
                    new Vector3(Tile, height, z),
                    Quaternion.identity
                );
                PrefabUtility.UnpackPrefabInstance(
                    part,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                foreach (var collider in part.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(collider);
                }

                if (material != null)
                {
                    foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                    {
                        var materials = renderer.sharedMaterials;
                        materials[0] = material;
                        renderer.sharedMaterials = materials;
                    }
                }
            }

            var box = root.AddComponent<BoxCollider>();
            float side = floorMaterial != null ? -1f : 1f;
            box.center = new Vector3(Tile / 2f, height + side * SlabThickness / 2f, Tile / 2f);
            box.size = new Vector3(Tile, SlabThickness, Tile);
            return root;
        }

        // ---------------------------------------------------------------- 방

        private static GameObject Convert(GameObject source, Modules modules)
        {
            var room = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(
                room,
                PrefabUnpackMode.OutermostRoot,
                InteractionMode.AutomatedAction
            );
            room.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var structure = room.transform.Find("Structure");
            var parts = new List<Transform>();
            foreach (Transform child in structure)
            {
                parts.Add(child);
            }

            bool openStack = parts.Exists(p => p.name.StartsWith("Wall Upper"));
            var floor = modules.Floors[
                _roomFloors.TryGetValue(source.name, out var floorName) ? floorName : CarpetFloor
            ];
            var walls = new List<Transform>();
            foreach (var part in parts)
            {
                string kind = SourceName(part.gameObject);
                if (part.name.StartsWith("Wall Upper"))
                {
                    Object.DestroyImmediate(part.gameObject);
                }
                else if (kind.StartsWith("Floor Tile"))
                {
                    Replace(part, floor, part.localPosition, 0f);
                }
                else if (kind.StartsWith("Ceiling"))
                {
                    // 호러 천장 모듈은 아랫면이 기준점 +6m에 있다.
                    float bottom = part.localPosition.y + HorrorWallHeight;
                    if (!openStack)
                    {
                        float levelBase = Mathf.Floor((bottom - 0.01f) / FloorHeight) * FloorHeight;
                        bottom = levelBase + Mathf.Min(bottom - levelBase, WallHeight);
                    }

                    Replace(
                        part,
                        modules.Ceiling,
                        new Vector3(
                            part.localPosition.x,
                            bottom - WallHeight,
                            part.localPosition.z
                        ),
                        0f
                    );
                }
                else if (kind.StartsWith("Wall"))
                {
                    walls.Add(
                        Replace(
                            part,
                            WallModule(kind, modules),
                            part.localPosition,
                            part.localEulerAngles.y
                        )
                    );
                }
            }

            if (openStack)
            {
                foreach (var wall in walls)
                {
                    FillToNextFloor(structure, wall, modules.WallPlain);
                }
            }
            else if (_plainRooms.Contains(source.name))
            {
                FurnishPlainRoom(room.transform);
            }
            else
            {
                LowerHangingThings(room.transform);
            }

            foreach (var light in room.GetComponentsInChildren<Light>(true))
            {
                light.intensity *= LightIntensityScale;
            }

            string path = $"{RoomFolder}/{source.name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(room, path);
            Object.DestroyImmediate(room);
            return saved;
        }

        private static GameObject WallModule(string kind, Modules modules)
        {
            if (kind.StartsWith("Wall DoorClosed"))
            {
                return modules.WallDoorClosed;
            }

            if (kind.StartsWith("Wall Door"))
            {
                return modules.WallDoor;
            }

            if (kind.StartsWith("Wall Window"))
            {
                return modules.WallWindow;
            }

            return modules.WallPlain;
        }

        // 트인 방은 벽(4m) 위로 다음 층 바닥(9m)까지 민짜 벽을 세로로 늘여 막는다.
        private static void FillToNextFloor(
            Transform structure,
            Transform wall,
            GameObject wallPlain
        )
        {
            var filler = (GameObject)PrefabUtility.InstantiatePrefab(wallPlain, structure);
            filler.name = "Wall Upper";
            filler.transform.localPosition = wall.localPosition + Vector3.up * WallHeight;
            filler.transform.localRotation = wall.localRotation;
            filler.transform.localScale = new Vector3(
                1f,
                (FloorHeight - WallHeight) / WallHeight,
                1f
            );
        }

        // 공장 소품을 지우고, 조명 자리마다 천장 형광등을 단다. 가구는 생성기가 잡동사니로 놓는다.
        private static void FurnishPlainRoom(Transform room)
        {
            var props = room.Find("Props");
            if (props != null)
            {
                for (int i = props.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(props.GetChild(i).gameObject);
                }
            }
            else
            {
                props = Group(room, "Props");
            }

            var lights = room.Find("Lights");
            if (lights == null)
            {
                return;
            }

            foreach (var light in lights.GetComponentsInChildren<Light>())
            {
                var spot = light.transform.localPosition;
                float levelBase = LevelBase(spot.y);
                light.transform.localPosition = new Vector3(
                    spot.x,
                    levelBase + LightHeight,
                    spot.z
                );
                light.color = new Color(0.92f, 0.96f, 1f);

                var lamp = KitPart(
                    props,
                    "Prefabs/Props/Lamp_fluorescent_A",
                    Vector3.zero,
                    Quaternion.identity
                );
                var bounds = WorldBounds(lamp);
                lamp.transform.localPosition = new Vector3(
                    spot.x - bounds.center.x,
                    levelBase + WallHeight - bounds.max.y,
                    spot.z - bounds.center.z
                );
            }
        }

        // 천장을 뚫고 매달린 소품은 윗면을 천장 바로 아래로, 조명은 천장 아래로 내린다.
        // 바닥에 선 키 큰 소품(배관 등)은 그대로 둔다. 내리면 아랫면이 MinHangBottom보다 낮아지는 소품도
        // 그대로 둔다(천장 위에 숨거나 천장을 뚫는다). 내리면 괴물 NavMesh(키 2m)를 막아 방이 끊긴다.
        private static void LowerHangingThings(Transform room)
        {
            foreach (var groupName in new[] { "Lights", "Props" })
            {
                var group = room.Find(groupName);
                if (group == null)
                {
                    continue;
                }

                foreach (Transform item in group)
                {
                    if (item.GetComponentInChildren<Renderer>() == null)
                    {
                        float levelBase = LevelBase(item.localPosition.y);
                        if (item.localPosition.y - levelBase > LightHeight)
                        {
                            item.localPosition = new Vector3(
                                item.localPosition.x,
                                levelBase + LightHeight,
                                item.localPosition.z
                            );
                        }

                        continue;
                    }

                    var bounds = WorldBounds(item.gameObject);
                    float floor = LevelBase(bounds.min.y);
                    float bottom = bounds.min.y - floor;
                    float drop = bounds.max.y - floor - HangTop;
                    if (drop > 0f && bottom > 2f && bottom - drop >= MinHangBottom)
                    {
                        item.localPosition += Vector3.down * drop;
                    }
                }
            }
        }

        private static float LevelBase(float y)
        {
            return Mathf.Floor((y + 0.5f) / FloorHeight) * FloorHeight;
        }

        private static Transform Replace(
            Transform part,
            GameObject module,
            Vector3 position,
            float yaw
        )
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(module, part.parent);
            go.name = part.name;
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.SetSiblingIndex(part.GetSiblingIndex());
            Object.DestroyImmediate(part.gameObject);
            return go.transform;
        }

        // ---------------------------------------------------------------- 카탈로그

        // 호러 카탈로그를 처음 한 번 복사해 맵 종류·아이템 모델 등을 이어받고, 방·벽·잡동사니만 오피스 것으로 바꾼다.
        private static void WriteCatalog(
            RoomCatalog source,
            Dictionary<string, GameObject> rooms,
            Modules modules
        )
        {
            if (AssetDatabase.LoadAssetAtPath<RoomCatalog>(OutputCatalogPath) == null)
            {
                AssetDatabase.CopyAsset(SourceCatalogPath, OutputCatalogPath);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(OutputCatalogPath);
            var serialized = new SerializedObject(catalog);

            var list = serialized.FindProperty("_rooms");
            list.arraySize = source.Rooms.Count;
            for (int i = 0; i < source.Rooms.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = Office(
                    source.Rooms[i],
                    rooms
                );
            }

            var rules = serialized.FindProperty("_roomRules");
            for (int i = 0; i < rules.arraySize; i++)
            {
                var room = rules.GetArrayElementAtIndex(i).FindPropertyRelative("Room");
                room.objectReferenceValue = Office(source.RoomRules[i].Room, rooms);
            }

            // 창고는 선반을 지웠으므로 가구를 채운다. 미션 방은 계속 비운다.
            var noClutter = serialized.FindProperty("_noClutterRooms");
            var keep = new List<GameObject>();
            foreach (var room in source.NoClutterRooms)
            {
                if (room != null && !_plainRooms.Contains(room.name))
                {
                    keep.Add(Office(room, rooms));
                }
            }

            noClutter.arraySize = keep.Count;
            for (int i = 0; i < keep.Count; i++)
            {
                noClutter.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
            }

            var clutter = serialized.FindProperty("_clutter");
            clutter.arraySize = _clutter.Length;
            for (int i = 0; i < _clutter.Length; i++)
            {
                var entry = clutter.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Prefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit}{_clutter[i].Path}.prefab");
                entry.FindPropertyRelative("Weight").floatValue = _clutter[i].Weight;
                entry.FindPropertyRelative("FreeRotation").boolValue = _clutter[i].FreeRotation;
            }

            serialized.FindProperty("_closedDoorWall").objectReferenceValue =
                modules.WallDoorClosed;
            serialized.FindProperty("_plainWall").objectReferenceValue = modules.WallPlain;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Office(GameObject horror, Dictionary<string, GameObject> rooms)
        {
            return horror != null && rooms.TryGetValue(horror.name, out var office)
                ? office
                : horror;
        }

        // ---------------------------------------------------------------- 도우미

        private static GameObject Save(GameObject root)
        {
            string path = $"{ModuleFolder}/{root.name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject KitPart(
            Transform parent,
            string kitPath,
            Vector3 position,
            Quaternion rotation
        )
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit}{kitPath}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            return go;
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        // 원본 모듈 프리팹 이름. 방 안의 인스턴스 이름이 바뀌었어도 종류를 알 수 있다.
        private static string SourceName(GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            return source != null ? source.name : go.name;
        }

        // 모듈과 방은 원점에서 만들기 때문에 월드 경계가 곧 기준 좌표다.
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
