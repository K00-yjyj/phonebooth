using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // 기존 SciFi 방 프리팹은 그대로 두고, 같은 배치에 Modular Horror Kit 모듈을 입힌 새 방과 방 목록을 만든다.
    // 새 방은 원본과 같은 이름으로 HorrorKit/Rooms에 저장한다. 생성기가 시작 방·계단실 등을 이름으로 구분하기 때문이다.
    // 맵을 바꾸려면 TempMapGenerator의 Catalog를 RoomCatalog_Horror로 바꾸면 된다.
    //
    // 바꾸는 규칙 (Structure 아래만)
    //   - Floor Tile*: 같은 칸에 호러 바닥. 이름은 그대로(생성기가 방 크기를 이 이름으로 잰다).
    //   - Wall Plain / Door / DoorClosed / Fan / Window: 같은 위치·방향에 호러 벽. 이름은 그대로(생성기가 종류를 이름으로 구분한다).
    //   - Ceiling Closed: 층 바닥에서 6m보다 높으면 6m로 내린다. 엘리베이터 칸처럼 이미 낮은 천장은 그대로 둔다.
    //   - Pillar: 지운다. 6m 천장을 뚫고 올라가기 때문이다.
    //   - 그 밖(계단 통로 등)과 Structure 밖(엘리베이터 문·버튼·미션 칸막이 등)은 그대로 둔다.
    // 층 사이 천장이 없는 방(계단실)은 벽 위에 3m 띠를 올려 9m를 채우고 천장 높이도 그대로 둔다.
    // 그 밖의 방은 6m보다 높이 달린 조명·소품(Lights·Props)을 천장 아래로 내린다.
    // 계단실은 HorrorKitStairwellBuilder로 키트 계단을 써서 따로 지으며, 지어 둔 것이 있으면 덮어쓰지 않는다.
    public static class HorrorKitRoomConverter
    {
        private const string SourceCatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog.asset";
        private const string OutputCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string ModuleFolder = "Assets/_Project/Prefabs/Rooms/HorrorKit";
        private const string OutputFolder = ModuleFolder + "/Rooms";

        // TempMapGenerator와 같은 값이어야 한다.
        private const float FloorHeight = 9f;
        private const float WallHeight = 6f;

        // 천장 아래 이 높이보다 높이 달린 조명·소품은 이 높이로 내린다.
        private const float HangLimit = 5.7f;
        private const float HangHeight = 5.4f;

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build Horror Kit Rooms")]
        public static void Build()
        {
            var modules = new Modules
            {
                WallPlain = LoadModule("Wall Plain (Horror)"),
                WallDoor = LoadModule("Wall Door (Horror)"),
                WallDoorClosed = LoadModule("Wall DoorClosed (Horror)"),
                WallWindow = LoadModule("Wall Window (Horror)"),
                Floor = LoadModule("Floor Tile (Horror)"),
                Ceiling = LoadModule("Ceiling (Horror)"),
            };
            if (modules.WallPlain == null || modules.Floor == null || modules.Ceiling == null)
            {
                Debug.LogError(
                    "[HorrorKit] 모듈이 없습니다. Build Horror Kit Modules를 먼저 실행하세요."
                );
                return;
            }

            if (!AssetDatabase.IsValidFolder(OutputFolder))
            {
                AssetDatabase.CreateFolder(ModuleFolder, "Rooms");
            }

            var source = AssetDatabase.LoadAssetAtPath<RoomCatalog>(SourceCatalogPath);
            var converted = new List<GameObject>();
            foreach (var room in source.Rooms)
            {
                if (room == null)
                {
                    continue;
                }

                // 키트 부품으로 따로 지은 방(계단실)은 덮어쓰지 않고 그대로 목록에 넣는다.
                var custom =
                    room.name == HorrorKitStairwellBuilder.RoomName
                        ? AssetDatabase.LoadAssetAtPath<GameObject>(
                            $"{OutputFolder}/{room.name}.prefab"
                        )
                        : null;
                converted.Add(
                    custom != null && IsCustomBuilt(custom) ? custom : Convert(room, modules)
                );
            }

            WriteCatalog(source, converted, modules);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HorrorKit] 방 {converted.Count}개와 {OutputCatalogPath}를 만들었습니다.");
        }

        private sealed class Modules
        {
            public GameObject WallPlain;
            public GameObject WallDoor;
            public GameObject WallDoorClosed;
            public GameObject WallWindow;
            public GameObject Floor;
            public GameObject Ceiling;
        }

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
            bool openStack = IsOpenStack(structure);
            var walls = new List<Transform>();
            var parts = new List<Transform>();
            foreach (Transform child in structure)
            {
                parts.Add(child);
            }

            foreach (var part in parts)
            {
                string kind = SourceName(part.gameObject);
                if (kind.StartsWith("Pillar"))
                {
                    Object.DestroyImmediate(part.gameObject);
                }
                else if (kind.StartsWith("Floor Tile"))
                {
                    var bounds = Bounds(part.gameObject);
                    Replace(
                        part,
                        modules.Floor,
                        new Vector3(bounds.min.x, part.localPosition.y, bounds.min.z),
                        0f
                    );
                }
                else if (kind.StartsWith("Ceiling"))
                {
                    var bounds = Bounds(part.gameObject);
                    float bottom = openStack
                        ? part.localPosition.y
                        : CeilingHeight(part.localPosition.y);
                    // 호러 천장 모듈은 아랫면이 기준점 +6m에 있다.
                    Replace(
                        part,
                        modules.Ceiling,
                        new Vector3(bounds.min.x, bottom - WallHeight, bounds.min.z),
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
                    AddUpperStrip(structure, wall, modules.WallPlain);
                }
            }
            else
            {
                LowerHangingThings(room.transform);
            }

            string path = $"{OutputFolder}/{source.name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(room, path);
            Object.DestroyImmediate(room);
            return saved;
        }

        // 변환본에는 SciFi 계단 통로가 남아 있고, 새로 지은 계단실에는 키트 계단이 있다.
        private static bool IsCustomBuilt(GameObject room)
        {
            var structure = room.transform.Find("Structure");
            return structure != null && structure.Find("Stairs (Ground to Mid)") != null;
        }

        // 층 사이 천장 없이 위아래가 트인 방(계단실). 2층에 바닥이나 벽이 있는데 1층 바닥 위 6m 안에 천장이 없다.
        // 한 층짜리 방의 천장(9m)은 2층 부품으로 보지 않는다.
        private static bool IsOpenStack(Transform structure)
        {
            bool tall = false;
            foreach (Transform part in structure)
            {
                string kind = SourceName(part.gameObject);
                if (!kind.StartsWith("Ceiling") && part.localPosition.y >= FloorHeight - 0.01f)
                {
                    tall = true;
                }

                if (kind.StartsWith("Ceiling") && part.localPosition.y <= WallHeight)
                {
                    return false;
                }
            }

            return tall;
        }

        // 층 바닥에서 잰 높이가 6m를 넘으면 6m로 내린다. 9m 위치의 천장은 아래층 천장이다.
        private static float CeilingHeight(float y)
        {
            float levelBase = Mathf.Ceil(y / FloorHeight - 1f) * FloorHeight;
            return y - levelBase > WallHeight ? levelBase + WallHeight : y;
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

            if (kind.StartsWith("Wall Fan") || kind.StartsWith("Wall Window"))
            {
                return modules.WallWindow;
            }

            return modules.WallPlain;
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

        // 벽 위 6~9m를 막는 띠. 일반 벽을 세로로만 절반으로 줄여 쓴다.
        private static void AddUpperStrip(Transform structure, Transform wall, GameObject wallPlain)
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

        private static void LowerHangingThings(Transform room)
        {
            // Interior(투명 미로 칸막이 등)는 높이 자체가 설계라 건드리지 않는다.
            foreach (var groupName in new[] { "Lights", "Props" })
            {
                var group = room.Find(groupName);
                if (group == null)
                {
                    continue;
                }

                foreach (Transform item in group)
                {
                    float levelBase = Mathf.Floor(item.localPosition.y / FloorHeight) * FloorHeight;
                    float height = item.localPosition.y - levelBase;
                    if (height > HangLimit)
                    {
                        item.localPosition += Vector3.down * (height - HangHeight);
                    }
                }
            }
        }

        private static void WriteCatalog(
            RoomCatalog source,
            List<GameObject> rooms,
            Modules modules
        )
        {
            if (AssetDatabase.LoadAssetAtPath<RoomCatalog>(OutputCatalogPath) == null)
            {
                AssetDatabase.CopyAsset(SourceCatalogPath, OutputCatalogPath);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(OutputCatalogPath);
            var serialized = new SerializedObject(catalog);
            var sourceSerialized = new SerializedObject(source);

            // 방 목록 외의 값(아이템 모델·마커 머티리얼 등)은 원본 목록을 따른다. 방 등장 규칙과 미션 자리 최소 개수는 호러 목록에서 따로 정하므로 두고 간다.
            var property = sourceSerialized.GetIterator();
            while (property.NextVisible(true))
            {
                if (
                    property.depth == 0
                    && property.name != "m_Script"
                    && property.name != "_rooms"
                    && property.name != "_roomRules"
                    && property.name != "_minMissionSpots"
                )
                {
                    serialized.CopyFromSerializedProperty(property);
                }
            }

            var list = serialized.FindProperty("_rooms");
            list.arraySize = rooms.Count;
            for (int i = 0; i < rooms.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
            }

            serialized.FindProperty("_closedDoorWall").objectReferenceValue =
                modules.WallDoorClosed;
            serialized.FindProperty("_plainWall").objectReferenceValue = modules.WallPlain;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject LoadModule(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleFolder}/{name}.prefab");
        }

        // 원본 킷 프리팹 이름. 방 안의 인스턴스 이름이 바뀌었어도 종류를 알 수 있다.
        private static string SourceName(GameObject go)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            return source != null ? source.name : go.name;
        }

        // 방을 원점에 놓았으므로 월드 경계가 곧 방 기준 좌표다.
        private static Bounds Bounds(GameObject go)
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
