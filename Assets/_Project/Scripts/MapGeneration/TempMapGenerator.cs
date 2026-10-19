#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// 절차적 맵 생성 PoC용 임시 코드. 정식 맵 생성기가 아니다.
// ProcGenTest 씬을 재생하면 방 프리팹을 문끼리 이어 붙여 3층짜리 맵을 만든다.
// 정지하면 생성물은 사라진다. 같은 맵을 다시 보려면 FixedSeed에 콘솔의 시드를 넣는다.
//
// 전체 흐름
//   1. LoadTemplates: Rooms 폴더의 방 프리팹을 읽어 크기·문·스폰 지점을 정리한다.
//   2. TryLayout: 실제 오브젝트 없이 "어디에 어떤 방을 놓을지"만 계산한다.
//      시작 방 → 열린 문에 맞는 방을 회전해 붙이기 → 겹치면 다른 방·회전 시도 → 층마다 반복.
//   3. Build: 계산 결과대로 방을 생성하고, 남은 문은 닫힌 문 벽으로 막고, 스폰 지점을 고른다.
//      시작 방에는 "PlayerStart" 오브젝트를 남긴다. 플레이어 생성은 하지 않는다.
//
// 에셋 의존 부분: ClosedDoorPath와 바닥 타일 이름("Floor Tile")은 SciFi Warehouse Kit 기준이다.
// 새 에셋으로 방을 만들면 이 두 곳을 새 에셋에 맞게 바꾼다.
//
// 방 프리팹 약속 (이 규칙이 바뀌면 생성기도 함께 고쳐야 한다)
//   - 6m 격자 위에 있고 기준점은 남서쪽 바닥 모서리다.
//   - Structure 아래 바닥 타일 이름은 "Floor Tile"로 시작한다. 방 크기를 이것으로 계산한다.
//   - Points 아래 "DoorPoint_xx"는 문 중앙에서 바깥을 바라본다. 나머지는 "종류_번호" 형식이다.
//   - 층 높이는 9m다. 계단실처럼 2층에 걸친 방은 9m 위에 있는 Point로 구분한다.
internal static class TempMapGenerator
{
    private const string TestSceneName = "ProcGenTest";
    private const string RoomFolder = "Assets/_Project/Prefabs/Rooms";
    private const string ClosedDoorPath =
        "Assets/ThirdParty/SciFiWarehouseKit/Prefabs/Structures/Walls/Wall DoorClosed.prefab";
    private const string StartRoomName = "Corridor_A";
    private const string StairRoomName = "Stairwell_A";

    private const int FixedSeed = 0; // 0이면 매번 랜덤
    private const float Tile = 6f;
    private const float FloorHeight = 9f;
    private const int GridSize = 10; // 층당 10x10칸 = 60x60m
    private const int MinRooms = 6;
    private const int MaxRooms = 10;
    private const int Floors = 3;
    private const int MaxAttempts = 50; // 방이 목표 개수만큼 안 붙으면 다음 시드로 다시 시도

    // 방 프리팹 안의 문 하나. 위치·방향은 방 기준(로컬) 좌표다.
    private sealed class Door
    {
        public string Name;
        public Vector3 Position;
        public Vector3 Facing;
        public int Level;
    }

    // 방 프리팹 하나를 읽어 둔 정보. 같은 방을 여러 번 배치할 수 있다.
    private sealed class Template
    {
        public GameObject Prefab;
        public int Width; // 가로 칸 수 (1칸 = 6m)
        public int Depth; // 세로 칸 수
        public int Levels; // 차지하는 층 수. 계단실만 2
        public List<Door> Doors = new List<Door>();
        public List<(string Kind, Vector3 Position, int Level)> Spawns =
            new List<(string, Vector3, int)>();
    }

    // 맵에 놓기로 정한 방 하나. 아직 실제 오브젝트는 아니다.
    private sealed class Placement
    {
        public Template Room;
        public Vector3 Origin; // 바닥 높이 기준 위치. 층 높이는 BaseLevel로 따로 더한다.
        public float Yaw; // 0·90·180·270도 회전
        public int BaseLevel; // 이 방이 시작하는 층 (0 = 1층)
        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        public Vector3 ToWorld(Vector3 local) =>
            Origin + Vector3.up * (BaseLevel * FloorHeight) + Rotation * local;
    }

    // 배치된 방의 문 하나를 월드 좌표로 바꾼 것.
    // Connected가 false로 끝까지 남은 문은 Build에서 닫힌 문 벽으로 막는다.
    private sealed class OpenDoor
    {
        public Placement Owner;
        public Door Door;
        public Vector3 Position;
        public Vector3 Facing;
        public int Level;
        public bool Connected;
    }

