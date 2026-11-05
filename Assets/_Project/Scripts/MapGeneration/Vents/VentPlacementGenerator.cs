using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // 서버가 고른 환풍구 하나. 맵은 모든 피어가 같은 시드로 같게 만들므로 같은 후보를 찾을 수 있다.
    // 같은 방이 두 번 나오면 후보 ID도 겹치므로 위치를 함께 보내 위치가 맞는 후보를 쓴다.
    // Slot 은 환풍구 이름·ID(v1, v2…)에 쓰는 번호라 그대로 넘겨야 피어끼리 ID가 같다.
    public readonly struct VentPick
    {
        public readonly string CandidateId;
        public readonly int FloorIndex;
        public readonly int Slot;
        public readonly Vector3 Position;

        public VentPick(string candidateId, int floorIndex, int slot, Vector3 position)
        {
            CandidateId = candidateId;
            FloorIndex = floorIndex;
            Slot = slot;
            Position = position;
        }
    }

    // 같은 Seed면 같은 지점을 고른다. 층마다 환풍구를 배치하고 위아래 층을 짝지어 연결한다.
    // MonsterSandboxNavMesh는 Awake에서 NavMesh를 굽고 괴물을 켜므로, 이 생성은 Start에서 한다.
    // 실행 순서를 당겨 MonsterBrain.Start보다 먼저 돌려야 괴물이 사라질 환풍구를 참조하지 않는다.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class VentPlacementGenerator : MonoBehaviour
    {
        private const string ClosedWallPrefix = "Wall DoorClosed";
        private const string PlainWallPrefix = "Wall Plain";
        private const string PlacedPlainWallName = "Wall Plain (Vent)";

        [SerializeField]
        private GameObject _ventPrefab;

        [SerializeField]
        private Transform _placementPointsRoot;

        [SerializeField]
        private Transform _generatedParent;

        [SerializeField, Min(1)]
        private int _ventsPerFloor = 2;

        [SerializeField, Min(1f)]
        private float _minimumSpacing = 1.5f;

        [SerializeField]
        private int _seed = 214;

        [SerializeField]
        private bool _generateOnStart = true;

        // NavMesh가 있으면 괴물이 설 자리가 NavMesh 위인지까지 검사한다. 에디터 빌드 시점에는 자동으로 건너뛴다.
        [SerializeField]
        private bool _requireNavAccess = true;

        public int Seed => _seed;
        public string LastReport { get; private set; }

        // 마지막으로 실제 배치한 환풍구. 층 순서·층 안 순서가 연결 순서이므로 그대로 보존한다.
        public IReadOnlyList<VentPick> LastPicks => _lastPicks;

        private readonly List<VentPick> _lastPicks = new List<VentPick>();

        public void Setup(
            GameObject ventPrefab,
            Transform placementPointsRoot,
            Transform generatedParent,
            int ventsPerFloor,
            int seed,
            bool generateOnStart,
            bool requireNavAccess = true
        )
        {
            _ventPrefab = ventPrefab;
            _placementPointsRoot = placementPointsRoot;
            _generatedParent = generatedParent;
            _ventsPerFloor = Mathf.Max(1, ventsPerFloor);
            _seed = seed;
            _generateOnStart = generateOnStart;
            _requireNavAccess = requireNavAccess;
        }

        private void Start()
        {
            if (!_generateOnStart)
            {
                return;
            }

            if (TryGenerate(_seed, out string report))
            {
                Debug.Log($"[VentPlacement] {report}", this);
            }
            else
            {
                Debug.LogError($"[VentPlacement] {report}", this);
            }
        }

        [ContextMenu("Generate With Current Seed")]
        public void GenerateWithCurrentSeed()
        {
            if (TryGenerate(_seed, out string report))
            {
                Debug.Log($"[VentPlacement] {report}", this);
            }
            else
            {
                Debug.LogError($"[VentPlacement] {report}", this);
            }
        }

        public bool TryGenerate(int seed, out string report)
        {
            return TryGenerate(seed, null, out report);
        }

        // picks 가 있으면 고르지 않고 그 목록대로만 놓는다. 서버가 고른 결과를 클라이언트가 따라 할 때 쓴다.
        public bool TryGenerate(int seed, IReadOnlyList<VentPick> picks, out string report)
        {
            ClearGenerated();
            _lastPicks.Clear();
            if (_ventPrefab == null || _placementPointsRoot == null || _generatedParent == null)
            {
                report = "Prefab, PlacementPointsRoot, GeneratedParent를 모두 연결해야 합니다.";
                LastReport = report;
                return false;
            }

            VentModule prefabModule = _ventPrefab.GetComponent<VentModule>();
            if (prefabModule == null)
            {
                report = "환풍구 Prefab에 VentModule이 없습니다.";
                LastReport = report;
                return false;
            }

            if (!prefabModule.HasRequiredReferences(out string prefabReason))
            {
                report = $"환풍구 Prefab 구성이 올바르지 않습니다: {prefabReason}";
                LastReport = report;
                return false;
            }

            bool checkNavAccess = picks == null && _requireNavAccess && HasBakedNavMesh();
            Vector3 accessOffset = MonsterAccessOffset(prefabModule);

            List<IGrouping<int, VentPlacementPoint>> floors = _placementPointsRoot
                .GetComponentsInChildren<VentPlacementPoint>(true)
                .OrderBy(point => point.FloorIndex)
                .ThenBy(point => point.StableId, StringComparer.Ordinal)
                .GroupBy(point => point.FloorIndex)
                .ToList();

            if (floors.Count < 2)
            {
                report = "층간 연결 검증을 위해 서로 다른 층의 배치 지점이 필요합니다.";
                LastReport = report;
                return false;
            }

            var selectedByFloor = new List<List<VentPlacementPoint>>();
            var slotsByFloor = new List<List<int>>();
            var shortfalls = new List<string>();
            var emptyFloors = new List<string>();
            if (picks != null)
            {
                if (!TryFollowPicks(floors, picks, selectedByFloor, slotsByFloor, out report))
                {
                    LastReport = report;
                    return false;
                }
            }

            foreach (IGrouping<int, VentPlacementPoint> floor in floors)
            {
                if (picks != null)
                {
                    break;
                }

                List<VentPlacementPoint> candidates = floor.ToList();
                Shuffle(candidates, new System.Random(CombineSeed(seed, floor.Key)));
                var selected = new List<VentPlacementPoint>();
                var failures = new List<string>();
                foreach (VentPlacementPoint candidate in candidates)
                {
                    if (!candidate.IsValid(out string reason))
                    {
                        failures.Add($"{candidate.StableId}: {reason}");
                        continue;
                    }

                    if (checkNavAccess && !candidate.TryGetNavAccess(out _, out string navReason))
                    {
                        failures.Add($"{candidate.StableId}: {navReason}");
                        continue;
                    }

                    // 괴물은 환풍구 앞 기준점이 아니라 MonsterVent 자리로 걸어온다. 배치 뒤 감사와 같은 자리를
                    // 미리 확인해야, 고른 뒤에 걷어내서 층 개수가 비는 일이 없다.
                    if (checkNavAccess && !IsOnNavMesh(candidate, accessOffset))
                    {
                        failures.Add($"{candidate.StableId}: 괴물 진입 지점이 NavMesh 밖입니다.");
                        continue;
                    }

                    if (!HasMinimumSpacing(candidate, selected))
                    {
                        failures.Add($"{candidate.StableId}: 다른 환풍구와 너무 가깝습니다.");
                        continue;
                    }

                    selected.Add(candidate);
                    if (selected.Count == _ventsPerFloor)
                    {
                        break;
                    }
                }

                // 목표 개수를 못 채워도 있는 만큼 깐다. 한 층이 0개여도 맵 전체를 버리지 않는다.
                // 예전에는 여기서 return false 를 해서 맵의 환풍구가 통째로 0개가 됐고,
                // 괴물 이동 기믹과 AI 학습이 같이 죽었다.
                // ConnectAdjacentFloors 가 next[slot % next.Count] 로 묶으므로 층당 1개면 연결된다.
                if (selected.Count == 0)
                {
                    emptyFloors.Add($"{floor.Key}층 ({string.Join(" | ", failures)})");
                }
                else if (selected.Count < _ventsPerFloor)
                {
                    shortfalls.Add(
                        $"{floor.Key}층 {selected.Count}/{_ventsPerFloor} "
                            + $"({string.Join(" | ", failures)})"
                    );
                }

                selectedByFloor.Add(selected);
                slotsByFloor.Add(Enumerable.Range(1, selected.Count).ToList());
            }

            var modulesByFloor = new List<List<VentModule>>();
            var pointOf = new Dictionary<VentModule, VentPlacementPoint>();
            for (int floorIndex = 0; floorIndex < selectedByFloor.Count; floorIndex++)
            {
                List<VentPlacementPoint> points = selectedByFloor[floorIndex];
                List<int> slots = slotsByFloor[floorIndex];
                var modules = new List<VentModule>();
                for (int index = 0; index < points.Count; index++)
                {
                    VentPlacementPoint point = points[index];
                    int slot = slots[index];
                    GameObject instance = Instantiate(
                        _ventPrefab,
                        point.Position,
                        point.Rotation,
                        _generatedParent
                    );
                    instance.name = $"Vent_F{point.FloorIndex}_{slot}";
                    ReplaceClosedDoorWall(point);
                    VentModule module = instance.GetComponent<VentModule>();
                    module.Configure($"seed-{seed}-f{point.FloorIndex}-v{slot}", point.FloorIndex);
                    modules.Add(module);
                    pointOf[module] = point;
                }

                modulesByFloor.Add(modules);
            }

            if (checkNavAccess)
            {
                int dropped = DropUnreachable(modulesByFloor, out string droppedDetail);
                if (dropped > 0)
                {
                    shortfalls.Add($"NavMesh 밖이라 제외한 {dropped}개 ({droppedDetail})");
                }
            }

            foreach (List<VentModule> modules in modulesByFloor)
            {
                foreach (VentModule module in modules)
                {
                    VentPlacementPoint point = pointOf[module];
                    _lastPicks.Add(
                        new VentPick(
                            point.StableId,
                            point.FloorIndex,
                            SlotOf(module.VentId),
                            point.Position
                        )
                    );
                }
            }

            // 빈 층은 연결 고리에서 빼야 한다. next.Count 가 0 이면 나눗셈에서 터진다.
            List<List<VentModule>> connectable = modulesByFloor
                .Where(modules => modules.Count > 0)
                .ToList();
            if (connectable.Count < 2)
            {
                ClearGenerated();
                report =
                    $"Seed {seed}: 환풍구가 있는 층이 {connectable.Count}개뿐이라 "
                    + "층간 연결을 만들 수 없습니다.";
                LastReport = report;
                return false;
            }

            ConnectAdjacentFloors(connectable);
            _seed = seed;

            report = BuildReport(seed, modulesByFloor, checkNavAccess);
            if (shortfalls.Count > 0)
            {
                report += $"\n  목표 미달 층: {string.Join(" / ", shortfalls)}";
            }

            if (emptyFloors.Count > 0)
            {
                report += $"\n  환풍구가 없는 층: {string.Join(" / ", emptyFloors)}";

                // 괴물이 그 층에서는 환풍구를 못 쓴다. 조용히 지나가면 안 된다.
                Debug.LogError($"[VentPlacement] {report}");
            }

            LastReport = report;
            return true;
        }

        public string CurrentLayoutSignature()
        {
            return string.Join(
                "|",
                _generatedParent
                    .GetComponentsInChildren<VentModule>()
                    .OrderBy(module => module.VentId, StringComparer.Ordinal)
                    .Select(module =>
                        $"{module.VentId}:{module.transform.position:F3}:{module.transform.eulerAngles.y:F1}"
                    )
            );
        }

        public void ClearGenerated()
        {
            if (_generatedParent == null)
            {
                return;
            }

            for (int i = _generatedParent.childCount - 1; i >= 0; i--)
            {
                GameObject child = _generatedParent.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.SetActive(false);
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private static bool HasBakedNavMesh()
        {
            return NavMesh.CalculateTriangulation().indices.Length > 0;
        }

        // 서버가 보낸 목록을 층별로 나눈다. 받은 순서가 연결 순서라 그대로 둔다.
        // 같은 ID·같은 위치의 후보가 하나라도 없으면 맵이 서버와 다르다는 뜻이라 엉뚱한 자리에 놓지 않고 멈춘다.
        private static bool TryFollowPicks(
            List<IGrouping<int, VentPlacementPoint>> floors,
            IReadOnlyList<VentPick> picks,
            List<List<VentPlacementPoint>> selectedByFloor,
            List<List<int>> slotsByFloor,
            out string report
        )
        {
            foreach (IGrouping<int, VentPlacementPoint> floor in floors)
            {
                var selected = new List<VentPlacementPoint>();
                var slots = new List<int>();
                foreach (VentPick pick in picks)
                {
                    if (pick.FloorIndex != floor.Key)
                    {
                        continue;
                    }

                    VentPlacementPoint point = FindPickedPoint(floor, pick);
                    if (point == null)
                    {
                        report =
                            $"서버가 고른 후보 {pick.CandidateId} {pick.Position:F2} 가 "
                            + "이 피어 맵에 없습니다.";
                        return false;
                    }

                    selected.Add(point);
                    slots.Add(pick.Slot);
                }

                selectedByFloor.Add(selected);
                slotsByFloor.Add(slots);
            }

            report = string.Empty;
            return true;
        }

        private static VentPlacementPoint FindPickedPoint(
            IEnumerable<VentPlacementPoint> floor,
            VentPick pick
        )
        {
            const float matchSqr = 0.25f;
            VentPlacementPoint best = null;
            float bestSqr = matchSqr;
            foreach (VentPlacementPoint point in floor)
            {
                if (!string.Equals(point.StableId, pick.CandidateId, StringComparison.Ordinal))
                {
                    continue;
                }

                float sqr = (point.Position - pick.Position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    best = point;
                    bestSqr = sqr;
                }
            }

            return best;
        }

        // 프리팹 루트 기준 MonsterVent 위치. 후보 자리에 같은 회전으로 놓이므로 그대로 옮겨 쓰면 된다.
        private static Vector3 MonsterAccessOffset(VentModule prefabModule)
        {
            Transform root = prefabModule.transform;
            return Quaternion.Inverse(root.rotation)
                * (prefabModule.EntryPoint.position - root.position);
        }

        // VentGameplayPlacer 감사와 같은 반경이다. 기준이 다르면 통과한 환풍구가 감사에서 떨어진다.
        private static bool IsOnNavMesh(VentPlacementPoint candidate, Vector3 accessOffset)
        {
            Vector3 access = candidate.Position + (candidate.Rotation * accessOffset);
            return NavMesh.SamplePosition(access, out _, 0.3f, NavMesh.AllAreas);
        }

        // VentId 는 seed-{시드}-f{층}-v{번호} 형식이다.
        private static int SlotOf(string ventId)
        {
            int mark = ventId.LastIndexOf("-v", StringComparison.Ordinal);
            return mark >= 0 && int.TryParse(ventId.Substring(mark + 2), out int slot) ? slot : 0;
        }

        // 괴물은 MonsterVent 위치로 걸어와 같은 위치로 Warp한다. 그 자리가 NavMesh 밖이면 경로가 끊긴다.
        // 예전에는 하나라도 걸리면 ClearGenerated 로 전부 지웠다. 멀쩡한 환풍구까지 사라져
        // 맵이 0개가 됐다. 이제는 걸린 것만 걷어내고 나머지는 남긴다.
        private static int DropUnreachable(
            IReadOnlyList<List<VentModule>> floors,
            out string detail
        )
        {
            var removed = new List<string>();
            foreach (List<VentModule> modules in floors)
            {
                for (int i = modules.Count - 1; i >= 0; i--)
                {
                    VentModule module = modules[i];
                    Vector3 access = module.MonsterAccessPosition;
                    if (NavMesh.SamplePosition(access, out _, 0.3f, NavMesh.AllAreas))
                    {
                        continue;
                    }

                    removed.Add($"{module.name} {access:F2}");
                    modules.RemoveAt(i);
                    if (Application.isPlaying)
                    {
                        Destroy(module.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(module.gameObject);
                    }
                }
            }

            detail = string.Join(" | ", removed);
            return removed.Count;
        }

        private static string BuildReport(
            int seed,
            IReadOnlyList<List<VentModule>> floors,
            bool checkedNavAccess
        )
        {
            int ventCount = floors.Sum(modules => modules.Count);
            var builder = new StringBuilder();
            builder.Append(
                $"Seed {seed}: {floors.Count}개 층, 환풍구 {ventCount}개 배치·연결 성공"
            );
            builder.Append(
                checkedNavAccess ? " (NavMesh 진입 검사 통과)" : " (NavMesh 없음, 검사 건너뜀)"
            );
            foreach (List<VentModule> modules in floors)
            {
                foreach (VentModule module in modules)
                {
                    string connected =
                        module.ConnectedVent != null ? module.ConnectedVent.name : "없음";
                    builder.Append(
                        $"\n  {module.name} 진입 {module.MonsterAccessPosition:F2} → 연결 {connected}"
                    );
                }
            }

            return builder.ToString();
        }

        private static int CombineSeed(int seed, int floorIndex)
        {
            unchecked
            {
                return seed * 397 ^ floorIndex;
            }
        }

        private bool HasMinimumSpacing(
            VentPlacementPoint candidate,
            IReadOnlyList<VentPlacementPoint> selected
        )
        {
            float minimumSqr = _minimumSpacing * _minimumSpacing;
            foreach (VentPlacementPoint point in selected)
            {
                if ((candidate.Position - point.Position).sqrMagnitude < minimumSqr)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Shuffle<T>(IList<T> items, System.Random random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int target = random.Next(i + 1);
                (items[i], items[target]) = (items[target], items[i]);
            }
        }

        // 환풍구가 봉인 철문 위에 얹히면 문짝 한가운데 그릴이 박힌 꼴이라 어색하다.
        // 환풍구가 실제로 붙는 자리만 민짜 벽으로 바꾼다. 환풍구 없는 막힌 문은 그대로 둔다.
        //
        // 옆 방이 민짜 벽을 대주는 자리는 ResolveOverlappingWalls 단계에서 이미 그 벽이
        // 살아남으므로 여기 걸리지 않는다. 옆에 아무것도 없는 자리만 처리한다.
        //
        // 민짜 벽 프리팹을 따로 참조하지 않고 같은 Structure 안의 민짜 벽을 복제한다.
        // RoomCatalog 의존을 늘리지 않으려는 것이고, 방마다 민짜 벽이 여러 장 있다.
        private static void ReplaceClosedDoorWall(VentPlacementPoint point)
        {
            Transform wall = point.DoorWall;
            if (wall == null || !wall.name.StartsWith(ClosedWallPrefix))
            {
                return;
            }

            Transform structure = wall.parent;
            if (structure == null)
            {
                return;
            }

            // 복도처럼 벽이 전부 문 자리인 방은 민짜 벽이 없으므로 다른 방의 것을 빌린다.
            Transform template = FindPlainWall(structure, wall);
            if (template == null)
            {
                template = FindPlainWallInMap(structure);
            }

            if (template == null)
            {
                // 복제할 민짜 벽이 없으면 건드리지 않는다. 기존 모습 그대로 남는다.
                return;
            }

            GameObject plain = Instantiate(
                template.gameObject,
                wall.position,
                wall.rotation,
                structure
            );
            plain.name = PlacedPlainWallName;
            wall.gameObject.SetActive(false);
        }

        private static Transform FindPlainWall(Transform structure, Transform exclude)
        {
            foreach (Transform sibling in structure)
            {
                if (sibling == exclude || !sibling.gameObject.activeSelf)
                {
                    continue;
                }

                if (sibling.name.StartsWith(PlainWallPrefix))
                {
                    return sibling;
                }
            }

            return null;
        }

        // 맵 루트 아래 방마다 Structure가 있다(맵/방/Structure/벽).
        private static Transform FindPlainWallInMap(Transform structure)
        {
            Transform map = structure.parent != null ? structure.parent.parent : null;
            if (map == null)
            {
                return null;
            }

            foreach (Transform room in map)
            {
                Transform other = room.Find(structure.name);
                if (other == null || other == structure)
                {
                    continue;
                }

                Transform plain = FindPlainWall(other, null);
                if (plain != null)
                {
                    return plain;
                }
            }

            return null;
        }

        private static void ConnectAdjacentFloors(IReadOnlyList<List<VentModule>> floors)
        {
            for (int floorIndex = 0; floorIndex < floors.Count; floorIndex++)
            {
                List<VentModule> current = floors[floorIndex];
                List<VentModule> next = floors[(floorIndex + 1) % floors.Count];
                for (int slot = 0; slot < current.Count; slot++)
                {
                    current[slot].SetConnectedVent(next[slot % next.Count]);
                }
            }
        }
    }
}
