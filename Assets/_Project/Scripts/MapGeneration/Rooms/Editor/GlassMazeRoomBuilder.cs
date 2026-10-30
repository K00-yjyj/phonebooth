using FactoryEscape.Missions;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // 투명 미로 방(GlassMazeRoom_A, 2 x 4칸 = 12 x 24m)과 그 미션(GlassMazeStation)을 만든다.
    // 다시 실행하면 두 프리팹을 덮어쓰며 GUID는 유지된다.
    //
    // 방 배치 (방 기준 좌표, 원점은 남서쪽 바닥 모서리)
    //   - 남쪽 z 0~4: 입구 홀. 서쪽·남쪽 문 두 개가 여기로 열린다.
    //   - 서쪽 x 0~3, z 4~24: 관찰 복도. 북쪽 끝 벽에 정답 안내판이 있다.
    //   - x = 3: 한쪽 유리. 복도에서는 안이 보이고, 안에서는 어두운 거울로 보인다.
    //   - x 3~12, z 4~24: 미로실. z 5부터 1.5m 타일 6열 x 11줄, 끝(z 23.3)에 계기판 버튼.
    // 미로실은 북쪽·동쪽에 문이 없어 입구 홀에서만 들어간다(끝에서 들어와 버튼만 누르는 것을 막는다).
    public static class GlassMazeRoomBuilder
    {
        private const string RoomPrefabPath =
            "Assets/_Project/Prefabs/Rooms/GlassMazeRoom_A.prefab";
        private const string MissionPrefabPath =
            "Assets/_Project/Prefabs/Missions/GlassMazeStation.prefab";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/GlassMaze";

        private const string Kit = "Assets/ThirdParty/SciFiWarehouseKit";
        private const string WallPlain = Kit + "/Prefabs/Structures/Walls/Wall Plain.prefab";
        private const string WallDoor = Kit + "/Prefabs/Structures/Walls/Wall Door.prefab";
        private const string Ceiling = Kit + "/Prefabs/Structures/Ceiling/Ceiling Closed.prefab";
        private const string HangingLight = Kit + "/Prefabs/Props/Misc Props/Hanging Light.prefab";
        private const string WallLight = Kit + "/Prefabs/Props/Misc Props/Wall Light.prefab";
        private const string SirenClip = Kit + "/Demo/Audio/SFX/siren.wav";
        private const string BodyMaterial = "Assets/_Project/Art/Materials/MissionStationBody.mat";
        private const string LampMaterial = "Assets/_Project/Art/Materials/MissionStationLamp.mat";

        private static readonly string[] _floorTiles =
        {
            Kit + "/Prefabs/Structures/Floor/Floor Tile 01.prefab",
            Kit + "/Prefabs/Structures/Floor/Floor Tile 02.prefab",
            Kit + "/Prefabs/Structures/Floor/Floor Tile 03.prefab",
            Kit + "/Prefabs/Structures/Floor/Floor Tile 04.prefab",
        };

        // TempMapGenerator와 같은 값이어야 한다.
        private const float Tile = 6f;
        private const float CeilingHeight = 9f;
        private const int Width = 2;
        private const int Depth = 4;

        private const float PartitionX = 3f;
        private const float MazeStartZ = 4f;
        private const float GlassBottom = 1f;
        private const float GlassTop = 3.2f;

        private static readonly Vector3 _tileGridOrigin = new Vector3(3f, 0f, 5f);
        private static readonly Vector3 _console = new Vector3(7.5f, 0f, 23.3f);

        // 안내판은 복도 북쪽 끝 벽에 붙어 미로와 같은 방향(위 = 버튼 쪽)으로 읽힌다.
        private static readonly Vector3 _boardCenter = new Vector3(1.5f, 1.95f, 23.76f);
        private const float BoardPitch = 0.22f;
        private const float BoardCell = 0.2f;

        // (문 지점, 문 방향, 문 벽 기준점, 문 벽 방향). 문 벽 중앙 = 기준점 + 회전 * (0, 0, 3).
        private static readonly (
            string Name,
            Vector3 Point,
            float Yaw,
            Vector3 Wall,
            float WallYaw
        )[] _doors =
        {
            ("DoorPoint_01", new Vector3(0f, 0f, 3f), -90f, Vector3.zero, 0f),
            ("DoorPoint_02", new Vector3(9f, 0f, 0f), 180f, new Vector3(6f, 0f, 0f), 90f),
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build GlassMazeRoom_A")]
        public static void Build()
        {
            var materials = new Materials
            {
                Glass = LoadOrCreate("OneWayGlass", SetupGlass),
                Mirror = LoadOrCreate("OneWayMirror", SetupMirror),
                Body = AssetDatabase.LoadAssetAtPath<Material>(BodyMaterial),
                Lamp = AssetDatabase.LoadAssetAtPath<Material>(LampMaterial),
            };

            var room = BuildRoom(materials);
            PrefabUtility.SaveAsPrefabAsset(room, RoomPrefabPath);
            Object.DestroyImmediate(room);

            var mission = BuildMission(materials);
            var savedMission = PrefabUtility.SaveAsPrefabAsset(mission, MissionPrefabPath);
            Object.DestroyImmediate(mission);

            // NetworkObject의 프리팹 ID는 에셋으로 불러올 때 계산되므로 한 번 더 저장해 파일에 남긴다.
            EditorUtility.SetDirty(savedMission.GetComponent<NetworkObject>());
            PrefabUtility.SavePrefabAsset(savedMission);

            AssetDatabase.SaveAssets();
            Debug.Log($"[GlassMazeRoom] {RoomPrefabPath}, {MissionPrefabPath} 생성 완료");
        }

        private sealed class Materials
        {
            public Material Glass;
            public Material Mirror;
            public Material Body;
            public Material Lamp;
        }

        // 다시 실행해도 설정을 새로 적용하되, 에셋은 유지해 프리팹 참조가 끊기지 않게 한다.
        private static Material LoadOrCreate(string name, System.Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                if (!AssetDatabase.IsValidFolder(MaterialFolder))
                {
                    AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "GlassMaze");
                }

                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            setup(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        // 거의 투명한 유리. 복도 쪽 면에만 쓴다.
        private static void SetupGlass(Material glass)
        {
            glass.SetColor("_BaseColor", new Color(0.75f, 0.85f, 0.9f, 0.12f));
            glass.SetFloat("_Smoothness", 0.95f);
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            // URP가 임포트 때 맞추는 값(반사광 보존 = 미리 곱한 알파)과 같게 둬야 다시 만들어도 파일이 바뀌지 않는다.
            glass.SetFloat("_SrcBlend", (float)BlendMode.One);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
        }

        // 미로 안에서 보이는 어두운 거울 면.
        private static void SetupMirror(Material mirror)
        {
            mirror.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.07f));
            mirror.SetFloat("_Metallic", 1f);
            mirror.SetFloat("_Smoothness", 0.92f);
        }

        // ---------------------------------------------------------------- 방

        private static GameObject BuildRoom(Materials materials)
        {
            var root = new GameObject("GlassMazeRoom_A");
            var structure = Group(root.transform, "Structure");
            var interior = Group(root.transform, "Interior");
            var lights = Group(root.transform, "Lights");
            var points = Group(root.transform, "Points");

            int index = 0;
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Depth; z++)
                {
                    var cell = new Vector3(x * Tile, 0f, z * Tile);
                    Place(structure, _floorTiles[index++ % _floorTiles.Length], cell, 0f).name =
                        $"Floor Tile ({x}-{z})";
                    Place(structure, Ceiling, cell + Vector3.up * CeilingHeight, 0f).name =
                        $"Ceiling Closed ({x}-{z})";
                }
            }

            BuildOuterWalls(structure);
            BuildPartition(interior, materials);
            BuildMazeTiles(interior, materials);
            BuildLights(lights);

            foreach (var door in _doors)
            {
                Marker(points, door.Name, door.Point, door.Yaw);
            }

            // 미션은 이 자리(계기판)에 방과 같은 방향으로 스폰된다. 방향은 방 회전을 따르므로 0으로 둔다.
            Marker(points, "GlassMazeSpawnPoint_01", _console, 0f);
            Marker(points, "MonsterSpawnPoint_01", new Vector3(6f, 0f, 2f), 0f);
            Marker(points, "ItemSpawnPoint_01", new Vector3(11f, 0f, 1f), 0f);
            return root;
        }

        // 경계 20m 중 문 2장을 뺀 나머지를 막힌 벽으로 덮는다.
        private static void BuildOuterWalls(Transform structure)
        {
            for (int z = 0; z < Depth; z++)
            {
                PlaceWall(structure, new Vector3(0f, 0f, z * Tile), 0f);
                PlaceWall(structure, new Vector3(Width * Tile, 0f, z * Tile), 0f);
            }

            for (int x = 0; x < Width; x++)
            {
                PlaceWall(structure, new Vector3(x * Tile, 0f, 0f), 90f);
                PlaceWall(structure, new Vector3(x * Tile, 0f, Depth * Tile), 90f);
            }
        }

        private static void PlaceWall(Transform structure, Vector3 pivot, float yaw)
        {
            foreach (var door in _doors)
            {
                if (
                    (door.Wall - pivot).sqrMagnitude < 0.01f
                    && Mathf.Approximately(door.WallYaw, yaw)
                )
                {
                    Place(structure, WallDoor, pivot, yaw).name = $"Wall Door ({door.Name})";
                    return;
                }
            }

            Place(structure, WallPlain, pivot, yaw);
        }

        // 아래 턱, 한쪽 유리, 천장까지 막는 윗벽. 생성기가 벽으로 오해하지 않게 Structure 밖에 둔다.
        private static void BuildPartition(Transform interior, Materials materials)
        {
            float length = Depth * Tile - MazeStartZ;
            float centerZ = MazeStartZ + length / 2f;

            Box(
                interior,
                "Partition Curb",
                new Vector3(PartitionX, GlassBottom / 2f, centerZ),
                new Vector3(0.2f, GlassBottom, length),
                materials.Body
            );
            Box(
                interior,
                "Partition Upper",
                new Vector3(PartitionX, (GlassTop + CeilingHeight) / 2f, centerZ),
                new Vector3(0.2f, CeilingHeight - GlassTop, length),
                materials.Body
            );

            // 한쪽 면만 그리는 Quad 두 장. 복도 쪽(-X를 보는 면)은 투명, 미로 쪽(+X를 보는 면)은 거울이다.
            float glassHeight = GlassTop - GlassBottom;
            var glassCenter = new Vector3(PartitionX, GlassBottom + glassHeight / 2f, centerZ);
            Pane(
                interior,
                "Glass (Corridor Side)",
                glassCenter + Vector3.left * 0.01f,
                90f,
                length,
                glassHeight,
                materials.Glass
            );
            Pane(
                interior,
                "Mirror (Maze Side)",
                glassCenter + Vector3.right * 0.01f,
                -90f,
                length,
                glassHeight,
                materials.Mirror
            );

            var blocker = new GameObject("Glass Collider");
            blocker.transform.SetParent(interior, false);
            blocker.transform.localPosition = glassCenter;
            blocker.AddComponent<BoxCollider>().size = new Vector3(0.1f, glassHeight, length);
        }

        private static void Pane(
            Transform parent,
            string name,
            Vector3 center,
            float yaw,
            float width,
            float height,
            Material material
        )
        {
            var pane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pane.name = name;
            Object.DestroyImmediate(pane.GetComponent<Collider>());
            pane.transform.SetParent(parent, false);
            pane.transform.localPosition = center;
            pane.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            pane.transform.localScale = new Vector3(width, height, 1f);
            var renderer = pane.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // 모든 타일이 똑같이 보여야 한다. 칸을 셀 수 있게 이음새만 남긴다. 판정은 미션이 위치로 하므로 충돌체는 없다.
        private static void BuildMazeTiles(Transform interior, Materials materials)
        {
            var tiles = Group(interior, "Maze Tiles");
            float size = GlassMazeMission.TileSize;
            for (int row = 0; row < GlassMazeMission.Rows; row++)
            {
                for (int column = 0; column < GlassMazeMission.Columns; column++)
                {
                    var center =
                        _tileGridOrigin
                        + new Vector3((column + 0.5f) * size, 0.02f, (row + 0.5f) * size);
                    var tile = Box(
                        tiles,
                        $"Maze Tile ({row}-{column})",
                        center,
                        new Vector3(size - 0.06f, 0.04f, size - 0.06f),
                        materials.Body
                    );
                    Object.DestroyImmediate(tile.GetComponent<Collider>());
                }
            }
        }

        private static void BuildLights(Transform lights)
        {
            foreach (float z in new[] { 8f, 14f, 20f })
            {
                Place(lights, HangingLight, new Vector3(7.5f, 8.8f, z), 0f);
                PointLight(lights, $"PointLight_Maze ({z})", new Vector3(7.5f, 4.5f, z), 3.5f, 10f);
            }

            Place(lights, WallLight, new Vector3(0.3f, 4.2f, 14f), 0f);
            PointLight(lights, "PointLight_Corridor", new Vector3(1.5f, 3.5f, 14f), 1.2f, 8f);
            PointLight(lights, "PointLight_Board", new Vector3(1.5f, 3f, 21.5f), 1.2f, 4f);
            PointLight(lights, "PointLight_Hall", new Vector3(6f, 4f, 2f), 1.2f, 8f);
        }

        private static void PointLight(
            Transform parent,
            string name,
            Vector3 position,
            float intensity,
            float range
        )
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.86f, 0.62f);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        // ---------------------------------------------------------------- 미션

        // 루트가 계기판 자리이므로 방 기준 좌표에서 _console을 빼서 배치한다.
        private static GameObject BuildMission(Materials materials)
        {
            var root = new GameObject("GlassMazeStation");
            root.AddComponent<NetworkObject>();
            var mission = root.AddComponent<GlassMazeMission>();
            var hint = root.AddComponent<InteractionHint>();

            var siren = root.AddComponent<AudioSource>();
            siren.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SirenClip);
            siren.loop = true;
            siren.playOnAwake = false;
            siren.volume = 0.55f;
            siren.spatialBlend = 1f;
            siren.rolloffMode = AudioRolloffMode.Linear;
            siren.minDistance = 4f;
            siren.maxDistance = 30f;

            Box(
                root.transform,
                "Console",
                new Vector3(0f, 0.55f, 0.35f),
                new Vector3(1.4f, 1.1f, 0.6f),
                materials.Body
            );
            var button = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            button.name = "Button";
            button.transform.SetParent(root.transform, false);
            button.transform.localPosition = new Vector3(0f, 1.13f, 0.25f);
            button.transform.localScale = new Vector3(0.28f, 0.04f, 0.28f);
            button.GetComponent<MeshRenderer>().sharedMaterial = materials.Lamp;

            var grid = new GameObject("TileGrid").transform;
            grid.SetParent(root.transform, false);
            grid.localPosition = _tileGridOrigin - _console;

            var board = Group(root.transform, "Board");
            board.localPosition = _boardCenter - _console;
            float boardWidth = GlassMazeMission.Columns * BoardPitch;
            float boardHeight = GlassMazeMission.Rows * BoardPitch;
            var backing = Box(
                board,
                "Backing",
                new Vector3(0f, 0f, 0.05f),
                new Vector3(boardWidth + 0.2f, boardHeight + 0.3f, 0.06f),
                materials.Body
            );
            Object.DestroyImmediate(backing.GetComponent<Collider>());

            var cells = new Renderer[GlassMazeMission.Columns * GlassMazeMission.Rows];
            for (int row = 0; row < GlassMazeMission.Rows; row++)
            {
                for (int column = 0; column < GlassMazeMission.Columns; column++)
                {
                    var position = new Vector3(
                        (column + 0.5f) * BoardPitch - boardWidth / 2f,
                        (row + 0.5f) * BoardPitch - boardHeight / 2f,
                        0f
                    );
                    cells[row * GlassMazeMission.Columns + column] = BoardQuad(
                        board,
                        $"Cell ({row}-{column})",
                        position,
                        new Vector2(BoardCell, BoardCell),
                        materials.Lamp
                    );
                }
            }

            // 아래 막대가 입구 쪽이라는 표시다.
            BoardQuad(
                board,
                "Start Bar",
                new Vector3(0f, -boardHeight / 2f - 0.08f, 0f),
                new Vector2(boardWidth, 0.06f),
                materials.Lamp
            );

            // 타일 위에 눕힌 길 표시. 미션이 길 칸만 켜고, 복도에서 보는 카메라에만 그린다.
            var floorPath = Group(root.transform, "Floor Path");
            floorPath.localPosition = grid.localPosition;
            var floorCells = new Renderer[cells.Length];
            float tile = GlassMazeMission.TileSize;
            for (int row = 0; row < GlassMazeMission.Rows; row++)
            {
                for (int column = 0; column < GlassMazeMission.Columns; column++)
                {
                    var cell = BoardQuad(
                        floorPath,
                        $"Floor Cell ({row}-{column})",
                        new Vector3((column + 0.5f) * tile, 0.045f, (row + 0.5f) * tile),
                        new Vector2(tile - 0.2f, tile - 0.2f),
                        materials.Lamp
                    );
                    cell.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    cell.enabled = false;
                    floorCells[row * GlassMazeMission.Columns + column] = cell;
                }
            }

            var alarms = new[]
            {
                AlarmLight(
                    root.transform,
                    "Alarm Light (Maze South)",
                    new Vector3(7.5f, 7.5f, 9f) - _console
                ),
                AlarmLight(
                    root.transform,
                    "Alarm Light (Maze North)",
                    new Vector3(7.5f, 7.5f, 18f) - _console
                ),
                AlarmLight(
                    root.transform,
                    "Alarm Light (Corridor)",
                    new Vector3(1.5f, 3.6f, 14f) - _console
                ),
            };

            var serialized = new SerializedObject(mission);
            serialized.FindProperty("_tileGrid").objectReferenceValue = grid;
            serialized.FindProperty("_buttonLamp").objectReferenceValue =
                button.GetComponent<MeshRenderer>();
            serialized.FindProperty("_siren").objectReferenceValue = siren;
            SetArray(serialized.FindProperty("_boardCells"), cells);
            SetArray(serialized.FindProperty("_floorCells"), floorCells);
            SetArray(serialized.FindProperty("_alarmLights"), alarms);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 문구는 미션의 Instruction으로 자동 생성되므로 안내 위치만 버튼에 맞춘다.
            var hintSerialized = new SerializedObject(hint);
            hintSerialized.FindProperty("_anchor").objectReferenceValue = button.transform;
            hintSerialized.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static Renderer BoardQuad(
            Transform board,
            string name,
            Vector3 position,
            Vector2 size,
            Material material
        )
        {
            // Quad는 -Z 쪽에서 보인다. 안내판은 복도(남쪽)를 보고 있으므로 회전 없이 둔다(바닥 칸은 호출한 쪽이 눕힌다).
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(board, false);
            quad.transform.localPosition = position;
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        // 아래를 비스듬히 비추는 붉은 스포트라이트. 미션이 알람 중에만 켜고 돌린다.
        private static Light AlarmLight(Transform parent, string name, Vector3 position)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.08f, 0.05f);
            light.intensity = 30f;
            light.range = 18f;
            light.spotAngle = 70f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        // ---------------------------------------------------------------- 도우미

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static GameObject Place(Transform parent, string path, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static GameObject Box(
            Transform parent,
            string name,
            Vector3 center,
            Vector3 size,
            Material material
        )
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void Marker(Transform parent, string name, Vector3 position, float yaw)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.localPosition = position;
            marker.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }
    }
}