    // 플레이 모드에 들어갈 때 Unity가 자동으로 호출한다. ProcGenTest 씬에서만 동작한다.

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void GenerateInTestScene()
    {
        if (SceneManager.GetActiveScene().name != TestSceneName)
        {
            return;
        }

        var templates = LoadTemplates();
        if (
            !templates.Any(t => t.Prefab.name == StartRoomName)
            || !templates.Any(t => t.Prefab.name == StairRoomName)
        )
        {
            Debug.LogWarning(
                $"[TempMapGenerator] {RoomFolder}에 {StartRoomName}, {StairRoomName} 프리팹이 있어야 생성할 수 있습니다."
            );
            return;
        }

        int seed = FixedSeed != 0 ? FixedSeed : System.Environment.TickCount & 0x7fffffff;

        // 같은 시드면 같은 Random 순서가 나오므로 항상 같은 맵이 만들어진다.
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var random = new System.Random(seed + attempt);
            if (TryLayout(templates, random, out var rooms, out var doors, out var report))
            {
                Build(rooms, doors, random, out var spawnReport);
                Debug.Log(
                    $"[TempMapGenerator] seed={seed + attempt} (시도 {attempt + 1}회)\n{report}{spawnReport}"
                );
                return;
            }
        }

        Debug.LogError(
            $"[TempMapGenerator] seed={seed}부터 {MaxAttempts}회 시도했지만 맵 생성 실패"
        );
    }

    // 프리팹을 실제로 만들지 않고 에셋 데이터만 읽는다.
    private static List<Template> LoadTemplates()
    {
        var templates = new List<Template>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { RoomFolder }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath(guid)
            );
            var template = new Template { Prefab = prefab };

            // 1층 높이(y≈0)의 바닥 타일 중 가장 먼 것을 보고 방 크기를 정한다.
            var structure = prefab.transform.Find("Structure");
            var points = prefab.transform.Find("Points");
            var floorTiles =
                structure == null
                    ? new List<Transform>()
                    : structure
                        .Cast<Transform>()
                        .Where(t =>
                            t.name.StartsWith("Floor Tile") && Mathf.Abs(t.localPosition.y) < 0.01f
                        )
                        .ToList();

            // 방 안의 조각이 통째로 밀리면 바닥이 y=0에 없어진다. 생성을 멈추지 않고 그 방만 뺀다.
            if (floorTiles.Count == 0 || points == null)
            {
                Debug.LogWarning(
                    $"[TempMapGenerator] {prefab.name}: Structure 아래 y=0 바닥 타일이나 Points가 없어 제외합니다. 조각이 밀렸는지 확인하세요."
                );
                continue;
            }

            template.Width = Mathf.RoundToInt(floorTiles.Max(t => t.localPosition.x) / Tile) + 1;
            template.Depth = Mathf.RoundToInt(floorTiles.Max(t => t.localPosition.z) / Tile) + 1;

            foreach (Transform point in points)
            {
                int level = Mathf.RoundToInt(point.localPosition.y / FloorHeight);
                template.Levels = Mathf.Max(template.Levels, level + 1);
                if (point.name.StartsWith("DoorPoint"))
                {
                    template.Doors.Add(
                        new Door
                        {
                            Name = point.name,
                            Position = point.localPosition,
                            Facing = point.localRotation * Vector3.forward,
                            Level = level,
                        }
                    );
                }
                else
                {
                    // "ItemSpawnPoint_02" → "ItemSpawnPoint"
                    string kind = point.name.Substring(0, point.name.LastIndexOf('_'));
                    template.Spawns.Add((kind, point.localPosition, level));
                }
            }

            templates.Add(template);
        }

        return templates;
    }

    // 배치만 계산한다. 규칙을 못 지키면 false를 돌려주고, 호출한 쪽이 다음 시드로 다시 시도한다.
    private static bool TryLayout(
        List<Template> templates,
        System.Random random,
        out List<Placement> rooms,
        out List<OpenDoor> doors,
        out string report
    )
    {
        rooms = new List<Placement>();
        doors = new List<OpenDoor>();
        var occupied = new HashSet<(int, int, int)>(); // 이미 방이 차지한 (층, x칸, z칸)
        var start = templates.First(t => t.Prefab.name == StartRoomName);
        var stair = templates.First(t => t.Prefab.name == StairRoomName);
        var normal = templates.Where(t => t != stair).ToList();
        var counts = new int[Floors];
        var targets = new int[Floors];
        var log = new System.Text.StringBuilder();

        // 시작 방은 격자 가운데쯤에 놓아 사방으로 뻗을 공간을 남긴다.
        var first = new Placement { Room = start, Origin = new Vector3(4 * Tile, 0f, 3 * Tile) };
        Commit(first, rooms, doors, occupied);
        counts[0] = 1;

        // 층 단위로 키운다. 1층에서 계단실을 붙이면 그 위쪽 문이 2층의 첫 열린 문이 된다.
        for (int level = 0; level < Floors; level++)
        {
            targets[level] = random.Next(MinRooms, MaxRooms + 1);
            bool needStair = level < Floors - 1; // 맨 위층이 아니면 계단실이 꼭 필요하다

            for (int step = 0; step < 300 && counts[level] < targets[level]; step++)
            {
                var open = doors.Where(d => !d.Connected && d.Level == level).ToList();
                if (open.Count == 0)
                {
                    break;
                }

                var target = open[random.Next(open.Count)];
                // 계단실은 층의 방이 절반쯤 찼을 때 붙인다. 시작 방 바로 옆에 계단이 생기는 걸 줄인다.
                bool placeStair = needStair && counts[level] >= targets[level] / 2;
                var pool = placeStair ? new List<Template> { stair } : Shuffle(normal, random);
                // 문이 1개뿐인 방만 붙으면 금방 막다른 길이 되므로, 열린 문이 적을 땐 복도를 먼저 시도한다.
                if (!placeStair && open.Count <= 2)
                {
                    pool = pool.OrderByDescending(t => t == start).ToList();
                }

                if (TryAttach(pool, target, occupied, random, out var placed))
                {
                    Commit(placed, rooms, doors, occupied);
                    counts[level]++;
                    if (placed.Room == stair)
                    {
                        needStair = false;
                    }
                }
            }

            if (counts[level] < MinRooms || needStair)
            {
                report = null;
                return false;
            }

            // 기획 규칙: 층마다 전화부스 1개 이상
            bool hasTelephone = rooms.Any(r =>
                r.Room.Spawns.Any(s =>
                    s.Kind == "TelephoneSpawnPoint" && r.BaseLevel + s.Level == level
                )
            );
            if (!hasTelephone)
            {
                report = null;
                return false;
            }

            log.AppendLine($"{level + 1}층: 방 {counts[level]}개 (목표 {targets[level]})");
        }

        foreach (var room in rooms)
        {
            log.AppendLine(
                $"  {room.BaseLevel + 1}F {room.Room.Prefab.name} 위치 {room.Origin} 회전 {room.Yaw}"
            );
        }

        int closed = doors.Count(d => !d.Connected);
        log.AppendLine($"이어진 문 {doors.Count(d => d.Connected) / 2}쌍, 막은 문 {closed}개");
        report = log.ToString();
        return true;
    }

    // 열린 문(target)에 붙일 수 있는 방을 찾는다.
    // 후보 방의 문 하나를 골라, 그 문이 target과 마주 보도록 회전한 뒤 위치를 역산한다.
    private static bool TryAttach(
        List<Template> pool,
        OpenDoor target,
        HashSet<(int, int, int)> occupied,
        System.Random random,
        out Placement placed
    )
    {
        foreach (var room in pool)
        {
            foreach (var door in Shuffle(room.Doors, random))
            {
                // 계단실처럼 여러 층짜리 방은 맨 아래층 문으로만 붙여 위층으로 뻗게 한다.
                // 위층 문으로 붙으면 이미 다 만든 아래층으로 내려가 다음 층이 시작되지 않는다.
                int baseLevel = target.Level - door.Level;
                if (room.Levels > 1 && door.Level != 0)
                {
                    continue;
                }

                if (baseLevel < 0 || baseLevel + room.Levels > Floors)
                {
                    continue;
                }

                foreach (float yaw in Shuffle(new List<float> { 0f, 90f, 180f, 270f }, random))
                {
                    // 두 문이 정반대 방향을 봐야(내적 -1) 서로 마주 보는 연결이 된다.
                    var rotation = Quaternion.Euler(0f, yaw, 0f);
                    if (Vector3.Dot(rotation * door.Facing, target.Facing) > -0.99f)
                    {
                        continue;
                    }

                    // 문 위치가 겹치도록 방 기준점을 계산한다. 층 높이는 BaseLevel이 맡으므로 y는 뺀다.
                    var flat = new Vector3(target.Position.x, 0f, target.Position.z);
                    var local = new Vector3(door.Position.x, 0f, door.Position.z);
                    var candidate = new Placement
                    {
                        Room = room,
                        Origin = Snap(flat - rotation * local),
                        Yaw = yaw,
                        BaseLevel = baseLevel,
                    };

                    // 차지할 칸이 전부 비어 있고 층 범위(60x60m) 안이어야 놓을 수 있다.
                    if (Cells(candidate).All(c => !occupied.Contains(c) && InBounds(c)))
                    {
                        placed = candidate;
                        return true;
                    }
                }
            }
        }

        placed = null;
        return false;
    }

    // 방을 확정한다. 칸을 차지하고, 새 문이 기존 열린 문과 정확히 마주 보면 서로 연결한다.
    // 처음 붙인 문 말고도 우연히 맞물린 문이 있으면 같이 연결되어 순환 동선이 생긴다.
    private static void Commit(
        Placement room,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied
    )
    {
        rooms.Add(room);
        foreach (var cell in Cells(room))
        {
            occupied.Add(cell);
        }

        foreach (var door in room.Room.Doors)
        {
            var added = new OpenDoor
            {
                Owner = room,
                Door = door,
                Position = room.ToWorld(door.Position),
                Facing = room.Rotation * door.Facing,
                Level = room.BaseLevel + door.Level,
            };
            var partner = doors.FirstOrDefault(d =>
                !d.Connected
                && d.Level == added.Level
                && (d.Position - added.Position).sqrMagnitude < 0.01f
                && Vector3.Dot(d.Facing, added.Facing) < -0.99f
            );
            if (partner != null)
            {
                partner.Connected = true;
                added.Connected = true;
            }

            doors.Add(added);
        }
    }

    // 방이 차지하는 격자 칸 목록. 각 칸의 중심을 회전시켜 어느 월드 칸에 떨어지는지 본다.
    private static IEnumerable<(int, int, int)> Cells(Placement room)
    {
        for (int level = 0; level < room.Room.Levels; level++)
        {
            for (int i = 0; i < room.Room.Width; i++)
            {
                for (int j = 0; j < room.Room.Depth; j++)
                {
                    var center =
                        room.Origin
                        + room.Rotation * new Vector3((i + 0.5f) * Tile, 0f, (j + 0.5f) * Tile);
                    yield return (
                        room.BaseLevel + level,
                        Mathf.FloorToInt(center.x / Tile),
                        Mathf.FloorToInt(center.z / Tile)
                    );
                }
            }
        }
    }

    private static bool InBounds((int Level, int X, int Z) cell) =>
        cell.X >= 0 && cell.X < GridSize && cell.Z >= 0 && cell.Z < GridSize;

    // 회전 계산의 작은 소수점 오차를 없애려고 6m 격자에 맞춘다.
    private static Vector3 Snap(Vector3 v) =>
        new Vector3(Mathf.Round(v.x / Tile) * Tile, 0f, Mathf.Round(v.z / Tile) * Tile);

    private static List<T> Shuffle<T>(List<T> source, System.Random random) =>
        source.OrderBy(_ => random.Next()).ToList();

    // 계산된 배치를 실제 씬에 만든다.
    private static void Build(
        List<Placement> rooms,
        List<OpenDoor> doors,
        System.Random random,
        out string spawnReport
    )
    {
        var root = new GameObject("GeneratedMap").transform;
        var closedDoor = AssetDatabase.LoadAssetAtPath<GameObject>(ClosedDoorPath);
        var instances = new Dictionary<Placement, GameObject>();

        foreach (var room in rooms)
        {
            var go = Object.Instantiate(
                room.Room.Prefab,
                room.ToWorld(Vector3.zero),
                room.Rotation,
                root
            );
            go.name = $"{room.BaseLevel + 1}F_{room.Room.Prefab.name}";
            instances[room] = go;
        }

        // 연결되지 않은 문은 그 자리의 "Wall Door"를 끄고 같은 크기의 닫힌 문 벽으로 바꾼다.
        // 문 벽의 중앙(벽 기준점에서 3m)이 DoorPoint 위치와 같은 벽을 찾는다.
        foreach (var door in doors.Where(d => !d.Connected))
        {
            var structure = instances[door.Owner].transform.Find("Structure");
            var wall = structure
                .Cast<Transform>()
                .FirstOrDefault(t =>
                    t.name.StartsWith("Wall Door")
                    && (
                        t.position + t.rotation * new Vector3(0f, 0f, Tile / 2f) - door.Position
                    ).sqrMagnitude < 0.04f
                );
            if (wall == null)
            {
                Debug.LogWarning(
                    $"[TempMapGenerator] {door.Owner.Room.Prefab.name}/{door.Door.Name} 문 벽을 못 찾음"
                );
                continue;
            }

            Object.Instantiate(closedDoor, wall.position, wall.rotation, structure);
            wall.gameObject.SetActive(false);
        }

        // 스폰 지점 고르기. 지금은 규칙이 단순하다:
        // 모든 후보를 한 번 섞은 뒤 종류별로 정해진 개수만큼 앞에서부터 가져온다.
        // 거리·분산·미션에 필요한 아이템 같은 규칙은 아직 없다.
        var spawns = rooms
            .SelectMany(r =>
                r.Room.Spawns.Select(s =>
                    (s.Kind, Position: r.ToWorld(s.Position), Level: r.BaseLevel + s.Level)
                )
            )
            .OrderBy(_ => random.Next())
            .ToList();
        var chosen = new List<(string Kind, Vector3 Position)>();
        // 전화부스: 층마다 1개 (TryLayout에서 층마다 후보가 있는 것을 이미 확인했다)
        for (int level = 0; level < Floors; level++)
        {
            var phone = spawns.First(s => s.Kind == "TelephoneSpawnPoint" && s.Level == level);
            chosen.Add((phone.Kind, phone.Position));
        }

        // 미션 2~4개, 아이템 최대 8개, 괴물 1마리 (후보가 모자라면 있는 만큼만)
        chosen.AddRange(
            spawns
                .Where(s => s.Kind == "MissionSpawnPoint")
                .Take(random.Next(2, 5))
                .Select(s => (s.Kind, s.Position))
        );
        chosen.AddRange(
            spawns.Where(s => s.Kind == "ItemSpawnPoint").Take(8).Select(s => (s.Kind, s.Position))
        );
        chosen.AddRange(
            spawns
                .Where(s => s.Kind == "MonsterSpawnPoint")
                .Take(1)
                .Select(s => (s.Kind, s.Position))
        );

        var markers = new GameObject("SpawnMarkers").transform;
        markers.SetParent(root);
        foreach (var (kind, position) in chosen)
        {
            Marker(kind, position, markers);
        }

        spawnReport = string.Join(
            "\n",
            chosen.GroupBy(c => c.Kind).Select(g => $"{g.Key}: {g.Count()}개")
        );

        // 플레이어 코드는 다른 팀 영역이라 직접 부르지 않고 시작 위치만 남긴다.
        var startRoom = rooms[0];
        var playerStart = new GameObject("PlayerStart").transform;
        playerStart.SetParent(root);
        playerStart.SetPositionAndRotation(
            startRoom.ToWorld(new Vector3(3f, 0.1f, 3f)),
            startRoom.Rotation
        );
    }

    // 선택된 스폰 지점을 눈에 보이게 표시하는 임시 물체. 충돌체는 지워서 걸어 다닐 때 안 막히게 한다.
    // 파랑 상자 = 전화부스, 노랑 원기둥 = 미션, 초록 작은 상자 = 아이템, 빨강 캡슐 = 괴물
    private static void Marker(string kind, Vector3 position, Transform parent)
    {
        (PrimitiveType shape, Vector3 size, Color color) style = kind switch
        {
            "TelephoneSpawnPoint" => (
                PrimitiveType.Cube,
                new Vector3(1.2f, 2.4f, 1.2f),
                new Color(0.2f, 0.5f, 1f)
            ),
            "MissionSpawnPoint" => (
                PrimitiveType.Cylinder,
                new Vector3(0.8f, 0.6f, 0.8f),
                new Color(1f, 0.85f, 0.1f)
            ),
            "MonsterSpawnPoint" => (
                PrimitiveType.Capsule,
                new Vector3(1f, 1.3f, 1f),
                new Color(1f, 0.15f, 0.1f)
            ),
            _ => (PrimitiveType.Cube, new Vector3(0.4f, 0.4f, 0.4f), new Color(0.2f, 1f, 0.3f)),
        };

        var go = GameObject.CreatePrimitive(style.shape);
        go.name = kind;
        go.transform.SetParent(parent);
        go.transform.localScale = style.size;
        go.transform.position =
            position
            + Vector3.up * (style.size.y * (style.shape == PrimitiveType.Cube ? 0.5f : 1f));
        Object.Destroy(go.GetComponent<Collider>());

        // 프로젝트가 URP라 URP 셰이더를 먼저 쓴다. Standard는 URP에서 분홍색으로 나온다.
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { color = style.color };
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", style.color * 0.8f);
        go.GetComponent<Renderer>().material = material;
    }
}
#endif
