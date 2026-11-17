using System.Collections.Generic;
using System.Linq;
using FactoryEscape.MapGeneration;
using UnityEngine;

// 절차적 맵 생성 PoC용 임시 코드. 정식 맵 생성기가 아니다.
// 방 프리팹을 문끼리 이어 붙여 3층짜리 맵을 만든다. 씬에 이 컴포넌트를 하나 두고 RoomCatalog를 연결한다.
//   - ProcGenTest: Generate On Awake를 켜면 재생할 때 바로 만든다. 같은 맵을 다시 보려면 Fixed Seed에 콘솔의 시드를 넣는다.
//   - Gameplay: MapSeedSync가 서버 시드로 Generate(seed, bakeNavMesh)를 부른다.
//
// 전체 흐름
//   0. LayoutOrder: 시드로 맵 종류(RoomCatalog.Layouts: 층 크기·방 수·전화부스 수)를 고른다.
//   1. LoadTemplates: RoomCatalog의 방 프리팹을 읽어 크기·문·스폰 지점을 정리한다.
//   2. TryLayout: 실제 오브젝트 없이 "어디에 어떤 방을 놓을지"만 계산한다.
//      시작 방 → 열린 문에 맞는 방을 회전해 붙이기 → 겹치면 다른 방·회전 시도 → 층마다 반복.
//      층마다 떨어진 구역을 잇고, 가능하면 맵 종류가 정한 수만큼 순환 고리를 만든다.
//      잇거나 고리를 만들 때는 일반 방을 먼저 시도하고, 안 되면 통로 조각(Passage_A)을 최대 3칸까지 깐다.
//      고리를 못 만든 층은 가지형으로 둔다.
//   3. Build: 계산 결과대로 방을 생성하고, 남은 문은 닫힌 문 벽으로 막고, 스폰 지점을 고른다.
//      시작 방에는 "PlayerStart" 오브젝트를 남긴다. 플레이어 생성은 하지 않는다.
//
// 에셋 의존 부분: RoomCatalog의 벽 프리팹과 바닥 타일 이름("Floor Tile")은 SciFi Warehouse Kit 기준이다.
// 새 에셋으로 방을 만들면 이 두 곳을 새 에셋에 맞게 바꾼다.
//
// 방 프리팹 약속 (이 규칙이 바뀌면 생성기도 함께 고쳐야 한다)
//   - 6m 격자 위에 있고 기준점은 남서쪽 바닥 모서리다.
//   - Structure 아래 바닥 타일 이름은 "Floor Tile"로 시작한다. 방 크기를 이것으로 계산한다.
//   - Points 아래 "DoorPoint_xx"는 문 중앙에서 바깥을 바라본다. 나머지는 "종류_번호" 형식이다.
//   - 층 높이는 9m다. 계단실처럼 2층에 걸친 방은 9m 위에 있는 Point로 구분한다.
public sealed class TempMapGenerator : MonoBehaviour
{
    private const string StartRoomName = "ElevatorEntry_A"; // 출입·탈출 엘리베이터. 맵에 1개만 놓는다.
    private const string ConnectorRoomName = "Corridor_A"; // 문이 많은 연결용 방
    private const string ShaftRoomName = "ElevatorShaft_A"; // 층 이동용 엘리베이터. 프리팹이 있으면 맵마다 1개
    private const string StairRoomName = "Stairwell_A";
    private const string PassageRoomName = "Passage_A"; // 사방에 문이 있는 1칸 통로. 구역 잇기·고리용

    private const float Tile = 6f;
    private const float FloorHeight = 9f;
    private const int Floors = 3;

    // 층 크기·방 수·고리 수·전화부스 수는 맵 종류(RoomCatalog.Layouts)마다 다르다. 목록이 비면 이 기본값을 쓴다.
    private static readonly RoomCatalog.MapLayout _defaultLayout = new RoomCatalog.MapLayout();

    // 일반 방으로 고리를 만들 때 두 문 사이가 이 칸(문을 지나는 횟수) 이상 떨어져 있어야 한다.
    // 너무 가까우면 방 하나 옆에 방을 덧붙인 것처럼 보여 고리 의미가 없다.
    private const int MinBridgeLoopHops = 2;

    // 통로 조각으로 고리를 만들 때는 더 멀리 돌아가는 경우만 허용한다. 짧은 고리용 1칸 통로가 가장 억지스럽다.
    private const int MinPassageLoopHops = 3;

    // 통로 조각이 한 줄로 길게 이어지면 불쾌하므로, 한 번에 까는 통로는 이 칸 수까지만 허용한다.
    private const int MaxPassageRun = 3;

    private const string RecoveryItemKind = "RecoveryItemSpawnPoint"; // 정신력·스태미너 회복 아이템(캔) 자리
    private const string BatteryKind = "BatterySpawnPoint"; // 손전등 배터리 자리

    // 재세동기 스테이션 자리. 층마다 1곳, 복도의 남은 전화부스·아이템 자리를 먼저 쓴다(S15P31E107-432).
    private const string DefibrillatorStationKind = "DefibrillatorStationSpawnPoint";
    private static readonly string[] _stationRoomNames = { ConnectorRoomName, "LongCorridor_A" };

    // 숨는 캐비닛 수. 층마다 이만큼, 남은 전화부스 자리(벽에 붙고 앞이 빈 자리)에만 둔다(S15P31E107-529).
    private const int CabinetsPerFloor = 2;

    // 회복 아이템 포함 아이템 자리 수. 10×10칸 층 기준이고 층 넓이(가로×세로)에 비례해 늘린다.
    private const float ItemsPerBaseArea = 12f;
    private const int ItemBaseArea = 100;
    private const int RecoveryItemsPerFloor = 3;

    // 전용 방에 딸린 미션 자리. 고르지 않고 방마다 모두 남기며, MissionDirector가 방과 같은 방향으로 스폰한다.
    private static readonly string[] _roomMissionKinds = { "GlassMazeSpawnPoint" };
    private const string MissionSpotKind = "MissionSpawnPoint";

    // 잡동사니를 놓지 않는 길의 절반 폭. 플레이어·괴물이 나란히 지나갈 만큼 둔다.
    private const float ClutterLaneHalfWidth = 1.2f;

    // 복도는 계속 지나다니는 곳이라 발에 걸리지 않게 잡동사니를 줄이고 벽에 붙여서만 둔다(S15P31E107-529).
    // 개수 비율, 더 넓게 비우는 길 절반 폭, 벽(여백 포함)에서 이 거리 안에 들어와야 하는 잡동사니 가장자리 거리.
    private const float CorridorClutterShare = 0.5f;
    private const float CorridorLaneHalfWidth = 1.8f;
    private const float CorridorWallHug = 0.3f;

    // 미션·전화부스·아이템·괴물 자리 둘레에 비워 둘 거리. 미션 장치와 부스가 들어설 만큼 둔다.
    private const float ClutterSpawnClearance = 2f;

    // 시작 엘리베이터(탈출구) 문에서 이 거리 안의 스폰 자리는 쓰지 않는다. 밸브 같은 장치가 문을 막으면 탈출을 못 한다.
    private const float ExitClearRadius = 4.5f;

    // 벽에서 띄울 거리. 벽 두께와 옆 방 벽이 조금 넘어오는 것을 피한다.
    private const float ClutterWallMargin = 0.6f;
    private const int ClutterTries = 10; // 잡동사니 하나당 자리 찾기 시도 수

    // 잡동사니가 길을 끊는지 볼 때 바닥을 나누는 칸 크기와 막힌 칸을 넓힐 반지름.
    // 칸 절반(0.25m)과 합쳐 NavMesh Humanoid 몸 반지름 0.5m보다 넓게 막는다.
    private const float ClutterGridStep = 0.5f;
    private const float ClutterAgentRadius = 0.5f;

    // 전화부스(TelephoneBooth.prefab, 약 1.2 x 1.3m, 문 쪽 면이 기준점 +0.64m)가 설 자리와 문 앞 빈 공간.
    // 문 앞은 문이 열리는 1m와 플레이어가 설 자리를 합쳐 부스 앞면에서 약 1.2m까지 본다.
    private static readonly Vector3 _boothBodyHalfExtents = new Vector3(0.5f, 0.8f, 0.4f);
    private const float BoothFrontDistance = 1.25f;
    private static readonly Vector3 _boothFrontHalfExtents = new Vector3(0.55f, 0.8f, 0.6f);

    private const float MonsterMarkerHeight = 1.3f; // 예전 빨간 캡슐의 중심 높이. MonsterSpawner가 이 위치 근처에서 NavMesh를 찾는다.

    // 괴물이 플레이어 시작 위치 코앞에서 나타나지 않게 하는 최소 직선거리. 10칸 맵 기준이고 긴 변 길이에 비례해 늘린다.
    private const float MinMonsterSpawnDistance = 20f;
    private const float MinMonsterSpawnDistanceStartFloor = 30f; // 시작 층은 더 멀리
    private const int MonsterDistanceBaseSize = 10;

    // 위아래 층 벽이 같은 면에서 겹치지 않게 홀수 층 벽을 미는 거리. 눈에 안 띌 만큼만 민다.
    private const float StackedWallNudge = 0.02f;
    private static readonly float[] _loopTimings = { 0.5f, 0.8f }; // 층이 이만큼 찼을 때 고리를 만든다
    private const int MaxAttempts = 50; // 방이 목표 개수만큼 안 붙으면 다음 시드로 다시 시도

    // 백룸 모드에서 빼는 방. 안 구조·장치가 벽과 맞물려 있어(미로·밸브·CCTV) 벽을 걷으면 망가진다.
    private static readonly string[] _backroomsExcludedRooms =
    {
        "GlassMazeRoom_A",
        "ValveRoom_A",
        "ValveRoom_Mission",
        "SecurityControlRoom_A",
    };

    // 백룸 모드에서 칸 경계 중 벽을 세울 비율. 낮을수록 탁 트인다.
    private const float BackroomsWallShare = 0.12f;

