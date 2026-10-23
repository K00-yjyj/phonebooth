using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // 같은 Seed면 같은 지점을 고른다. 층마다 환풍구를 배치하고 위아래 층을 짝지어 연결한다.
    // MonsterSandboxNavMesh는 Awake에서 NavMesh를 굽고 괴물을 켜므로, 이 생성은 Start에서 한다.
    // 실행 순서를 당겨 MonsterBrain.Start보다 먼저 돌려야 괴물이 사라질 환풍구를 참조하지 않는다.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class VentPlacementGenerator : MonoBehaviour
    {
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
            ClearGenerated();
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

            bool checkNavAccess = _requireNavAccess && HasBakedNavMesh();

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
            foreach (IGrouping<int, VentPlacementPoint> floor in floors)
            {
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

                if (selected.Count < _ventsPerFloor)
                {
                    report =
                        $"Seed {seed}, {floor.Key}층: 유효 환풍구 지점 {selected.Count}/{_ventsPerFloor}. "
                        + string.Join(" | ", failures);
                    LastReport = report;
                    return false;
                }

                selectedByFloor.Add(selected);
            }

            var modulesByFloor = new List<List<VentModule>>();
            for (int floorIndex = 0; floorIndex < selectedByFloor.Count; floorIndex++)
            {
                List<VentPlacementPoint> points = selectedByFloor[floorIndex];
                var modules = new List<VentModule>();
                for (int slot = 0; slot < points.Count; slot++)
                {
                    VentPlacementPoint point = points[slot];
                    GameObject instance = Instantiate(
                        _ventPrefab,
                        point.Position,
                        point.Rotation,
                        _generatedParent
                    );
                    instance.name = $"Vent_F{point.FloorIndex}_{slot + 1}";
                    VentModule module = instance.GetComponent<VentModule>();
                    module.Configure(
                        $"seed-{seed}-f{point.FloorIndex}-v{slot + 1}",
                        point.FloorIndex
                    );
                    modules.Add(module);
                }

                modulesByFloor.Add(modules);
            }

            ConnectAdjacentFloors(modulesByFloor);
            _seed = seed;

            if (checkNavAccess && !VerifyMonsterAccess(modulesByFloor, out string accessReason))
            {
                // 남겨 두면 괴물이 NavMesh 밖으로 Warp해 기존 오류가 그대로 재발한다.
                ClearGenerated();
                report = $"Seed {seed}: {accessReason}";
                LastReport = report;
                return false;
            }

            report = BuildReport(seed, modulesByFloor, checkNavAccess);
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

        // 괴물은 MonsterVent 위치로 걸어와 같은 위치로 Warp한다. 그 자리가 NavMesh 밖이면 경로가 끊긴다.
        private static bool VerifyMonsterAccess(
            IReadOnlyList<List<VentModule>> floors,
            out string reason
        )
        {
            foreach (List<VentModule> modules in floors)
            {
                foreach (VentModule module in modules)
                {
                    Vector3 access = module.MonsterAccessPosition;
                    if (!NavMesh.SamplePosition(access, out _, 0.3f, NavMesh.AllAreas))
                    {
                        reason = $"{module.name}의 괴물 진입 지점이 NavMesh 밖입니다({access:F2}).";
                        return false;
                    }
                }
            }

            reason = string.Empty;
            return true;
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