    // 백룸 벽 두께(m). 벽 프리팹(공장 0.08m, 오피스 약 0.26m)은 얇아 탁 트인 홀에서 종이처럼 보인다.
    private const float BackroomsWallThickness = 0.3f;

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
        public float Weight = 1f; // 일반 방끼리 뽑힐 확률 (RoomCatalog.RoomRules)
        public int MinPerMap;
        public int MaxPerMap; // 0이면 제한 없음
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
        public OpenDoor Partner;
    }

    // 판마다 시드로 고르는 맵 테마(공장·오피스 등). 다른 테마와 비교한 뽑힐 확률이 Weight다.
    [System.Serializable]
    private sealed class CatalogChoice
    {
        public RoomCatalog Catalog;

        [Min(0f)]
        public float Weight = 1f;
    }

    [SerializeField]
    private RoomCatalog _catalog; // 테마 목록이 비어 있을 때 쓰는 기본 카탈로그

    [SerializeField]
    private CatalogChoice[] _catalogChoices = System.Array.Empty<CatalogChoice>();

    [SerializeField]
    private bool _generateOnAwake; // 혼자 테스트하는 씬(ProcGenTest)에서만 켠다

    [SerializeField]
    private int _fixedSeed; // 0이면 매번 랜덤 (Generate On Awake일 때만 쓴다)

    private static TempMapGenerator _instance;

    // 다른 오브젝트의 Start보다 먼저 맵이 있어야 PlayerStart를 찾을 수 있으므로 Awake에서 만든다.
    private void Awake()
    {
        _instance = this;
        if (_generateOnAwake)
        {
            Generate(
                _fixedSeed != 0 ? _fixedSeed : System.Environment.TickCount & 0x7fffffff,
                true
            );
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    // 멀티에서는 서버가 정한 시드로 모든 피어가 이 함수를 불러 같은 맵을 만든다.
    // 같은 맵이 나오려면 생성 중 랜덤은 전달받은 System.Random만 쓴다(UnityEngine.Random 금지).
    // NavMesh는 괴물 AI가 도는 서버만 굽는다.
    // stage(완료한 판 수 + 1)보다 MinStage가 큰 맵 종류는 고르지 않는다. 모든 피어가 같은 값을 넘겨야 한다.
    internal static void Generate(int seed, bool bakeNavMesh, int stage = 1)
    {
        var generator = _instance != null ? _instance : FindAnyObjectByType<TempMapGenerator>();
        var catalog = generator != null ? generator.PickCatalog(seed) : null;
        if (catalog == null || catalog.ClosedDoorWall == null || catalog.PlainWall == null)
        {
            Debug.LogError(
                "[TempMapGenerator] 씬에 TempMapGenerator와 벽 프리팹이 채워진 RoomCatalog가 있어야 합니다. 무료 에셋을 임포트했는지 확인하세요."
            );
            return;
        }

        var templates = LoadTemplates(catalog);
        if (
            !templates.Any(t => t.Prefab.name == StartRoomName)
            || !templates.Any(t => t.Prefab.name == StairRoomName)
            || !templates.Any(t => t.Prefab.name == ConnectorRoomName)
            || !templates.Any(t => t.Prefab.name == PassageRoomName)
        )
        {
            Debug.LogWarning(
                $"[TempMapGenerator] RoomCatalog에 {StartRoomName}, {StairRoomName}, {ConnectorRoomName}, {PassageRoomName} 프리팹이 있어야 생성할 수 있습니다."
            );
            return;
        }

        // 맵 종류는 시드로 고른다. 그 종류로 MaxAttempts번 모두 실패하면 다음 종류로 넘어가 맵이 빠지지 않게 한다.
        foreach (var layout in LayoutOrder(catalog, stage, seed))
        {
            // 같은 시드면 같은 Random 순서가 나오므로 항상 같은 맵이 만들어진다.
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var random = new System.Random(seed + attempt);
                List<Placement> rooms;
                List<OpenDoor> doors;
                string report;
                bool laidOut;
                if (layout.Backrooms)
                {
                    laidOut = TryBackroomsLayout(
                        templates,
                        layout,
                        catalog.MinMissionSpots,
                        random,
                        out rooms,
                        out doors,
                        out report
                    );
                }
                else
                {
                    laidOut = layout.Ring
                        ? TryRingLayout(
                            templates,
                            layout,
                            catalog.MinMissionSpots,
                            random,
                            out rooms,
                            out doors,
                            out report
                        )
                        : TryLayout(
                            templates,
                            layout,
                            catalog.MinMissionSpots,
                            random,
                            out rooms,
                            out doors,
                            out report
                        );
                }

                if (laidOut)
                {
                    Build(catalog, layout, rooms, doors, random, bakeNavMesh, out var spawnReport);
                    Debug.Log(
                        $"[TempMapGenerator] seed={seed + attempt} (시도 {attempt + 1}회) 테마 {catalog.name} 맵 종류 {layout.Name} {layout.Width}x{layout.Depth}칸\n{report}{spawnReport}"
                    );
                    return;
                }
            }

            Debug.LogWarning(
                $"[TempMapGenerator] seed={seed} 맵 종류 {layout.Name}로 {MaxAttempts}회 시도했지만 실패해 다음 종류로 만듭니다."
            );
        }

        Debug.LogError(
            $"[TempMapGenerator] seed={seed}부터 모든 맵 종류로 {MaxAttempts}회씩 시도했지만 맵 생성 실패"
        );
    }

    // 테마도 시드로 골라 모든 피어가 같은 테마를 만든다.
    private RoomCatalog PickCatalog(int seed)
    {
        var choices = _catalogChoices
            .Where(c => c != null && c.Catalog != null && c.Weight > 0f)
            .ToList();
        if (choices.Count == 0)
        {
            return _catalog;
        }

        double pick = SeedFraction(seed, 0u) * choices.Sum(c => c.Weight);
        foreach (var choice in choices)
        {
            pick -= choice.Weight;
            if (pick < 0)
            {
                return choice.Catalog;
            }
        }

        return choices[choices.Count - 1].Catalog;
    }

    // 시드는 접속 시각이라 판마다 조금씩만 다르고, System.Random의 첫 값은 비슷한 시드끼리 비슷하게 나온다.
    // 그대로 쓰면 한쪽으로 몰리므로 시드를 해시로 섞어 0~1 값을 만든다(murmur3 마무리 단계). salt가 다르면 서로 다른 값이 나온다.
    private static double SeedFraction(int seed, uint salt)
    {
        uint hash = unchecked(((uint)seed ^ salt) * 0x9E3779B1u);
        hash ^= hash >> 16;
        hash = unchecked(hash * 0x85EBCA6Bu);
        hash ^= hash >> 13;
        hash = unchecked(hash * 0xC2B2AE35u);
        hash ^= hash >> 16;
        return hash / 4294967296.0;
    }

    // 확률이 정해진 맵 종류(백룸 등)를 먼저 굴리고, 아니면 가중치로 고른다. 실패했을 때의 대체 후보가 뒤에 붙는다.
    private static List<RoomCatalog.MapLayout> LayoutOrder(RoomCatalog catalog, int stage, int seed)
    {
        // 테마 선택(salt 0)과 겹치지 않게 다른 salt로 한 번만 굴린다. 확률 맵이 여럿이면 [0,1)을 목록 순서대로
        // 각자의 Chance만큼 나눠 가져서, 서로의 확률을 줄이지 않는다(백룸 0.1·안개 0.1이면 각각 정확히 10%).
        RoomCatalog.MapLayout chancePick = null;
        double roll = SeedFraction(seed, 0x6C8E9CF5u);
        double upper = 0;
        foreach (
            var chanced in catalog.Layouts.Where(l =>
                l != null && l.Chance > 0f && l.MinStage <= stage
            )
        )
        {
            upper += chanced.Chance;
            if (roll < upper)
            {
                chancePick = chanced;
                break;
            }
        }

        var order = WeightedLayoutOrder(catalog, stage, new System.Random(seed));
        if (chancePick != null)
        {
            order.Insert(0, chancePick);
        }

        return order;
    }

    // 가중치에 비례해 고른 맵 종류를 맨 앞에 두고, 나머지는 목록 순서대로 뒤에 둔다.
    // 아직 나올 단계가 아닌 맵 종류는 실패했을 때의 대체 후보에도 넣지 않는다.
    private static List<RoomCatalog.MapLayout> WeightedLayoutOrder(
        RoomCatalog catalog,
        int stage,
        System.Random random
    )
    {
        var layouts = catalog
            .Layouts.Where(l => l != null && l.Chance <= 0f && l.Weight > 0f && l.MinStage <= stage)
            .ToList();
        if (layouts.Count == 0)
        {
            return new List<RoomCatalog.MapLayout> { _defaultLayout };
        }

        double pick = random.NextDouble() * layouts.Sum(l => l.Weight);
        var picked = layouts[layouts.Count - 1];
        foreach (var layout in layouts)
        {
            pick -= layout.Weight;
            if (pick < 0)
            {
                picked = layout;
                break;
            }
        }

        layouts.Remove(picked);
        layouts.Insert(0, picked);
        return layouts;
    }

    // 프리팹을 실제로 만들지 않고 프리팹 안의 위치 정보만 읽는다.
    private static List<Template> LoadTemplates(RoomCatalog catalog)
    {
        var templates = new List<Template>();
        foreach (var prefab in catalog.Rooms.Where(r => r != null))
        {
            var template = new Template { Prefab = prefab };
            var rule = catalog.RoomRules.FirstOrDefault(r => r != null && r.Room == prefab);
            if (rule != null)
            {
                template.Weight = rule.Weight;
                template.MinPerMap = rule.MinPerMap;
                template.MaxPerMap = rule.MaxPerMap;
            }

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
        RoomCatalog.MapLayout layout,
        int minMissionSpots,
        System.Random random,
        out List<Placement> rooms,
        out List<OpenDoor> doors,
        out string report
    )
    {
        rooms = new List<Placement>();
        var placements = rooms; // out 매개변수는 람다 안에서 쓸 수 없어 같은 목록을 지역 변수로 둔다
        doors = new List<OpenDoor>();
        var occupied = new HashSet<(int, int, int)>(); // 이미 방이 차지한 (층, x칸, z칸)
        // 위층 엘리베이터 문 앞 칸. 방은 못 놓고, 층을 다 키운 뒤 통로로 잇는 데만 쓴다.
        var reserved = new HashSet<(int, int, int)>();
        var start = templates.First(t => t.Prefab.name == StartRoomName);
        var stair = templates.First(t => t.Prefab.name == StairRoomName);
        var connector = templates.First(t => t.Prefab.name == ConnectorRoomName);
        var shaft = templates.FirstOrDefault(t => t.Prefab.name == ShaftRoomName);
        var passage = templates.First(t => t.Prefab.name == PassageRoomName);
        // 시작 방·계단실·층 이동 엘리베이터·통로 조각은 정해진 때만 놓으므로 랜덤 후보에서 뺀다.
        var normal = templates
            .Where(t => t != stair && t != start && t != shaft && t != passage)
            .ToList();
        // 층 이동 엘리베이터는 모든 층을 관통하므로 1층에서만, 맵에 1개 놓는다.
        bool needShaft = shaft != null;
        Placement placedShaft = null;
        var counts = new int[Floors];
        var targets = new int[Floors];
        var log = new System.Text.StringBuilder();

        // 시작 방은 격자 가운데쯤에 놓아 사방으로 뻗을 공간을 남긴다. 10칸 맵에서는 예전과 같은 (4, 3)칸이다.
        var first = new Placement
        {
            Room = start,
            Origin = new Vector3(
                Mathf.FloorToInt(layout.Width * 0.4f) * Tile,
                0f,
                Mathf.FloorToInt(layout.Depth * 0.3f) * Tile
            ),
        };
        Commit(first, rooms, doors, occupied);
        counts[0] = 1;

        // 층 단위로 키운다. 1층에서 계단실을 붙이면 그 위쪽 문이 2층의 첫 열린 문이 된다.
        for (int level = 0; level < Floors; level++)
        {
            targets[level] = random.Next(layout.MinRooms, layout.MaxRooms + 1);
            bool needStair = level < Floors - 1; // 맨 위층이 아니면 계단실이 꼭 필요하다
            int wantLoops = random.Next(layout.MinLoops, layout.MaxLoops + 1);
            int loopTimingIndex = 0;

            for (int step = 0; step < 300 && counts[level] < targets[level]; step++)
            {
                // 층이 다 차면 빈 칸을 향한 열린 문이 거의 안 남으므로, 중간중간 고리를 먼저 만든다.
                if (
                    loopTimingIndex < _loopTimings.Length
                    && counts[level] >= targets[level] * _loopTimings[loopTimingIndex]
                )
                {
                    loopTimingIndex++;
                    CarveLoops(
                        level,
                        wantLoops,
                        layout,
                        normal,
                        passage,
                        rooms,
                        doors,
                        occupied,
                        reserved,
                        random
                    );
                }

                var open = doors
                    .Where(d =>
                        !d.Connected && d.Level == level && !(d.Owner == placedShaft && d.Level > 0)
                    )
                    .ToList();
                if (open.Count == 0)
                {
                    break;
                }

                var target = open[random.Next(open.Count)];
                // 계단실은 층의 방이 절반쯤 찼을 때 붙인다. 시작 방 바로 옆에 계단이 생기는 걸 줄인다.
                bool placeStair = needStair && counts[level] >= targets[level] / 2;
                // 엘리베이터는 1층이 거의 찼을 때 붙여 계단실과 떨어진 곳에 생기게 한다.
                bool placeShaft =
                    !placeStair && needShaft && level == 0 && counts[level] >= targets[level] - 2;
                List<Template> pool;
                if (placeStair)
                {
                    pool = new List<Template> { stair };
                }
                else if (placeShaft)
                {
                    pool = new List<Template> { shaft };
                }
                else
                {
                    pool = NormalPool(normal, connector, placements, open.Count, random);
                }

                if (TryAttach(pool, target, layout, occupied, reserved, random, out var placed))
                {
                    Commit(placed, rooms, doors, occupied);
                    counts[level]++;
                    if (placed.Room == stair)
                    {
                        needStair = false;
                    }

                    if (placed.Room == shaft)
                    {
                        needShaft = false;
                        placedShaft = placed;
                        foreach (var d in doors.Where(d => d.Owner == placed && d.Level > 0))
                        {
                            reserved.Add(OutsideCell(d));
                        }
                    }
                }
            }

            if (counts[level] < layout.MinRooms || needStair || (level == 0 && needShaft))
            {
                report = null;
                return false;
            }

            // 한 층은 모두 이어져야 한다. 계단 쪽과 엘리베이터 쪽 구역이 따로 자라면 잇는다.
            // (엘리베이터로만 갈 수 있는 구역은 고난이도 맵 아이디어로 남겨 둔다.)
            if (
                !ConnectFloor(
                    level,
                    normal,
                    passage,
                    layout,
                    rooms,
                    doors,
                    occupied,
                    reserved,
                    random
                )
            )
            {
                report = null;
                return false;
            }

            // 중간에 못 채운 고리는 층이 다 찬 뒤 한 번 더 시도한다.
            CarveLoops(
                level,
                wantLoops,
                layout,
                normal,
                passage,
                rooms,
                doors,
                occupied,
                reserved,
                random
            );

            // 고리를 못 만들었어도 가지형 층으로 그대로 쓴다.
            int loops = CountLoops(level, rooms, doors);

            // 기획 규칙: 층마다 전화부스 1개 이상. 맵 종류가 정한 수만큼 후보 자리가 있어야 한다.
            if (TelephoneSpots(level, rooms) < layout.TelephonesPerFloor)
            {
                report = null;
                return false;
            }

            int passages = rooms.Count(r => r.Room == passage && r.BaseLevel == level);
            log.AppendLine(
                $"{level + 1}층: 방 {counts[level]}개 (목표 {targets[level]}), 통로 조각 {passages}개, 순환 고리 {loops}개"
            );
        }

        // 엘리베이터의 층 문이 하나라도 막히면 그 층에서 내릴 수 없으므로 다시 생성한다.
        if (placedShaft != null && doors.Any(d => d.Owner == placedShaft && !d.Connected))
        {
            report = null;
            return false;
        }

        if (!HasRequiredRoomsAndSpots(normal, rooms, minMissionSpots))
        {
            report = null;
            return false;
        }

        log.AppendLine($"층 이동 엘리베이터: {(placedShaft != null ? "있음" : "없음")}");
        report = FinishReport(log, rooms, doors);
        return true;
    }

    // 백룸 모드(MapLayout.Backrooms) 배치. 1층 격자를 방으로 빈틈없이 채운다.
    // 방 벽은 Build에서 모두 걷어 한 홀로 만들므로 문을 맞물리지 않는다. 남는 칸은 1칸 통로 조각으로 메운다.
    // 시작 엘리베이터만 벽이 남으므로 가장자리(반대편으로 넘어가는 이음새)에서 떨어뜨려 놓는다.
    private static bool TryBackroomsLayout(
        List<Template> templates,
        RoomCatalog.MapLayout layout,
        int minMissionSpots,
        System.Random random,
        out List<Placement> rooms,
        out List<OpenDoor> doors,
        out string report
    )
    {
        var placed = new List<Placement>();
        rooms = placed;
        doors = new List<OpenDoor>();
        report = null;
        var occupied = new HashSet<(int, int, int)>();
        var start = templates.First(t => t.Prefab.name == StartRoomName);
        var passage = templates.First(t => t.Prefab.name == PassageRoomName);
        var pool = templates
            .Where(t =>
                t.Levels == 1
                && t != start
                && t != passage
                && t.Prefab.name != ShaftRoomName
                && !_backroomsExcludedRooms.Contains(t.Prefab.name)
            )
            .ToList();

        void Place(Placement room)
        {
            placed.Add(room);
            occupied.UnionWith(Cells(room));
        }

        Place(
            PlaceAt(
                start,
                random.Next(2, layout.Width - 2),
                random.Next(2, layout.Depth - 2),
                random.Next(4) * 90f
            )
        );

        // 칸을 섞은 순서대로 돌며 빈 칸을 남서쪽 모서리로 하는 방을 가중치 순으로 넣어 본다.
        var cells = Shuffle(
            Enumerable
                .Range(0, layout.Width * layout.Depth)
                .Select(i => (X: i % layout.Width, Z: i / layout.Width))
                .ToList(),
            random
        );
        foreach (var (x, z) in cells)
        {
            if (occupied.Contains((0, x, z)))
            {
                continue;
            }

            var fit = WeightedShuffle(
                    pool.Where(t => t.MaxPerMap == 0 || PlacedCount(placed, t) < t.MaxPerMap),
                    random
                )
                .SelectMany(t =>
                    Shuffle(new List<int> { 0, 1, 2, 3 }, random)
                        .Select(turn => PlaceAt(t, x, z, turn * 90f))
                )
                .FirstOrDefault(p =>
                    Cells(p).All(c => InBounds(c, layout) && !occupied.Contains(c))
                );
            Place(fit ?? PlaceAt(passage, x, z, 0f));
        }

        int missionSpots = rooms.Sum(r => r.Room.Spawns.Count(s => s.Kind == MissionSpotKind));
        int telephones = TelephoneSpots(0, rooms);
        var log = new System.Text.StringBuilder();
        log.AppendLine(
            $"백룸 모드: 방 {rooms.Count}개, 미션 자리 {missionSpots}개, 전화부스 자리 {telephones}개"
        );
        report = FinishReport(log, rooms, doors);
        return missionSpots >= minMissionSpots && telephones >= layout.TelephonesPerFloor;
    }

    // 회전한 방이 (x, z) 칸을 남서쪽 모서리로 차지하도록 기준점을 옮겨 놓는다.
    private static Placement PlaceAt(Template room, int x, int z, float yaw)
    {
        var size =
            Quaternion.Euler(0f, yaw, 0f) * new Vector3(room.Width * Tile, 0f, room.Depth * Tile);
        return new Placement
        {
            Room = room,
            Origin = Snap(
                new Vector3(x * Tile - Mathf.Min(0f, size.x), 0f, z * Tile - Mathf.Min(0f, size.z))
            ),
            Yaw = yaw,
        };
    }

    // 순환형 맵(MapLayout.Ring) 배치. 구역을 잇는 계단실 6개를 먼저 박고, 구역마다 방을 채워 하나로 잇는다.
    //   1층 왼쪽(시작 방) ─ 가운데 계단 ─ 2층 가운데 ─ 가운데 계단 ─ 1층 오른쪽
    //   1층 양 끝 ─ 계단실 두 개를 이은 계단탑(2층 가운데와 안 이어짐) ─ 3층
    // 1층 좌우는 빈 칸 한 줄로 갈리고, 2층 가운데와 3층 사이엔 계단이 없어 동선 전체가 고리 하나가 된다.
    // 층 이동 엘리베이터는 모든 층에 서서 고리를 끊으므로 놓지 않는다.
    private static bool TryRingLayout(
        List<Template> templates,
        RoomCatalog.MapLayout layout,
        int minMissionSpots,
        System.Random random,
        out List<Placement> rooms,
        out List<OpenDoor> doors,
        out string report
    )
    {
        rooms = new List<Placement>();
        doors = new List<OpenDoor>();
        report = null;
        var occupied = new HashSet<(int, int, int)>();
        var reserved = new HashSet<(int, int, int)>(); // 엘리베이터가 없어 비워 둔다
        var start = templates.First(t => t.Prefab.name == StartRoomName);
        var stair = templates.First(t => t.Prefab.name == StairRoomName);
        var connector = templates.First(t => t.Prefab.name == ConnectorRoomName);
        var passage = templates.First(t => t.Prefab.name == PassageRoomName);
        var normal = templates
            .Where(t => t != stair && t != start && t != passage && t.Prefab.name != ShaftRoomName)
            .ToList();
        // 구역 출발점을 잇는 긴 통로의 곧은 구간에 쓸 폭 1칸 복도(Corridor_A 3칸, LongCorridor_A 4칸)
        var straightRooms = templates
            .Where(t => t.Width == 1 && _stationRoomNames.Contains(t.Prefab.name))
            .ToList();

        Commit(
            new Placement
            {
                Room = start,
                Origin = new Vector3(
                    Mathf.FloorToInt(layout.Width * 0.2f) * Tile,
                    0f,
                    Mathf.FloorToInt(layout.Depth * 0.3f) * Tile
                ),
            },
            rooms,
            doors,
            occupied
        );

        // 계단을 놓는 동안 앞서 놓은 방·계단의 문 앞 칸을 비워 둔다. 막히면 그 문으로 드나들 수 없다.
        var doorways = new HashSet<(int, int, int)>(doors.Select(OutsideCell));
        bool anchored =
            AnchorStair(
                stair,
                RingZone.Left,
                RingZone.Middle,
                layout,
                rooms,
                doors,
                occupied,
                doorways,
                random
            )
            && AnchorStair(
                stair,
                RingZone.Right,
                RingZone.Middle,
                layout,
                rooms,
                doors,
                occupied,
                doorways,
                random
            )
            && AnchorTower(
                stair,
                RingZone.Left,
                RingZone.LeftTower,
                layout,
                rooms,
                doors,
                occupied,
                doorways,
                random
            )
            && AnchorTower(
                stair,
                RingZone.Right,
                RingZone.RightTower,
                layout,
                rooms,
                doors,
                occupied,
                doorways,
                random
            );
        if (!anchored)
        {
            return false;
        }

        // 1층 한쪽과 2층 가운데는 층 하나의 절반 크기라 방도 절반만 둔다.
        int target = random.Next(layout.MinRooms, layout.MaxRooms + 1);
        int half = Mathf.Max(3, target / 2);
        var zones = new (int Level, RingZone Zone, int Count)[]
        {
            (0, RingZone.Left, half),
            (0, RingZone.Right, half),
            (1, RingZone.Middle, half),
            (2, RingZone.Top, target),
        };
        foreach (var (level, zone, count) in zones)
        {
            // 구역 안의 출발점(시작 방·계단 입구)이 여럿이라 따로 키우면 문이 안 맞은 채 공간을 메워 버린다.
            // 방을 키우기 전에 출발점끼리 통로로 먼저 잇고, 방은 그 뒤에 붙인다.
            if (
                !LinkRingZone(
                    level,
                    zone,
                    layout,
                    passage,
                    straightRooms,
                    rooms,
                    doors,
                    occupied,
                    random
                )
            )
            {
                return false;
            }

            GrowRingZone(
                level,
                zone,
                count,
                normal,
                connector,
                layout,
                rooms,
                doors,
                occupied,
                reserved,
                random
            );
        }

        var log = new System.Text.StringBuilder();
        int wantLoops = random.Next(layout.MinLoops, layout.MaxLoops + 1);
        for (int level = 0; level < Floors; level++)
        {
            CarveLoops(
                level,
                wantLoops,
                layout,
                normal,
                passage,
                rooms,
                doors,
                occupied,
                reserved,
                random
            );
            if (TelephoneSpots(level, rooms) < layout.TelephonesPerFloor)
            {
                return false;
            }

            int floorRooms = rooms.Count(r => r.BaseLevel == level && r.Room != passage);
            log.AppendLine(
                $"{level + 1}층: 방 {floorRooms}개, 순환 고리 {CountLoops(level, rooms, doors)}개"
            );
        }

        if (!HasRequiredRoomsAndSpots(normal, rooms, minMissionSpots))
        {
            return false;
        }

        log.AppendLine($"순환형 맵: 구역별 방 목표 {half}개, 3층 {target}개");
        report = FinishReport(log, rooms, doors);
        return true;
    }

    // 순환형 맵에서 칸이 속한 구역. 1층은 가운데 한 줄을 비워 좌우로 가르고,
    // 2층은 그 빈 줄 위 가운데(좌우 구역에 3칸씩 걸침)와 양 끝 계단탑 자리만 쓰며, 3층은 전부 쓴다.
    private enum RingZone
    {
        None,
        Left,
        Right,
        Middle,
        LeftTower,
        RightTower,
        Top,
    }

    private const int RingMiddleReach = 3; // 2층 가운데가 빈 줄에서 양쪽으로 뻗는 칸 수
    private const int RingTowerWidth = 4; // 계단실(2×2칸) 두 개가 맞붙어 설 폭

    private static RingZone RingZoneOf((int Level, int X, int Z) cell, RoomCatalog.MapLayout layout)
    {
        int gap = layout.Width / 2;
        if (cell.Level >= 2)
        {
            return RingZone.Top;
        }

        if (cell.Level == 0)
        {
            if (cell.X == gap)
            {
                return RingZone.None;
            }

            return cell.X < gap ? RingZone.Left : RingZone.Right;
        }

        if (Mathf.Abs(cell.X - gap) <= RingMiddleReach)
        {
            return RingZone.Middle;
        }

        if (cell.X < RingTowerWidth)
        {
            return RingZone.LeftTower;
        }

        return cell.X >= layout.Width - RingTowerWidth ? RingZone.RightTower : RingZone.None;
    }

    // 문 안쪽 칸(문이 달린 방 쪽)의 구역
    private static RingZone DoorZone(OpenDoor door, RoomCatalog.MapLayout layout)
    {
        var p = door.Position - door.Facing * (Tile / 2f);
        return RingZoneOf(
            (door.Level, Mathf.FloorToInt(p.x / Tile), Mathf.FloorToInt(p.z / Tile)),
            layout
        );
    }

    private static RingZone RoomZone(Placement room, int level, RoomCatalog.MapLayout layout) =>
        RingZoneOf(Cells(room).First(c => c.Item1 == level), layout);

    // 계단실을 아래층 칸은 lower, 위층 칸은 upper 구역에 걸치게 박는다. 문 앞 칸도 같은 구역의 빈 칸이어야 한다.
    private static bool AnchorStair(
        Template stair,
        RingZone lower,
        RingZone upper,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> doorways,
        System.Random random
    )
    {
        var placed = Shuffle(StairSpots(stair, 0, layout).ToList(), random)
            .FirstOrDefault(c => FitsRing(c, lower, upper, -1, layout, occupied, doorways));
        if (placed == null)
        {
            return false;
        }

        Anchor(placed, rooms, doors, occupied, doorways);
        return true;
    }

    // 1층 끝에서 3층까지 오르는 계단탑. 아래 계단의 2층 문에 위 계단의 1층 쪽 문을 맞대어 얹는다.
    // 2층 칸은 tower 구역 안에만 있어 2층 가운데와 이어지지 않는다.
    private static bool AnchorTower(
        Template stair,
        RingZone lower,
        RingZone tower,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> doorways,
        System.Random random
    )
    {
        var tops = Shuffle(StairSpots(stair, 1, layout).ToList(), random);
        foreach (var bottom in Shuffle(StairSpots(stair, 0, layout).ToList(), random))
        {
            if (!FitsRing(bottom, lower, tower, -1, layout, occupied, doorways))
            {
                continue;
            }

            var withBottom = new HashSet<(int, int, int)>(occupied.Concat(Cells(bottom)));
            var top = tops.FirstOrDefault(c =>
                Joins(bottom, c)
                && FitsRing(c, tower, RingZone.Top, 0, layout, withBottom, doorways)
            );
            if (top != null)
            {
                Anchor(bottom, rooms, doors, occupied, doorways);
                Anchor(top, rooms, doors, occupied, doorways);
                return true;
            }
        }

        return false;
    }

    // 격자의 모든 자리·회전에 놓은 계단실. 회전하면 기준점 반대쪽으로 뻗으므로 맵 끝 한 칸까지 본다.
    private static IEnumerable<Placement> StairSpots(
        Template stair,
        int baseLevel,
        RoomCatalog.MapLayout layout
    )
    {
        for (int x = 0; x <= layout.Width; x++)
        {
            for (int z = 0; z <= layout.Depth; z++)
            {
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    yield return new Placement
                    {
                        Room = stair,
                        Origin = new Vector3(x * Tile, 0f, z * Tile),
                        Yaw = yaw,
                        BaseLevel = baseLevel,
                    };
                }
            }
        }
    }

    // 계단 칸이 구역 안의 빈 칸이고, 문 앞 칸(skipDoorLevel 층 문 제외)도 같은 구역의 빈 칸인지 본다.
    private static bool FitsRing(
        Placement stair,
        RingZone lower,
        RingZone upper,
        int skipDoorLevel,
        RoomCatalog.MapLayout layout,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> doorways
    )
    {
        RingZone ZoneAt(int level) => level == stair.BaseLevel ? lower : upper;
        bool Free((int Level, int X, int Z) c) =>
            InBounds(c, layout)
            && !occupied.Contains(c)
            && RingZoneOf(c, layout) == ZoneAt(c.Level);

        if (!Cells(stair).All(c => Free(c) && !doorways.Contains(c)))
        {
            return false;
        }

        return stair
            .Room.Doors.Where(d => d.Level != skipDoorLevel)
            .All(d => Free(OutsideCell(StairDoor(stair, d))));
    }

    // 아래 계단의 2층 문과 위 계단의 1층 쪽 문이 같은 자리에서 마주 보는지
    private static bool Joins(Placement bottom, Placement top)
    {
        var up = StairDoor(bottom, bottom.Room.Doors.First(d => d.Level == 1));
        var down = StairDoor(top, top.Room.Doors.First(d => d.Level == 0));
        return (up.Position - down.Position).sqrMagnitude < 0.01f
            && Vector3.Dot(up.Facing, down.Facing) < -0.99f;
    }

    private static OpenDoor StairDoor(Placement stair, Door door) =>
        new OpenDoor
        {
            Owner = stair,
            Door = door,
            Position = stair.ToWorld(door.Position),
            Facing = stair.Rotation * door.Facing,
            Level = stair.BaseLevel + door.Level,
        };

    private static void Anchor(
        Placement stair,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> doorways
    )
    {
        Commit(stair, rooms, doors, occupied);
        foreach (var door in doors.Where(d => d.Owner == stair && !d.Connected))
        {
            doorways.Add(OutsideCell(door));
        }
    }

    // zone 안의 떨어진 묶음을 통로로 잇는다. 아직 방이 없을 때 하므로 통로가 길어질 수 있어
    // 곧은 구간은 긴 복도 방(straightRooms)으로 채운다.
    // 첫 통로가 출발점 문을 써 버리면 다음 묶음은 그 통로의 옆문으로 이어야 하므로 통로 문도 쓴다.
    private static bool LinkRingZone(
        int level,
        RingZone zone,
        RoomCatalog.MapLayout layout,
        Template passage,
        List<Template> straightRooms,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        System.Random random
    )
    {
        for (int guard = 0; guard < 10; guard++)
        {
            var groups = FloorComponents(level, rooms, doors)
                .Where(g => RoomZone(g.Key, level, layout) == zone)
                .ToDictionary(g => g.Key, g => g.Value);
            if (groups.Values.Distinct().Count() <= 1)
            {
                return true;
            }

            bool carved = TryCarveBest(
                level,
                (a, b) =>
                    groups.TryGetValue(a.Owner, out int ga)
                    && groups.TryGetValue(b.Owner, out int gb)
                    && ga != gb
                        ? 0
                        : -1,
                layout.Width + layout.Depth,
                layout,
                passage,
                rooms,
                doors,
                occupied,
                random,
                fromPassages: true,
                straightRooms: straightRooms
            );
            if (!carved)
            {
                return false;
            }
        }

        return false;
    }

    // zone의 열린 문에 방을 붙여 count개까지 키운다. 못 채워도 그대로 두고 자리 검사에 맡긴다.
    private static void GrowRingZone(
        int level,
        RingZone zone,
        int count,
        List<Template> normal,
        Template connector,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> reserved,
        System.Random random
    )
    {
        int added = 0;
        for (int step = 0; step < 300 && added < count; step++)
        {
            var open = doors
                .Where(d => !d.Connected && d.Level == level && DoorZone(d, layout) == zone)
                .ToList();
            if (open.Count == 0)
            {
                return;
            }

            var pool = NormalPool(normal, connector, rooms, open.Count, random);
            if (
                TryAttach(
                    pool,
                    open[random.Next(open.Count)],
                    layout,
                    occupied,
                    reserved,
                    random,
                    out var room
                )
            )
            {
                Commit(room, rooms, doors, occupied);
                added++;
            }
        }
    }

    // 가중치대로 섞되 최대 개수에 닿은 방은 빼고, 최소 개수를 못 채운 방을 먼저 시도한다.
    // 문이 1개뿐인 방만 붙으면 금방 막다른 길이 되므로, 열린 문이 적을 땐 복도를 먼저 시도한다.
    private static List<Template> NormalPool(
        List<Template> normal,
        Template connector,
        List<Placement> rooms,
        int openCount,
        System.Random random
    )
    {
        var pool = WeightedShuffle(
                normal.Where(t => t.MaxPerMap == 0 || PlacedCount(rooms, t) < t.MaxPerMap),
                random
            )
            .OrderByDescending(t => PlacedCount(rooms, t) < t.MinPerMap)
            .ToList();
        if (openCount <= 3)
        {
            pool = pool.OrderByDescending(t => t == connector).ToList();
        }

        return pool;
    }

    // 한 층의 떨어진 구역을 일반 방으로, 그게 안 되면 통로 조각으로 잇는다. 다 이어졌으면 true.
    private static bool ConnectFloor(
        int level,
        List<Template> normal,
        Template passage,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> reserved,
        System.Random random
    )
    {
        for (int guard = 0; guard < 10 && CountComponents(level, rooms, doors) > 1; guard++)
        {
            var groups = FloorComponents(level, rooms, doors);
            if (
                TryBridge(
                    level,
                    (a, b) => groups[a.Owner] != groups[b.Owner],
                    normal,
                    layout,
                    rooms,
                    doors,
                    occupied,
                    reserved,
                    random
                )
            )
            {
                continue;
            }

            if (
                !TryCarveBest(
                    level,
                    (a, b) => groups[a.Owner] != groups[b.Owner] ? 0 : -1,
                    MaxPassageRun,
                    layout,
                    passage,
                    rooms,
                    doors,
                    occupied,
                    random
                )
            )
            {
                break;
            }
        }

        return CountComponents(level, rooms, doors) <= 1;
    }

    private static int TelephoneSpots(int level, List<Placement> rooms) =>
        rooms.Sum(r =>
            r.Room.Spawns.Count(s =>
                s.Kind == "TelephoneSpawnPoint" && r.BaseLevel + s.Level == level
            )
        );

    // 꼭 나와야 하는 방(RoomCatalog.RoomRules의 MinPerMap)과 미션 자리(일반 + 방 전용)가 충분한지 본다.
    // 미션 자리가 모자라면 MissionDirector가 미션을 덜 놓고 탈출 목표도 줄어드므로 다시 생성한다.
    private static bool HasRequiredRoomsAndSpots(
        List<Template> normal,
        List<Placement> rooms,
        int minMissionSpots
    )
    {
        if (normal.Any(t => PlacedCount(rooms, t) < t.MinPerMap))
        {
            return false;
        }

        int missionSpots = rooms.Sum(r =>
            r.Room.Spawns.Count(s =>
                s.Kind == MissionSpotKind || _roomMissionKinds.Contains(s.Kind)
            )
        );
        return missionSpots >= minMissionSpots;
    }

    private static string FinishReport(
        System.Text.StringBuilder log,
        List<Placement> rooms,
        List<OpenDoor> doors
    )
    {
        foreach (var room in rooms)
        {
            log.AppendLine(
                $"  {room.BaseLevel + 1}F {room.Room.Prefab.name} 위치 {room.Origin} 회전 {room.Yaw}"
            );
        }

        int closed = doors.Count(d => !d.Connected);
        log.AppendLine($"이어진 문 {doors.Count(d => d.Connected) / 2}쌍, 막은 문 {closed}개");
        return log.ToString();
    }

    // 열린 문(target)에 붙일 수 있는 방을 찾는다.
    private static bool TryAttach(
        List<Template> pool,
        OpenDoor target,
        RoomCatalog.MapLayout layout,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> reserved,
        System.Random random,
        out Placement placed
    )
    {
        placed = Candidates(pool, target, layout, occupied, random)
            .FirstOrDefault(c => !Cells(c).Any(reserved.Contains));
        return placed != null;
    }

    // target에 붙일 수 있는 방 위치를 차례로 돌려준다. 차지할 칸이 비어 있고 층 범위 안인 것만 낸다.
    // 후보 방의 문 하나를 골라, 그 문이 target과 마주 보도록 회전한 뒤 위치를 역산한다.
    private static IEnumerable<Placement> Candidates(
        List<Template> pool,
        OpenDoor target,
        RoomCatalog.MapLayout layout,
        HashSet<(int, int, int)> occupied,
        System.Random random,
        int multiLevelAttachLevel = 0
    )
    {
        foreach (var room in pool)
        {
            foreach (var door in Shuffle(room.Doors, random))
            {
                // 계단실처럼 여러 층짜리 방은 맨 아래층 문으로만 붙여 위층으로 뻗게 한다.
                // 위층 문으로 붙으면 이미 다 만든 아래층으로 내려가 다음 층이 시작되지 않는다.
                // 순환형 맵은 2층에서 아직 비어 있는 1층 오른쪽으로 내려갈 때만 위층 문(1)으로 붙인다.
                int baseLevel = target.Level - door.Level;
                if (room.Levels > 1 && door.Level != multiLevelAttachLevel)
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

                    if (Cells(candidate).All(c => !occupied.Contains(c) && InBounds(c, layout)))
                    {
                        yield return candidate;
                    }
                }
            }
        }
    }

    // 열린 문 두 개를 일반 방 하나로 잇는다. 한 문에 방을 붙였을 때 그 방의 다른 문이
    // canLink를 만족하는 열린 문과 정확히 마주 보는 자리를 찾는다. 1칸 통로 조각보다 먼저 시도해
    // 억지로 이은 듯한 작은 방이 늘지 않게 한다.
    private static bool TryBridge(
        int level,
        System.Func<OpenDoor, OpenDoor, bool> canLink,
        List<Template> normal,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> reserved,
        System.Random random
    )
    {
        // 문이 하나뿐인 방은 두 문을 이을 수 없다.
        var pool = WeightedShuffle(
                normal.Where(t =>
                    t.Doors.Count >= 2 && (t.MaxPerMap == 0 || PlacedCount(rooms, t) < t.MaxPerMap)
                ),
                random
            )
            .ToList();
        var open = Shuffle(doors.Where(d => d.Level == level && !d.Connected).ToList(), random);
        var openAt = new Dictionary<Vector3Int, OpenDoor>();
        foreach (var d in open)
        {
            openAt[Vector3Int.RoundToInt(d.Position * 2f)] = d;
        }

        foreach (var target in open)
        {
            foreach (var candidate in Candidates(pool, target, layout, occupied, random))
            {
                foreach (var door in candidate.Room.Doors)
                {
                    var position = candidate.ToWorld(door.Position);
                    if (
                        candidate.BaseLevel + door.Level != level
                        || (position - target.Position).sqrMagnitude < 0.01f
                        || !openAt.TryGetValue(Vector3Int.RoundToInt(position * 2f), out var match)
                        || Vector3.Dot(candidate.Rotation * door.Facing, match.Facing) > -0.99f
                        || !canLink(target, match)
                    )
                    {
                        continue;
                    }

                    // 위층 엘리베이터 문 앞 칸은 그 문을 잇는 방만 차지할 수 있다.
                    var linked = new[] { OutsideCell(target), OutsideCell(match) };
                    if (Cells(candidate).Any(c => reserved.Contains(c) && !linked.Contains(c)))
                    {
                        continue;
                    }

                    Commit(candidate, rooms, doors, occupied);
                    return true;
                }
            }
        }

        return false;
    }

    // 방을 확정한다. 칸을 차지하고, 새 문이 기존 열린 문과 정확히 마주 보면 서로 연결한다.
    // 처음 붙인 문 말고도 우연히 맞물린 문이 있으면 같이 연결되어 순환 동선이 생긴다.
    private static void Commit(
        Placement room,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<string> openSides = null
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
            // 통로 조각은 지나가는 방향만 바로 잇는다. 나머지 쪽은 열린 문으로 남겨 나중에 방을 붙일 수 있게 한다.
            bool connectNow = openSides == null || openSides.Contains(door.Name);
            var partner = doors.FirstOrDefault(d =>
                connectNow
                && !d.Connected
                && d.Level == added.Level
                && (d.Position - added.Position).sqrMagnitude < 0.01f
                && Vector3.Dot(d.Facing, added.Facing) < -0.99f
            );
            if (partner != null)
            {
                partner.Connected = true;
                added.Connected = true;
                partner.Partner = added;
                added.Partner = partner;
            }

            doors.Add(added);
        }
    }

    // 한 층의 방을 "문으로 이어진 묶음(구역)"으로 나눈다. 여러 층짜리 방은 그 층의 문만 본다.
    private static Dictionary<Placement, int> FloorComponents(
        int level,
        List<Placement> rooms,
        List<OpenDoor> doors
    )
    {
        var nodes = rooms.Where(r => Cells(r).Any(c => c.Item1 == level)).ToList();
        var group = new Dictionary<Placement, int>();
        int nextId = 0;
        foreach (var start in nodes)
        {
            if (group.ContainsKey(start))
            {
                continue;
            }

            var queue = new Queue<Placement>();
            queue.Enqueue(start);
            group[start] = nextId;
            while (queue.Count > 0)
            {
                foreach (var next in Neighbors(level, queue.Dequeue(), doors))
                {
                    if (!group.ContainsKey(next))
                    {
                        group[next] = nextId;
                        queue.Enqueue(next);
                    }
                }
            }

            nextId++;
        }

        return group;
    }

    private static IEnumerable<Placement> Neighbors(
        int level,
        Placement room,
        List<OpenDoor> doors
    ) =>
        doors
            .Where(d => d.Owner == room && d.Level == level && d.Partner != null)
            .Select(d => d.Partner.Owner);

    private static int CountComponents(int level, List<Placement> rooms, List<OpenDoor> doors) =>
        FloorComponents(level, rooms, doors).Values.Distinct().Count();

    // 순환 고리 수 = 연결 수 - 방 수 + 구역 수 (고리가 없으면 0)
    private static int CountLoops(int level, List<Placement> rooms, List<OpenDoor> doors)
    {
        var groups = FloorComponents(level, rooms, doors);
        int links = doors.Count(d => d.Level == level && d.Partner != null) / 2;
        return links - groups.Count + groups.Values.Distinct().Count();
    }

    // 두 방 사이를 문을 몇 번 지나야 가는지 (같은 층 안에서만)
    private static int HopDistance(int level, Placement from, Placement to, List<OpenDoor> doors)
    {
        var distance = new Dictionary<Placement, int> { [from] = 0 };
        var queue = new Queue<Placement>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == to)
            {
                return distance[current];
            }

            foreach (var next in Neighbors(level, current, doors))
            {
                if (!distance.ContainsKey(next))
                {
                    distance[next] = distance[current] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return int.MaxValue;
    }

    // 같은 구역 안의 두 문을 일반 방이나 통로로 이어 층의 고리 수를 want까지 채운다.
    private static void CarveLoops(
        int level,
        int want,
        RoomCatalog.MapLayout layout,
        List<Template> normal,
        Template passage,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        HashSet<(int, int, int)> reserved,
        System.Random random
    )
    {
        for (int guard = 0; guard < 10 && CountLoops(level, rooms, doors) < want; guard++)
        {
            // 일반 방으로 잇는 고리를 먼저 찾는다. 방 하나를 빙 도는 짧은 고리(2칸 이하)는 만들지 않는다.
            if (
                TryBridge(
                    level,
                    (a, b) => HopDistance(level, a.Owner, b.Owner, doors) >= MinBridgeLoopHops,
                    normal,
                    layout,
                    rooms,
                    doors,
                    occupied,
                    reserved,
                    random
                )
            )
            {
                continue;
            }

            bool carved = TryCarveBest(
                level,
                (a, b) =>
                    HopDistance(level, a.Owner, b.Owner, doors) >= MinPassageLoopHops ? 0 : -1,
                MaxPassageRun,
                layout,
                passage,
                rooms,
                doors,
                occupied,
                random
            );
            if (!carved)
            {
                return;
            }
        }
    }

    // 두 열린 문을 빈 칸 통로로 이을 수 있는 쌍 중 점수가 가장 높은 쌍을 골라 통로 조각을 깐다.
    // score가 음수면 제외하고, 점수가 같으면 더 짧은 통로를 고른다.
    private static bool TryCarveBest(
        int level,
        System.Func<OpenDoor, OpenDoor, int> score,
        int maxCells,
        RoomCatalog.MapLayout layout,
        Template passage,
        List<Placement> rooms,
        List<OpenDoor> doors,
        HashSet<(int, int, int)> occupied,
        System.Random random,
        bool fromPassages = false,
        List<Template> straightRooms = null
    )
    {
        var open = Shuffle(
            // 기존 통로 조각의 옆문에서 다시 통로를 시작하면 통로가 3칸 넘게 이어지므로 뺀다.
            doors
                .Where(d =>
                    d.Level == level
                    && d.Partner == null
                    && (fromPassages || d.Owner.Room != passage)
                )
                .ToList(),
            random
        );
        List<(int, int, int)> best = null;
        OpenDoor bestFrom = null;
        OpenDoor bestTo = null;
        int bestScore = -1;
        for (int i = 0; i < open.Count; i++)
        {
            for (int j = i + 1; j < open.Count; j++)
            {
                int value = score(open[i], open[j]);
                if (value < 0 || value < bestScore)
                {
                    continue;
                }

                var path = FindPath(
                    OutsideCell(open[i]),
                    OutsideCell(open[j]),
                    layout,
                    occupied,
                    maxCells
                );
                if (path != null && (value > bestScore || best == null || path.Count < best.Count))
                {
                    best = path;
                    bestScore = value;
                    bestFrom = open[i];
                    bestTo = open[j];
                }
            }
        }

        if (best == null)
        {
            return false;
        }

        // FindPath는 도착 칸(bestTo 쪽)부터 출발 칸(bestFrom 쪽) 순서로 돌려준다.
        // 칸마다 이어지는 두 방향(앞뒤 칸 또는 끝의 문 쪽)을 구한다.
        var links = new List<Vector3>[best.Count];
        for (int k = 0; k < best.Count; k++)
        {
            links[k] = new List<Vector3>();
            if (k == 0)
            {
                links[k].Add(-bestTo.Facing);
            }

            if (k == best.Count - 1)
            {
                links[k].Add(-bestFrom.Facing);
            }

            if (k > 0)
            {
                links[k].Add(Step(best[k], best[k - 1]));
            }

            if (k < best.Count - 1)
            {
                links[k].Add(Step(best[k], best[k + 1]));
            }
        }

        bool Straight(int k) =>
            links[k].Count == 2 && Vector3.Dot(links[k][0], links[k][1]) < -0.99f;

        for (int k = 0; k < best.Count; )
        {
            // 곧게 뻗은 구간은 1칸 조각을 줄줄이 잇는 대신 긴 복도 방으로 채운다. 복도 양 끝 문이 앞뒤를 잇는다.
            if (straightRooms != null && Straight(k))
            {
                int run = 1;
                while (k + run < best.Count && Straight(k + run))
                {
                    run++;
                }

                var hall = StraightRoomFor(best.GetRange(k, run), straightRooms, level);
                if (hall != null)
                {
                    Commit(hall, rooms, doors, occupied);
                    k += hall.Room.Depth;
                    continue;
                }
            }

            var piece = new Placement
            {
                Room = passage,
                Origin = new Vector3(best[k].Item2 * Tile, 0f, best[k].Item3 * Tile),
                BaseLevel = level,
            };
            Commit(
                piece,
                rooms,
                doors,
                occupied,
                new HashSet<string>(links[k].Select(PassageSide))
            );
            k++;
        }

        return true;
    }

    // 일직선 칸들의 앞쪽부터 들어가는 가장 긴 복도 방 자리. 폭 1칸 복도만 쓰고, 맞는 게 없으면 null.
    private static Placement StraightRoomFor(
        List<(int, int, int)> run,
        List<Template> straightRooms,
        int level
    )
    {
        foreach (
            var room in straightRooms
                .Where(r => r.Depth <= run.Count)
                .OrderByDescending(r => r.Depth)
        )
        {
            var cells = new HashSet<(int, int, int)>(run.Take(room.Depth));
            // 회전마다 기준점이 칸 묶음의 다른 모서리에 오므로 칸 모서리 후보를 모두 대 본다.
            foreach (var (_, x, z) in cells)
            {
                foreach (var (dx, dz) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
                {
                    foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                    {
                        var candidate = new Placement
                        {
                            Room = room,
                            Origin = new Vector3((x + dx) * Tile, 0f, (z + dz) * Tile),
                            Yaw = yaw,
                            BaseLevel = level,
                        };
                        if (cells.SetEquals(Cells(candidate)))
                        {
                            return candidate;
                        }
                    }
                }
            }
        }

        return null;
    }

    private static Vector3 Step((int, int, int) from, (int, int, int) to) =>
        new Vector3(to.Item2 - from.Item2, 0f, to.Item3 - from.Item3);

    // Passage_A의 DoorPoint 이름: 01 서, 02 동, 03 남, 04 북
    private static string PassageSide(Vector3 direction)
    {
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.z))
        {
            return direction.x < 0f ? "DoorPoint_01" : "DoorPoint_02";
        }

        return direction.z < 0f ? "DoorPoint_03" : "DoorPoint_04";
    }

    // 문 바로 바깥 칸 (문에서 바깥쪽으로 반 칸 나간 곳)
    private static (int, int, int) OutsideCell(OpenDoor door)
    {
        var p = door.Position + door.Facing * (Tile / 2f);
        return (door.Level, Mathf.FloorToInt(p.x / Tile), Mathf.FloorToInt(p.z / Tile));
    }

    // 빈 칸만 지나는 최단 경로 (상하좌우). 길이가 maxCells를 넘으면 없는 것으로 본다.
    private static List<(int, int, int)> FindPath(
        (int, int, int) from,
        (int, int, int) to,
        RoomCatalog.MapLayout layout,
        HashSet<(int, int, int)> occupied,
        int maxCells
    )
    {
        bool Free((int, int, int) c) => InBounds(c, layout) && !occupied.Contains(c);
        if (!Free(from) || !Free(to))
        {
            return null;
        }

        var previous = new Dictionary<(int, int, int), (int, int, int)> { [from] = from };
        var queue = new Queue<(int, int, int)>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == to)
            {
                var path = new List<(int, int, int)> { current };
                while (current != from)
                {
                    current = previous[current];
                    path.Add(current);
                }

                return path.Count <= maxCells ? path : null;
            }

            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (current.Item1, current.Item2 + dx, current.Item3 + dz);
                if (Free(next) && !previous.ContainsKey(next))
                {
                    previous[next] = current;
                    queue.Enqueue(next);
                }
            }
        }

        return null;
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

    // 순환형 맵은 구역 밖 칸(1층 가운데 빈 줄, 2층 빈 곳)에 방이나 통로를 놓지 않는다.
    private static bool InBounds((int Level, int X, int Z) cell, RoomCatalog.MapLayout layout) =>
        cell.X >= 0
        && cell.X < layout.Width
        && cell.Z >= 0
        && cell.Z < layout.Depth
        && (!layout.Ring || RingZoneOf(cell, layout) != RingZone.None);

    // 회전 계산의 작은 소수점 오차를 없애려고 6m 격자에 맞춘다.
    private static Vector3 Snap(Vector3 v) =>
        new Vector3(Mathf.Round(v.x / Tile) * Tile, 0f, Mathf.Round(v.z / Tile) * Tile);

    private static List<T> Shuffle<T>(List<T> source, System.Random random) =>
        source.OrderBy(_ => random.Next()).ToList();

    // 가중치가 클수록 앞에 올 확률이 높게 섞는다. 가중치 0인 방은 뺀다.
    // 지수 분포 키(-ln(u) / w)로 정렬하면 가중치에 비례해 첫 자리를 차지한다.
    private static IEnumerable<Template> WeightedShuffle(
        IEnumerable<Template> source,
        System.Random random
    ) =>
        source
            .Where(t => t.Weight > 0f)
            .Select(t => (Template: t, Key: -System.Math.Log(1.0 - random.NextDouble()) / t.Weight))
            .ToList()
            .OrderBy(p => p.Key)
            .Select(p => p.Template);

    private static int PlacedCount(List<Placement> rooms, Template template) =>
        rooms.Count(r => r.Room == template);

    // 계산된 배치를 실제 씬에 만든다.
    private static void Build(
        RoomCatalog catalog,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        List<OpenDoor> doors,
        System.Random random,
        bool bakeNavMesh,
        out string spawnReport
    )
    {
        var root = new GameObject("GeneratedMap").transform;
        var closedDoor = catalog.ClosedDoorWall;
        var plainWall = catalog.PlainWall;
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
            // 테마별 조명 배율(RoomCatalog.LightIntensityScale). 모든 피어가 같은 카탈로그로 생성하므로 결과가 같다.
            if (!Mathf.Approximately(catalog.LightIntensityScale, 1f))
            {
                foreach (var light in go.GetComponentsInChildren<Light>(true))
                {
                    light.intensity *= catalog.LightIntensityScale;
                }
            }
        }

        // 백룸 모드는 벽을 걷어 방·문 구분이 없으므로 소리 길을 만들지 않는다. 없으면 직선 거리로 잰다.
        if (!layout.Backrooms)
        {
            AddSoundGraph(root, rooms, doors);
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

            // 통로 조각은 사방에 문이 있어서, 안 쓰는 쪽을 닫힌 문이 아니라 벽으로 막는다.
            bool isPassage = door.Owner.Room.Prefab.name == PassageRoomName;
            // 같은 자리에 옆 방의 닫힌 문이 이미 있으면 통로 쪽은 구멍만 막고 벽을 겹쳐 놓지 않는다.
            bool coveredByNeighbor =
                isPassage
                && doors.Any(other =>
                    other != door
                    && !other.Connected
                    && other.Owner.Room.Prefab.name != PassageRoomName
                    && (other.Position - door.Position).sqrMagnitude < 0.01f
                );
            if (coveredByNeighbor)
            {
                wall.gameObject.SetActive(false);
                continue;
            }

            Object.Instantiate(
                isPassage ? plainWall : closedDoor,
                wall.position,
                wall.rotation,
                structure
            );
            wall.gameObject.SetActive(false);
        }

        ResolveOverlappingWalls(instances.Values);
        int floors = Floors;
        if (layout.Backrooms)
        {
            floors = 1;
            var walls = OpenBackrooms(catalog, layout, rooms, instances, root, random);
            // 가장자리 너머 복사본은 방과 벽 모양만 쓴다. 스폰 표시·순찰 지점은 복사하지 않는다.
            root.gameObject.AddComponent<FactoryEscape.MapGeneration.BackroomsMap>()
                .Init(
                    new Vector2(layout.Width * Tile, layout.Depth * Tile),
                    instances.Values.Select(i => i.transform).Append(walls)
                );
        }
        else
        {
            ScatterClutter(catalog, rooms, instances, root, random);
        }

        if (layout.Fog)
        {
            root.gameObject.AddComponent<FactoryEscape.MapGeneration.FogMap>();
        }

        if (layout.Blackout)
        {
            root.gameObject.AddComponent<FactoryEscape.MapGeneration.BlackoutMap>();
        }

        // 출발 엘리베이터 벽에 이번 단계에 새로 풀린 작업 안내문을 붙인다.
        foreach (var pair in instances)
        {
            if (pair.Key.Room.Prefab.name == StartRoomName)
            {
                pair.Value.AddComponent<FactoryEscape.MapGeneration.StageNoticeBoard>();
            }
        }

        // 스폰 지점 고르기. 지금은 규칙이 단순하다:
        // 모든 후보를 한 번 섞은 뒤 종류별로 정해진 개수만큼 앞에서부터 가져온다.
        // 괴물만 시작 위치와의 거리 규칙이 있고, 다른 종류의 거리·분산·미션에 필요한 아이템 같은 규칙은 아직 없다.
        var spawns = rooms
            .SelectMany(r =>
                r.Room.Spawns.Select(s =>
                    (
                        s.Kind,
                        Position: r.ToWorld(s.Position),
                        Level: r.BaseLevel + s.Level,
                        RoomName: r.Room.Prefab.name
                    )
                )
            )
            .OrderBy(_ => random.Next())
            .ToList();
        var exitDoors = rooms[0].Room.Doors.Select(d => rooms[0].ToWorld(d.Position)).ToList();
        spawns.RemoveAll(s =>
            exitDoors.Any(d => Vector3.Distance(s.Position, d) < ExitClearRadius)
        );
        var chosen = new List<(string Kind, Vector3 Position)>();
        // 전화부스: 층마다 맵 종류가 정한 수만큼 (TryLayout에서 후보 수를 이미 확인했다).
        // 첫 부스는 섞인 순서대로, 다음 부스부터는 이미 고른 부스들과 가장 먼 후보를 골라 층 안에 퍼뜨린다.
        // 부스 자리나 문 앞이 막힌 후보는 뒤로 미뤄, 막히지 않은 후보가 모자랄 때만 쓴다.
        Physics.SyncTransforms();
        for (int level = 0; level < floors; level++)
        {
            var all = spawns
                .Where(s => s.Kind == "TelephoneSpawnPoint" && s.Level == level)
                .ToList();
            var candidates = all.Where(s => TelephoneFits(s.Position, root)).ToList();
            if (candidates.Count < layout.TelephonesPerFloor)
            {
                Debug.LogWarning(
                    $"[TempMapGenerator] {level + 1}층에 문 앞이 빈 전화부스 자리가 {candidates.Count}개뿐이라 막힌 자리도 씁니다."
                );
                candidates.AddRange(all.Except(candidates));
            }

            var picked = new List<Vector3>();
            for (int i = 0; i < layout.TelephonesPerFloor && candidates.Count > 0; i++)
            {
                var phone =
                    picked.Count == 0
                        ? candidates[0]
                        : candidates
                            .OrderByDescending(c =>
                                picked.Min(p => Vector3.Distance(p, c.Position))
                            )
                            .First();
                candidates.Remove(phone);
                picked.Add(phone.Position);
                chosen.Add((phone.Kind, phone.Position));
            }
        }

        // 재세동기 스테이션: 맵 전체에 1곳. 사람이 가장 많이 지나가는 복도의 남은 전화부스 자리(벽에 붙은 자리),
        // 없으면 복도 아이템 자리, 그것도 없으면 아무 방의 남은 전화부스 자리를 쓴다.
        // 후보가 섞인 순서라 판마다 층과 위치가 달라진다.
        var stationSpots = new List<Vector3>();
        var free = spawns
            .Where(s =>
                (s.Kind == "TelephoneSpawnPoint" || s.Kind == "ItemSpawnPoint")
                && !chosen.Any(c => c.Position == s.Position)
            )
            .ToList();
        var station = free.Where(s => _stationRoomNames.Contains(s.RoomName))
            .OrderBy(s => s.Kind == "TelephoneSpawnPoint" ? 0 : 1)
            .Concat(free.Where(s => s.Kind == "TelephoneSpawnPoint"))
            .Select(s => (Found: true, s.Position))
            .FirstOrDefault();
        if (station.Found)
        {
            stationSpots.Add(station.Position);
            chosen.Add((DefibrillatorStationKind, station.Position));
        }
        else
        {
            Debug.LogWarning("[TempMapGenerator] 재세동기 스테이션 자리가 없어 놓지 않습니다.");
        }

        // 숨는 캐비닛: 남은 전화부스 자리 중 앞이 빈 곳만 쓴다. 이미 고른 자리와 먼 곳부터 골라 층 안에 퍼뜨린다.
        for (int level = 0; level < floors; level++)
        {
            var cabinetSpots = spawns
                .Where(s =>
                    s.Kind == "TelephoneSpawnPoint"
                    && s.Level == level
                    && !chosen.Any(c => c.Position == s.Position)
                    && TelephoneFits(s.Position, root)
                )
                .Select(s => s.Position)
                .ToList();
            for (int i = 0; i < CabinetsPerFloor && cabinetSpots.Count > 0; i++)
            {
                var cabinet = cabinetSpots
                    .OrderByDescending(c =>
                        chosen.Count == 0 ? 0f : chosen.Min(p => Vector3.Distance(p.Position, c))
                    )
                    .First();
                cabinetSpots.Remove(cabinet);
                chosen.Add((FactoryEscape.Hiding.HidingCabinetSpawner.SpawnMarkerName, cabinet));
            }

            KeepHidingBarrels(catalog, root, level, random, chosen);
        }

        // 미션 자리는 후보를 모두 넘기고 MissionDirector가 판마다 개수를 골라 쓴다. 아이템은 층 넓이에 비례한 수, 괴물 1마리 (후보가 모자라면 있는 만큼만)
        chosen.AddRange(
            spawns.Where(s => s.Kind == "MissionSpawnPoint").Select(s => (s.Kind, s.Position))
        );
        // 아이템 자리 중 층마다 RecoveryItemsPerFloor개를 정신력·스태미너 회복 아이템(캔)으로 쓰고, 나머지는 배터리 자리로 둔다.
        // 배터리 모델이 없으면 예전처럼 일반 아이템 자리(초록 상자)로 둔다.
        var itemSpots = spawns
            .Where(s => s.Kind == "ItemSpawnPoint" && !stationSpots.Contains(s.Position))
            .ToList();
        for (int level = 0; level < floors; level++)
        {
            for (int i = 0; i < RecoveryItemsPerFloor; i++)
            {
                int index = itemSpots.FindIndex(s => s.Level == level);
                if (index < 0)
                {
                    break;
                }

                chosen.Add((RecoveryItemKind, itemSpots[index].Position));
                itemSpots.RemoveAt(index);
            }
        }

        int recoveryCount = chosen.Count(c => c.Kind == RecoveryItemKind);
        int maxItems = Mathf.RoundToInt(
            ItemsPerBaseArea * layout.Width * layout.Depth / ItemBaseArea
        );
        chosen.AddRange(
            itemSpots
                .Take(maxItems - recoveryCount)
                .Select(s =>
                    (catalog.BatteryItem != null ? BatteryKind : "ItemSpawnPoint", s.Position)
                )
        );

        // 괴물: 시작 위치에서 기준 거리 밖인 후보 중 섞인 순서의 첫 번째.
        // 기준을 넘는 후보가 없으면 가장 먼 후보를 써서 괴물이 빠지지 않게 한다.
        var startRoom = rooms[0];
        var startPosition = startRoom.ToWorld(new Vector3(3f, 0.1f, 3f));
        var monsterSpots = spawns.Where(s => s.Kind == "MonsterSpawnPoint").ToList();
        if (monsterSpots.Count > 0)
        {
            float scale = Mathf.Max(layout.Width, layout.Depth) / (float)MonsterDistanceBaseSize;
            var farEnough = monsterSpots
                .Where(s =>
                    Vector3.Distance(s.Position, startPosition)
                    >= scale
                        * (
                            s.Level == startRoom.BaseLevel
                                ? MinMonsterSpawnDistanceStartFloor
                                : MinMonsterSpawnDistance
                        )
                )
                .ToList();
            var monster =
                farEnough.Count > 0
                    ? farEnough[0]
                    : monsterSpots
                        .OrderByDescending(s => Vector3.Distance(s.Position, startPosition))
                        .First();
            chosen.Add((monster.Kind, monster.Position));
        }

        var markers = new GameObject("SpawnMarkers").transform;
        markers.SetParent(root);
        foreach (var (kind, position) in chosen)
        {
            Marker(kind, position, markers, catalog);
        }

        // 방 미션은 방 배치에 맞춰 놓여야 하므로 위치와 함께 방 회전을 남긴다. 모양은 미션이 대신한다.
        foreach (var room in rooms)
        {
            foreach (var spawn in room.Room.Spawns.Where(s => _roomMissionKinds.Contains(s.Kind)))
            {
                var marker = new GameObject(spawn.Kind).transform;
                marker.SetParent(markers);
                marker.SetPositionAndRotation(room.ToWorld(spawn.Position), room.Rotation);
            }
        }

        // 괴물 순찰 지점. 방마다 찍어 둔 MonsterSpawnPoint 자리를 모두 쓴다(기획서 Monster Spawn Point).
        var waypoints = new GameObject("MonsterWaypoints").transform;
        waypoints.SetParent(root);
        foreach (var room in rooms)
        {
            foreach (var spawn in room.Room.Spawns.Where(s => s.Kind == "MonsterSpawnPoint"))
            {
                var waypoint = new GameObject("MonsterWaypoint").transform;
                waypoint.SetParent(waypoints);
                waypoint.position = room.ToWorld(spawn.Position);
                waypoint.gameObject.AddComponent<FactoryEscape.Monster.MonsterWaypoint>();
            }
        }

        spawnReport = string.Join(
            "\n",
            chosen.GroupBy(c => c.Kind).Select(g => $"{g.Key}: {g.Count()}개")
        );

        // 플레이어 코드는 다른 팀 영역이라 직접 부르지 않고 시작 위치만 남긴다.
        var playerStart = new GameObject("PlayerStart").transform;
        playerStart.SetParent(root);
        playerStart.SetPositionAndRotation(startPosition, startRoom.Rotation);

        // 4인 스폰 자리. 엘리베이터 안 2x2 배치이고 모두 문 쪽을 본다. 순서는 접속 순서에 쓴다.
        int spot = 0;
        foreach (var offset in new[] { (-1f, 1f), (1f, 1f), (-1f, -1f), (1f, -1f) })
        {
            var t = new GameObject($"Spot_{++spot}").transform;
            t.SetParent(playerStart, false);
            t.localPosition = new Vector3(offset.Item1, 0f, offset.Item2);
        }

        if (bakeNavMesh)
        {
            BakeNavMesh(root, layout);
        }

        // 카메라와 2층 이상 떨어진 층은 그리지 않는다(S15P31E107-538).
        root.gameObject.AddComponent<FactoryEscape.MapGeneration.FloorCulling>();
    }

    // 소리 길 계산용으로 방 상자와 이어진 문(통로)을 넘긴다. 배치 계산 결과만 읽으므로 맵 모양에는 영향이 없다.
    private static void AddSoundGraph(Transform root, List<Placement> rooms, List<OpenDoor> doors)
    {
        var graph = root.gameObject.AddComponent<FactoryEscape.Audio.SoundRoomGraph>();
        var ids = new Dictionary<Placement, int>();
        foreach (var room in rooms)
        {
            var corner = room.ToWorld(
                new Vector3(room.Room.Width * Tile, 0f, room.Room.Depth * Tile)
            );
            var bounds = new Bounds(room.ToWorld(Vector3.zero), Vector3.zero);
            bounds.Encapsulate(corner + Vector3.up * (room.Room.Levels * FloorHeight));
            ids[room] = graph.AddRoom(bounds);
        }

        foreach (
            var door in doors.Where(d =>
                d.Partner != null && rooms.IndexOf(d.Owner) < rooms.IndexOf(d.Partner.Owner)
            )
        )
        {
            graph.AddPortal(door.Position, ids[door.Owner], ids[door.Partner.Owner]);
        }
    }

    // 같은 자리에 겹친 벽이 지지직거리는(Z-파이팅) 것을 막는다.
    //   1. 붙어 있는 두 방이 같은 경계에 벽을 하나씩 가지면 하나만 남긴다.
    //      모양이 다르면 열린 문 > 환풍기·창문 벽 > 일반 벽 > 닫힌 문 순서로 남긴다.
    //   2. 킷 벽은 높이가 10 m(바닥 아래 1 m 포함)라 9 m 간격으로 쌓으면 위아래 층 벽이 1 m 겹친다.
    //      홀수 층 벽만 아주 조금 밀어 같은 면에 겹치지 않게 한다.
    private static void ResolveOverlappingWalls(IEnumerable<GameObject> rooms)
    {
        var walls = rooms
            .Select(room => room.transform.Find("Structure"))
            .Where(structure => structure != null)
            .SelectMany(structure => structure.Cast<Transform>())
            .Where(t => t.gameObject.activeSelf && t.name.StartsWith("Wall"))
            .ToList();

        foreach (var group in walls.GroupBy(WallSlotKey))
        {
            foreach (var extra in group.OrderByDescending(WallPriority).Skip(1))
            {
                extra.gameObject.SetActive(false);
            }
        }

        foreach (var wall in walls.Where(w => w.gameObject.activeSelf))
        {
            int level = Mathf.RoundToInt(wall.position.y / FloorHeight);
            if (level % 2 == 1)
            {
                wall.position += WallAxis(wall) * StackedWallNudge;
            }
        }
    }

    // 벽 기준점은 한쪽 끝이라 180도 돌린 벽은 반대쪽 끝에 있다. 벽 한가운데(Tile/2)로 같은 자리를 판단한다.
    private static (int, int, int, bool) WallSlotKey(Transform wall)
    {
        var center = wall.position + wall.rotation * new Vector3(0f, 0f, Tile / 2f);
        return (
            Mathf.RoundToInt(center.x * 10f),
            Mathf.RoundToInt(wall.position.y * 10f),
            Mathf.RoundToInt(center.z * 10f),
            WallAxis(wall).x > 0.5f
        );
    }

    // 벽 두께 방향을 월드 +X 또는 +Z로 맞춘다. 방 방향과 관계없이 같은 쪽으로 밀어야 겹침이 풀린다.
    private static Vector3 WallAxis(Transform wall)
    {
        var normal = wall.rotation * Vector3.right;
        return Mathf.Abs(normal.x) > Mathf.Abs(normal.z) ? Vector3.right : Vector3.forward;
    }

    private static int WallPriority(Transform wall)
    {
        if (wall.name.StartsWith("Wall DoorClosed"))
        {
            return 0;
        }

        if (wall.name.StartsWith("Wall Door"))
        {
            return 3;
        }

        if (wall.name.StartsWith("Wall Fan") || wall.name.StartsWith("Wall Window"))
        {
            return 2;
        }

        return 1;
    }

    // 백룸 모드: 시작 엘리베이터 외 모든 방의 벽을 걷어 한 홀로 만들고, 칸 경계 일부에만 벽을 세운다.
    // 벽은 모든 칸이 서로 이어진 상태를 지키며 세운다. 맵 가장자리는 반대편 칸과의 경계로 본다(BackroomsMap이 잇는다).
    // 방 조명은 끈다. BackroomsMap이 그림자 없는 밝은 환경광으로 대신해, 가장자리 너머 복사본과 밝기가 같아진다.
    private static Transform OpenBackrooms(
        RoomCatalog catalog,
        RoomCatalog.MapLayout layout,
        List<Placement> rooms,
        Dictionary<Placement, GameObject> instances,
        Transform root,
        System.Random random
    )
    {
        // ResolveOverlappingWalls가 옆 방 벽을 남기고 끈 시작 엘리베이터 벽도 다시 켠다. 옆 방 벽은 여기서 모두 꺼진다.
        float wallY = 0f;
        foreach (var room in rooms)
        {
            bool isStart = room == rooms[0];
            foreach (Transform piece in instances[room].transform.Find("Structure"))
            {
                if (piece.name.StartsWith("Wall"))
                {
                    wallY = piece.localPosition.y;
                    piece.gameObject.SetActive(isStart);
                }
            }
        }

        foreach (var light in root.GetComponentsInChildren<Light>())
        {
            light.enabled = false;
        }

        int width = layout.Width;
        int depth = layout.Depth;
        // 칸 경계 (x, z, 세로?) : 세로면 (x, z)와 오른쪽 칸, 아니면 (x, z)와 위쪽 칸 사이. 끝 칸은 반대편 첫 칸과 맞닿는다.
        var blocked = new HashSet<(int X, int Z, bool AlongZ)>();
        (int X, int Z, bool AlongZ) EdgeToward(int x, int z, int dx, int dz)
        {
            if (dx != 0)
            {
                return (dx > 0 ? x : (x - 1 + width) % width, z, true);
            }

            return (x, dz > 0 ? z : (z - 1 + depth) % depth, false);
        }

        // 시작 엘리베이터 칸은 자기 벽이 남아 문 쪽으로만 드나든다.
        var start = rooms[0];
        var startCell = Cells(start).First();
        var doorFacing = start.Rotation * start.Room.Doors[0].Facing;
        var doorStep = (X: Mathf.RoundToInt(doorFacing.x), Z: Mathf.RoundToInt(doorFacing.z));
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            if ((dx, dz) != doorStep)
            {
                blocked.Add(EdgeToward(startCell.Item2, startCell.Item3, dx, dz));
            }
        }

        bool AllConnected()
        {
            var seen = new HashSet<(int, int)> { (0, 0) };
            var queue = new Queue<(int X, int Z)>(seen);
            while (queue.Count > 0)
            {
                var (x, z) = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var next = ((x + dx + width) % width, (z + dz + depth) % depth);
                    if (!blocked.Contains(EdgeToward(x, z, dx, dz)) && seen.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            return seen.Count == width * depth;
        }

        var walls = new GameObject("BackroomsWalls").transform;
        walls.SetParent(root);
        var edges = Enumerable
            .Range(0, width * depth * 2)
            .Select(i => (X: i / 2 % width, Z: i / 2 / width, AlongZ: i % 2 == 0))
            .ToList();
        int target = Mathf.RoundToInt(edges.Count * BackroomsWallShare);
        foreach (var edge in Shuffle(edges, random))
        {
            if (target <= 0)
            {
                break;
            }

            if (!blocked.Add(edge))
            {
                continue;
            }

            if (!AllConnected())
            {
                blocked.Remove(edge);
                continue;
            }

            // 벽 기준점은 한쪽 끝이고 로컬 +Z로 6m 뻗는다.
            var position = edge.AlongZ
                ? new Vector3((edge.X + 1) * Tile, wallY, edge.Z * Tile)
                : new Vector3(edge.X * Tile, wallY, (edge.Z + 1) * Tile);
            var wall = Object.Instantiate(catalog.PlainWall, position, Quaternion.identity, walls);
            ThickenWall(wall.transform);
            wall.transform.rotation = Quaternion.Euler(0f, edge.AlongZ ? 0f : 90f, 0f);
            target--;
        }

        return walls;
    }

    // 백룸 벽을 BackroomsWallThickness 두께로 늘리고, 꺾이는 모서리에 틈이 없게 양 끝도 그 절반씩 늘린다.
    // 벽 프리팹은 일반 맵의 막힌 문 자리에도 쓰므로 프리팹은 두고 여기서만 바꾼다. 회전하기 전(기준 좌표 = 벽 좌표)에 부른다.
    // 오피스 벽은 앞뒤 두 장이라 각 장을 가운데까지 채워 사이가 비지 않게 한다.
    private static void ThickenWall(Transform wall)
    {
        float half = BackroomsWallThickness / 2f;
        foreach (var renderer in wall.GetComponentsInChildren<MeshRenderer>())
        {
            var part = renderer.transform;
            var min = renderer.bounds.min;
            var max = renderer.bounds.max;
            float x = wall.position.x;
            float centerX = (min.x + max.x) / 2f - x;
            float fromX = x + (centerX > 0.001f ? 0f : -half);
            float toX = x + (centerX < -0.001f ? 0f : half);
            FitAxis(part, Vector3.right, min.x, max.x, fromX, toX);
            FitAxis(part, Vector3.forward, min.z, max.z, min.z - half, max.z + half);
        }
    }

    // part를 월드 axis 방향으로 늘려 [oldMin, oldMax] 구간을 [newMin, newMax]로 맞춘다. part의 로컬 축 중 axis와 나란한 것을 늘린다.
    private static void FitAxis(
        Transform part,
        Vector3 axis,
        float oldMin,
        float oldMax,
        float newMin,
        float newMax
    )
    {
        if (oldMax - oldMin < 0.0001f)
        {
            return;
        }

        var scale = part.localScale;
        float factor = (newMax - newMin) / (oldMax - oldMin);
        float right = Mathf.Abs(Vector3.Dot(part.right, axis));
        float up = Mathf.Abs(Vector3.Dot(part.up, axis));
        float forward = Mathf.Abs(Vector3.Dot(part.forward, axis));
        if (right >= up && right >= forward)
        {
            scale.x *= factor;
        }
        else if (up >= forward)
        {
            scale.y *= factor;
        }
        else
        {
            scale.z *= factor;
        }

        // 기준점이 가운데가 아닐 수 있어, 늘린 뒤 기준점에서 구간 가운데까지의 거리도 같은 배율로 늘어난 것을 되돌린다.
        float pivot = Vector3.Dot(part.position, axis);
        float scaledCenter = pivot + ((oldMin + oldMax) / 2f - pivot) * factor;
        part.localScale = scale;
        part.position += axis * ((newMin + newMax) / 2f - scaledCenter);
    }

    // 방 바닥에 잡동사니를 흩어 놓는다. 벽가뿐 아니라 가운데에도 두되, 문과 문을 잇는 길과 문·스폰 자리
    // 주변은 비워 플레이어·괴물이 지나가고 미션·전화부스가 들어설 자리를 남긴다.
    // 방 프리팹에 이미 있는 소품과 겹치는 자리는 버린다. NavMesh보다 먼저 놓아 괴물이 피해 다니게 한다.
    private static void ScatterClutter(
        RoomCatalog catalog,
        List<Placement> rooms,
        Dictionary<Placement, GameObject> instances,
        Transform root,
        System.Random random
    )
    {
        var items = catalog
            .ClutterItems.Where(c => c != null && c.Prefab != null && c.Weight > 0f)
            .ToList();
        if (items.Count == 0 || catalog.ClutterPerCell <= 0f)
        {
            return;
        }

        float totalWeight = items.Sum(c => c.Weight);
        var footprints = new Dictionary<GameObject, Bounds>();
        // 방금 만든 방의 충돌체를 겹침 검사에 쓰려면 물리 엔진에 위치를 먼저 반영해야 한다.
        Physics.SyncTransforms();

        foreach (var room in rooms)
        {
            var template = room.Room;
            string roomName = template.Prefab.name;
            if (
                template.Levels > 1
                || roomName == StartRoomName
                || roomName == ShaftRoomName
                || roomName == StairRoomName
                || roomName == PassageRoomName
                || catalog.NoClutterRooms.Contains(template.Prefab)
            )
            {
                continue;
            }

            var instance = instances[room].transform;
            var structure = instance.Find("Structure");
            var parent = new GameObject("Clutter").transform;
            parent.SetParent(instance, false);

            // 문을 방 가운데 둘레의 각도 순서로 이어 길을 만든다. 길이 가운데를 지나지 않아 가운데에도 놓을 수 있다.
            var middle = new Vector2(template.Width, template.Depth) * (Tile / 2f);
            var doorsAround = template
                .Doors.Select(d => Flat(d.Position))
                .OrderBy(d => Mathf.Atan2(d.y - middle.y, d.x - middle.x))
                .ToList();
            var spawns = template.Spawns.Select(s => Flat(s.Position)).ToList();
            var placed = new List<(Vector2 Center, float Radius)>();

            // 첫 문 안쪽에서 다른 문·스폰 자리까지 갈 수 있는 상태를 잡동사니가 끊지 않게 한다.
            // 이동 지도에서 바로 닿지 않는 자리(벽·선반에 붙은 자리)는 거기서 가장 가까운 닿는 칸을 지킨다.
            var grid = new FloorGrid(room, root);
            var targets = template
                .Doors.Select(d => Flat(d.Position - d.Facing * 0.8f))
                .Concat(spawns)
                .ToList();
            var first = grid.Open(targets[0]);
            if (first == null)
            {
                continue;
            }

            var start = first.Value;
            var goals = grid.NearestReached(start, targets);
            bool corridor = roomName.Contains("Corridor");
            float lane = corridor ? CorridorLaneHalfWidth : ClutterLaneHalfWidth;
            int count = Mathf.RoundToInt(
                template.Width
                    * template.Depth
                    * catalog.ClutterPerCell
                    * (corridor ? CorridorClutterShare : 1f)
            );

            for (int i = 0; i < count; i++)
            {
                var item = PickClutter(items, totalWeight, random);
                var size = ClutterFootprint(item.Prefab, footprints);
                float radius = Mathf.Max(size.extents.x, size.extents.z);
                float maxX = template.Width * Tile - ClutterWallMargin - radius;
                float maxZ = template.Depth * Tile - ClutterWallMargin - radius;
                float min = ClutterWallMargin + radius;
                if (maxX < min || maxZ < min)
                {
                    continue;
                }

                for (int attempt = 0; attempt < ClutterTries; attempt++)
                {
                    var spot = new Vector2(
                        Mathf.Lerp(min, maxX, (float)random.NextDouble()),
                        Mathf.Lerp(min, maxZ, (float)random.NextDouble())
                    );
                    float yaw = item.FreeRotation
                        ? (float)(random.NextDouble() * 360.0)
                        : random.Next(4) * 90f + (float)(random.NextDouble() * 20.0 - 10.0);
                    if (
                        Enumerable
                            .Range(1, Mathf.Max(0, doorsAround.Count - 1))
                            .Any(d =>
                                DistanceToSegment(spot, doorsAround[d - 1], doorsAround[d])
                                < lane + radius
                            )
                        || doorsAround.Any(d =>
                            Vector2.Distance(d, spot) < ClutterSpawnClearance + radius
                        )
                        || spawns.Any(s =>
                            Vector2.Distance(s, spot) < ClutterSpawnClearance + radius
                        )
                        || placed.Any(p => Vector2.Distance(p.Center, spot) < p.Radius + radius)
                        || (
                            corridor
                            && Mathf.Min(spot.x - min, maxX - spot.x, spot.y - min, maxZ - spot.y)
                                > CorridorWallHug
                        )
                    )
                    {
                        continue;
                    }

                    var rotation = room.Rotation * Quaternion.Euler(0f, yaw, 0f);
                    var position = room.ToWorld(new Vector3(spot.x, 0f, spot.y));
                    // 바닥에 닿지 않게 살짝 띄워 프리팹 소품과만 겹치는지 본다. 방 구조(바닥·벽)는 무시한다.
                    var hits = Physics.OverlapBox(
                        position + rotation * size.center + Vector3.up * 0.05f,
                        size.extents,
                        rotation,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    );
                    if (
                        hits.Any(h =>
                            h.transform.IsChildOf(root) && !h.transform.IsChildOf(structure)
                        ) || !grid.TryBlock(spot, yaw, size, start, goals)
                    )
                    {
                        continue;
                    }

                    Object.Instantiate(item.Prefab, position, rotation, parent);
                    placed.Add((spot, radius));
                    break;
                }
            }
        }
    }

    // 방 바닥을 ClutterGridStep 칸으로 나눈 이동 지도. 괴물 몸 반지름만큼 넓혀 막힌 칸을 표시하고,
    // 잡동사니를 하나 놓을 때마다 지킬 자리로 계속 갈 수 있는지 본다. NavMesh는 맵을 다 만든 뒤에 굽기 때문에 따로 둔다.
    private sealed class FloorGrid
    {
        private readonly bool[,] _blocked;
        private readonly int _width;
        private readonly int _depth;

        public FloorGrid(Placement room, Transform root)
        {
            _width = Mathf.RoundToInt(room.Room.Width * Tile / ClutterGridStep);
            _depth = Mathf.RoundToInt(room.Room.Depth * Tile / ClutterGridStep);
            _blocked = new bool[_width, _depth];
            // 바닥 위 0.3~1.7m만 본다. 바닥·천장은 걸리지 않고 벽과 소품은 걸린다.
            float half = ClutterGridStep / 2f + ClutterAgentRadius;
            var extents = new Vector3(half, 0.7f, half);
            for (int x = 0; x < _width; x++)
            {
                for (int z = 0; z < _depth; z++)
                {
                    var center = room.ToWorld(
                        new Vector3((x + 0.5f) * ClutterGridStep, 1f, (z + 0.5f) * ClutterGridStep)
                    );
                    _blocked[x, z] = Physics
                        .OverlapBox(
                            center,
                            extents,
                            room.Rotation,
                            ~0,
                            QueryTriggerInteraction.Ignore
                        )
                        .Any(c => c.transform.IsChildOf(root));
                }
            }
        }

        // 그 자리에서 가장 가까운 막히지 않은 칸(1.5m 안). 벽에 붙은 스폰 자리는 바로 앞 칸을 지킨다.
        public (int X, int Z)? Open(Vector2 local)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt(local.x / ClutterGridStep), 0, _width - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt(local.y / ClutterGridStep), 0, _depth - 1);
            int range = Mathf.CeilToInt(1.5f / ClutterGridStep);
            (int, int)? best = null;
            int bestDistance = int.MaxValue;
            for (int x = Mathf.Max(0, cx - range); x <= Mathf.Min(_width - 1, cx + range); x++)
            {
                for (int z = Mathf.Max(0, cz - range); z <= Mathf.Min(_depth - 1, cz + range); z++)
                {
                    int distance = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                    if (!_blocked[x, z] && distance < bestDistance)
                    {
                        best = (x, z);
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        public List<(int X, int Z)> Reachable((int X, int Z) start, List<(int X, int Z)> goals)
        {
            var reached = Flood(start);
            return goals.Where(reached.Contains).Distinct().ToList();
        }

        // 자리마다 start에서 닿는 칸 중 가장 가까운 칸을 고른다.
        public List<(int X, int Z)> NearestReached((int X, int Z) start, List<Vector2> places)
        {
            var reached = Flood(start);
            return places
                .Select(p =>
                    reached
                        .OrderBy(c =>
                            ((c.Item1 + 0.5f) * ClutterGridStep - p.x)
                                * ((c.Item1 + 0.5f) * ClutterGridStep - p.x)
                            + ((c.Item2 + 0.5f) * ClutterGridStep - p.y)
                                * ((c.Item2 + 0.5f) * ClutterGridStep - p.y)
                        )
                        .First()
                )
                .Select(c => (c.Item1, c.Item2))
                .Distinct()
                .ToList();
        }

        // 잡동사니가 차지할 칸을 막아 보고, 지킬 자리 중 하나라도 끊기면 되돌린다.
        public bool TryBlock(
            Vector2 spot,
            float yaw,
            Bounds size,
            (int X, int Z) start,
            List<(int X, int Z)> goals
        )
        {
            var inverse = Quaternion.Euler(0f, -yaw, 0f);
            float ex = size.extents.x + ClutterAgentRadius;
            float ez = size.extents.z + ClutterAgentRadius;
            float reach =
                Mathf.Sqrt(ex * ex + ez * ez) + new Vector2(size.center.x, size.center.z).magnitude;
            int minX = Mathf.Max(0, Mathf.FloorToInt((spot.x - reach) / ClutterGridStep));
            int maxX = Mathf.Min(_width - 1, Mathf.FloorToInt((spot.x + reach) / ClutterGridStep));
            int minZ = Mathf.Max(0, Mathf.FloorToInt((spot.y - reach) / ClutterGridStep));
            int maxZ = Mathf.Min(_depth - 1, Mathf.FloorToInt((spot.y + reach) / ClutterGridStep));
            var changed = new List<(int, int)>();
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    var offset = new Vector3(
                        (x + 0.5f) * ClutterGridStep - spot.x,
                        0f,
                        (z + 0.5f) * ClutterGridStep - spot.y
                    );
                    var local = inverse * offset - size.center;
                    if (!_blocked[x, z] && Mathf.Abs(local.x) <= ex && Mathf.Abs(local.z) <= ez)
                    {
                        _blocked[x, z] = true;
                        changed.Add((x, z));
                    }
                }
            }

            if (!_blocked[start.X, start.Z] && Reachable(start, goals).Count == goals.Count)
            {
                return true;
            }

            foreach (var (x, z) in changed)
            {
                _blocked[x, z] = false;
            }

            return false;
        }

        private HashSet<(int, int)> Flood((int X, int Z) start)
        {
            var reached = new HashSet<(int, int)> { start };
            var queue = new Queue<(int X, int Z)>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var (x, z) = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx;
                    int nz = z + dz;
                    if (
                        nx >= 0
                        && nx < _width
                        && nz >= 0
                        && nz < _depth
                        && !_blocked[nx, nz]
                        && reached.Add((nx, nz))
                    )
                    {
                        queue.Enqueue((nx, nz));
                    }
                }
            }

            return reached;
        }
    }

    // TelephoneSpawner처럼 가장 가까운 벽을 등지게 세웠을 때 부스 몸체 자리와 문 앞이 비었는지 본다.
    // 부스 문(+Z)은 바깥으로 약 1m 열리므로, 문 앞에 선반·잡동사니가 있으면 열어도 못 들어간다.
    // root 아래 물체만 막는 것으로 본다. root가 null이면 맵이 다 만들어진 뒤라 미션 장치 등 모든 물체를 본다.
    internal static bool TelephoneFits(Vector3 position, Transform root)
    {
        var rotation =
            FactoryEscape.Networking.SpawnMarkers.FacingAwayFromWall(position)
            * Quaternion.Euler(0f, 180f, 0f);
        var door = rotation * Vector3.forward;
        // 바닥 위 0.4~2.0m만 본다. 뒤판 쪽은 벽에 닿지 않게 몸체 상자를 문 쪽으로 조금 민다.
        var body = Physics.OverlapBox(
            position + door * 0.1f + Vector3.up * 1.2f,
            _boothBodyHalfExtents,
            rotation,
            ~0,
            QueryTriggerInteraction.Ignore
        );
        var front = Physics.OverlapBox(
            position + door * BoothFrontDistance + Vector3.up * 1.2f,
            _boothFrontHalfExtents,
            rotation,
            ~0,
            QueryTriggerInteraction.Ignore
        );
        return !body.Concat(front).Any(c => root == null || c.transform.IsChildOf(root));
    }

    private static RoomCatalog.Clutter PickClutter(
        List<RoomCatalog.Clutter> items,
        float totalWeight,
        System.Random random
    )
    {
        double pick = random.NextDouble() * totalWeight;
        foreach (var item in items)
        {
            pick -= item.Weight;
            if (pick < 0)
            {
                return item;
            }
        }

        return items[items.Count - 1];
    }

    // 프리팹 기준점에서 본 메시 범위. 프리팹을 만들지 않고 계산해 판마다 재사용한다.
    private static Bounds ClutterFootprint(GameObject prefab, Dictionary<GameObject, Bounds> cache)
    {
        if (cache.TryGetValue(prefab, out var bounds))
        {
            return bounds;
        }

        var toRoot = prefab.transform.worldToLocalMatrix;
        bool any = false;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
            {
                continue;
            }

            var matrix = toRoot * filter.transform.localToWorldMatrix;
            var mesh = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = matrix.MultiplyPoint3x4(
                    mesh.center
                        + Vector3.Scale(
                            mesh.extents,
                            new Vector3(
                                (corner & 1) == 0 ? -1f : 1f,
                                (corner & 2) == 0 ? -1f : 1f,
                                (corner & 4) == 0 ? -1f : 1f
                            )
                        )
                );
                if (!any)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }

        cache[prefab] = bounds;
        return bounds;
    }

    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t =
            ab.sqrMagnitude < 0.0001f
                ? 0f
                : Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(point, a + ab * t);
    }

    // 괴물이 걸어 다닐 NavMesh를 생성된 맵의 충돌체로 굽는다.
    // 괴물 팀 테스트 씬(MonsterSandboxNavMesh)과 같은 방식이다. AI Navigation 패키지 없이 엔진 기본 API를 쓴다.
    private static void BakeNavMesh(Transform root, RoomCatalog.MapLayout layout)
    {
        var sources = new List<UnityEngine.AI.NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(
            root,
            ~0,
            UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders,
            0,
            new List<UnityEngine.AI.NavMeshBuildMarkup>(),
            sources
        );

        // 백룸 모드는 가장자리 너머 복사본에도 NavMesh를 깔아, 괴물이 이음새를 넘어 쫓아갈 길을 찾게 한다.
        float margin = 2f;
        var backrooms = root.GetComponent<FactoryEscape.MapGeneration.BackroomsMap>();
        if (backrooms != null)
        {
            var mirrorSources = new List<UnityEngine.AI.NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(
                backrooms.Mirror,
                ~0,
                UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders,
                0,
                new List<UnityEngine.AI.NavMeshBuildMarkup>(),
                mirrorSources
            );
            sources.AddRange(mirrorSources);
            margin = FactoryEscape.MapGeneration.BackroomsMap.MirrorCells * Tile;
        }

        var size = new Vector3(
            layout.Width * Tile + margin * 2f,
            Floors * FloorHeight + 2f,
            layout.Depth * Tile + margin * 2f
        );
        var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(
            UnityEngine.AI.NavMesh.GetSettingsByID(0),
            sources,
            new Bounds(
                new Vector3(size.x / 2f - margin, size.y / 2f - 1f, size.z / 2f - margin),
                size
            ),
            Vector3.zero,
            Quaternion.identity
        );
        var instance = UnityEngine.AI.NavMesh.AddNavMeshData(data);
        root.gameObject.AddComponent<GeneratedNavMesh>().Instance = instance;
    }

    // 아이템 모델을 그 자리에 고정해 두고 외곽선으로 눈에 띄게 한다.
    // 맵은 PC마다 따로 만들어지므로 굴러다니면 위치가 달라진다. 물리는 끄고 그 자리에 고정한다.
    private static void PlaceItem(
        GameObject prefab,
        string kind,
        Vector3 position,
        Transform parent,
        float scale,
        Color outlineColor,
        Material outline
    )
    {
        var item = Object.Instantiate(prefab, position, Quaternion.identity, parent);
        item.name = kind;
        item.transform.localScale *= scale;
        foreach (var body in item.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
        }

        if (outline != null)
        {
            AddOutline(item, outline, outlineColor);
        }
    }

    // 색마다 하나씩 만든 외곽선 머티리얼. PropertyBlock은 SRP 배처·GPU Resident Drawer 묶음을 깨므로 머티리얼로 나눈다.
    private static readonly Dictionary<(Material, Color), Material> _outlineMaterials =
        new Dictionary<(Material, Color), Material>();

    // 모델의 메시마다 외곽선을 붙인다. 서브메시가 하나면 원래 렌더러에 외곽선 머티리얼을 하나 더 얹어
    // 렌더러를 늘리지 않는다(마지막 서브메시를 그 머티리얼로 한 번 더 그린다). 여러 개면 복사본을 붙인다.
    private static void AddOutline(GameObject item, Material outline, Color color)
    {
        if (!_outlineMaterials.TryGetValue((outline, color), out var material) || material == null)
        {
            material = new Material(outline) { name = $"{outline.name} {color}" };
            material.SetColor("_Color", color);
            _outlineMaterials[(outline, color)] = material;
        }

        // LOD가 있는 모델은 가까운 단계(LOD0)에만 붙인다. 모든 단계에 붙이면 선이 겹쳐 그려진다.
        var farLods = new HashSet<Transform>();
        var lod0 = new HashSet<Transform>();
        foreach (var group in item.GetComponentsInChildren<LODGroup>())
        {
            var lods = group.GetLODs();
            lod0.UnionWith(
                lods.Take(1)
                    .SelectMany(l => l.renderers)
                    .Where(r => r != null)
                    .Select(r => r.transform)
            );
            foreach (var lod in lods.Skip(1))
            {
                farLods.UnionWith(lod.renderers.Where(r => r != null).Select(r => r.transform));
            }
        }

        foreach (var filter in item.GetComponentsInChildren<MeshFilter>())
        {
            if (
                filter.sharedMesh == null
                || filter.GetComponentsInParent<Transform>().Any(farLods.Contains)
            )
            {
                continue;
            }

            // LOD0 렌더러에 얹으면 LOD0이 보이는 아주 가까운 거리에서만 선이 보인다(회복 캔은 약 1 m).
            // LOD 그룹에 속하지 않는 복사본은 단계와 관계없이 항상 그려진다.
            int subMeshes = filter.sharedMesh.subMeshCount;
            if (
                subMeshes == 1
                && !lod0.Contains(filter.transform)
                && filter.TryGetComponent(out MeshRenderer original)
            )
            {
                original.sharedMaterials = original.sharedMaterials.Append(material).ToArray();
                continue;
            }

            var shell = new GameObject("Outline");
            shell.transform.SetParent(filter.transform, false);
            shell.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = shell.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(material, subMeshes).ToArray();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // 숨는 드럼통(S15P31E107-547): 맵의 드럼통(카탈로그 HidingBarrelModel, 잡동사니·방 프리팹 소품 모두)은 전부 들어가 숨을 수 있다.
    // 층마다 HidingBarrelsPerFloor개만 남기고(방 안 통 먼저, 그다음 복도) 나머지 드럼통은 지운다.
    // 남긴 통도 장식 모델은 지우고 그 자리에 표시를 남기면 서버가 같은 모델의 숨는 통(네트워크 물체)을 스폰한다.
    // 모든 피어가 같은 시드·같은 계층 순서로 같은 통을 고른다. 오피스처럼 0이면 아무것도 바꾸지 않는다.
    private static void KeepHidingBarrels(
        RoomCatalog catalog,
        Transform root,
        int level,
        System.Random random,
        List<(string Kind, Vector3 Position)> chosen
    )
    {
        var model = catalog.HidingBarrelModel;
        if (model == null || catalog.HidingBarrelsPerFloor <= 0)
        {
            return;
        }

        var barrels = root.GetComponentsInChildren<Transform>(true)
            .Where(t =>
                t.name.StartsWith(model.name, System.StringComparison.Ordinal)
                && (t.parent == null || !t.parent.name.StartsWith(model.name))
                && Mathf.FloorToInt((t.position.y - root.position.y + 0.5f) / FloorHeight) == level
            )
            .Select(t => (Barrel: t, Corridor: InCorridor(t, root), Order: random.Next()))
            .OrderBy(b => b.Corridor ? 1 : 0)
            .ThenBy(b => b.Order)
            .ToList();
        for (int i = 0; i < barrels.Count; i++)
        {
            if (i < catalog.HidingBarrelsPerFloor)
            {
                chosen.Add(
                    (
                        FactoryEscape.Hiding.HidingCabinetSpawner.BarrelMarkerName,
                        barrels[i].Barrel.position
                    )
                );
            }

            Object.DestroyImmediate(barrels[i].Barrel.gameObject);
        }
    }

    private static bool InCorridor(Transform child, Transform root)
    {
        for (var t = child.parent; t != null && t != root; t = t.parent)
        {
            if (t.name.Contains("Corridor"))
            {
                return true;
            }
        }

        return false;
    }

    // 선택된 스폰 지점을 눈에 보이게 표시하는 임시 물체. 충돌체는 지워서 걸어 다닐 때 안 막히게 한다.
    // 파랑 상자 = 전화부스, 노랑 원기둥 = 미션, 초록 작은 상자 = 아이템, 캔 = 회복 아이템, 괴물 자리는 모양 없음
    private static void Marker(string kind, Vector3 position, Transform parent, RoomCatalog catalog)
    {
        // 괴물은 MonsterSpawner가 실제로 스폰하므로 모양 없이 위치만 남긴다. 이름으로 찾으니 이름은 그대로 둔다.
        // 재세동기 스테이션·숨는 캐비닛도 각자 스포너가 스폰하므로 바닥 위치만 남긴다.
        if (
            kind == DefibrillatorStationKind
            || kind == FactoryEscape.Hiding.HidingCabinetSpawner.SpawnMarkerName
            || kind == FactoryEscape.Hiding.HidingCabinetSpawner.BarrelMarkerName
        )
        {
            var station = new GameObject(kind).transform;
            station.SetParent(parent);
            station.position = position;
            return;
        }

        if (kind == "MonsterSpawnPoint")
        {
            var spot = new GameObject(kind).transform;
            spot.SetParent(parent);
            spot.position = position + Vector3.up * MonsterMarkerHeight;
            return;
        }

        // 회복 아이템은 캔 모델을 그 자리에 둔다. 줍기는 플레이어팀이 이 이름(RecoveryItemSpawnPoint)으로 찾아 연결한다.
        if (kind == RecoveryItemKind && catalog.RecoveryItem != null)
        {
            PlaceItem(
                catalog.RecoveryItem,
                kind,
                position,
                parent,
                catalog.RecoveryScale,
                new Color(1f, 0.7f, 0.45f),
                catalog.ItemOutline
            );
            return;
        }

        // 배터리도 줍기는 플레이어팀이 이 이름(BatterySpawnPoint)으로 찾아 연결한다.
        if (kind == BatteryKind && catalog.BatteryItem != null)
        {
            PlaceItem(
                catalog.BatteryItem,
                kind,
                position,
                parent,
                catalog.BatteryScale,
                new Color(0.45f, 0.85f, 1f),
                catalog.ItemOutline
            );
            return;
        }

        var baseMaterial = catalog.MarkerMaterial;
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

        // 빌드에서는 Shader.Find가 쓰지 않는 셰이더를 못 찾으므로 RoomCatalog의 머티리얼을 복사해 쓴다.
        var material =
            baseMaterial != null
                ? new Material(baseMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.color = style.color;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", style.color * 0.8f);
        go.GetComponent<Renderer>().material = material;
    }
}

// 생성된 맵이 사라질 때 구운 NavMesh도 함께 지운다. 다시 생성하면 NavMesh가 겹쳐 쌓이는 것을 막는다.
internal sealed class GeneratedNavMesh : MonoBehaviour
{
    public UnityEngine.AI.NavMeshDataInstance Instance { get; set; }

    private void OnDestroy()
    {
        Instance.Remove();
    }
}
