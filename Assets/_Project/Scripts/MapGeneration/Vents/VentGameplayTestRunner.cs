using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // VentGameplayPlacer 를 공용 Gameplay 씬 없이 검증한다.
    //
    // 서버와 클라이언트의 차이를 그대로 재현한다.
    //   MapSeedSync 는 Generate(seed, IsServer) 를 부른다. 즉 NavMesh 는 서버만 굽는다.
    //   그래서 같은 시드로 bakeNavMesh=true(서버 조건)와 false(클라이언트 조건) 를 각각 돌리고
    //   두 배치 서명이 글자 하나까지 같은지 본다. 다르면 멀티에서 환풍구가 어긋난다는 뜻이다.
    //
    // Play Mode 에서 도는 이유는 ValveRoom 통합 테스트와 같다.
    //   TempMapGenerator.Build 의 Marker() 가 Object.Destroy 를 써서 Edit Mode 에서는 예외가 난다.
    //   또 Generate 가 internal 이라 Assembly-CSharp 안에 있어야 부를 수 있다.
    public sealed class VentGameplayTestRunner : MonoBehaviour
    {
        private const string MapRootName = "GeneratedMap";
        private const float AuditRadius = 0.3f;
        private const int MaxStage = 6;
        private const string ReportPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentGameplay.Report.md";

        [SerializeField]
        private VentGameplayPlacer _placer;

        [SerializeField]
        private int _firstSeed = 1001;

        [SerializeField]
        private int _seedStep = 977;

        [SerializeField]
        private int _seedCount = 250;

        [SerializeField]
        private int _ventsPerFloor = 4;

        [SerializeField]
        private float _floorHeight = 9f;

        [SerializeField]
        private bool _runOnStart = true;

        [SerializeField]
        private bool _exitPlayModeWhenDone = true;

        private readonly List<SeedResult> _results = new List<SeedResult>();
        private bool _environmentBroken;

        private sealed class SeedResult
        {
            public int Seed;
            public bool ServerPlaced;
            public bool ClientPlaced;
            public int ServerCount;
            public int ClientCount;
            public string ServerSignature = string.Empty;
            public string ClientSignature = string.Empty;
            public string ServerFloors = string.Empty;
            public bool ClientHadNavMesh;
            public int Stage;
            public int EmptyFloors;
            public int ShortFloors;
            public List<VentPick> Picks = new List<VentPick>();
            public bool AuditRan;
            public bool AuditPassed;
            public string AuditDetail = string.Empty;
            public readonly List<string> Failures = new List<string>();

            // 양쪽 다 배치에 성공해야 비교가 의미 있다.
            public bool ComparisonPossible =>
                ServerPlaced && ClientPlaced && !string.IsNullOrEmpty(ServerSignature);

            public bool SignaturesMatch => ComparisonPossible && ServerSignature == ClientSignature;

            public int FloorsInMap;
            public string ServerCensus = string.Empty;
            public string ServerDoorAudit = string.Empty;
            public string ForeignColliders = string.Empty;

            public bool IsPass => Failures.Count == 0;
        }

        private IEnumerator Start()
        {
            if (!_runOnStart)
            {
                yield break;
            }

            yield return RunAll();
        }

        public IEnumerator RunAll()
        {
            _results.Clear();
            if (_placer == null)
            {
                Debug.LogError("[VentGameplayTest] VentGameplayPlacer 참조가 비어 있습니다.");
                yield break;
            }

            // 자동 배치를 멈추고 이 러너가 조건을 정해 직접 부른다.
            _placer.enabled = false;
            _placer.Configure(
                VentGameplayPlacer.SelectionMode.Deterministic,
                _ventsPerFloor,
                _floorHeight
            );

            for (int i = 0; i < _seedCount; i++)
            {
                int seed = _firstSeed + (i * _seedStep);

                // 단계마다 나오는 맵 종류가 달라 1~6단계를 돌아가며 쓴다(6단계부터 같은 구성).
                var result = new SeedResult { Seed = seed, Stage = (i % MaxStage) + 1 };

                yield return RunOne(seed, true, result);
                if (_environmentBroken)
                {
                    _results.Add(result);
                    ReportBrokenEnvironment();
                    break;
                }

                yield return RunOne(seed, false, result);

                if (result.ComparisonPossible && !result.SignaturesMatch)
                {
                    result.Failures.Add(
                        "서버 조건과 클라이언트 조건의 배치가 다릅니다."
                            + $" 서버 {result.ServerCount}개 / 클라이언트 {result.ClientCount}개"
                    );
                }
                else if (!result.ComparisonPossible)
                {
                    // 배치 자체가 실패한 것이라 결정성 판정이 아니다. 실패는 이미 따로 기록돼 있다.
                    result.Failures.Add("배치가 실패해 서버·클라이언트 비교를 하지 못했습니다.");
                }

                if (result.ClientHadNavMesh)
                {
                    result.Failures.Add(
                        "클라이언트 조건인데 NavMesh 가 남아 있어 비교가 무의미합니다."
                    );
                }

                _results.Add(result);
            }

            ClearMap();
            WriteReport();

#if UNITY_EDITOR
            if (_exitPlayModeWhenDone)
            {
                UnityEditor.EditorApplication.isPlaying = false;
            }
#endif
        }

        // 맵이 아예 안 만들어지면 남은 시드를 다 돌려도 같은 오류만 쌓인다.
        // 원인을 한 번만 또렷하게 남기고 멈춘다.
        private void ReportBrokenEnvironment()
        {
            var generator = FindFirstObjectByType<TempMapGenerator>();
            string where =
                generator == null
                    ? "씬에 TempMapGenerator 가 없습니다."
                    : $"TempMapGenerator 는 '{generator.name}' 에 있습니다. "
                        + "Inspector 의 Catalog 칸이 비어 있는지 확인하세요.";

            Debug.LogError(
                "[VentGameplayTest] 맵 생성에 실패해 검증을 중단합니다. "
                    + "환풍구 결정성은 확인되지 않았습니다.\n"
                    + $"  {where}\n"
                    + "  Setup Vent Gameplay Test 를 다시 실행해 테스트 씬을 새로 만드세요."
            );
        }

        private IEnumerator RunOne(int seed, bool asServer, SeedResult result)
        {
            ClearMap();
            yield return null;

            // 앞 맵의 NavMesh 는 GeneratedNavMesh.OnDestroy 가 지운다. 지워질 때까지 기다린다.
            for (int guard = 0; guard < 10; guard++)
            {
                if (NavMesh.CalculateTriangulation().indices.Length == 0)
                {
                    break;
                }

                yield return null;
            }

            TempMapGenerator.Generate(seed, asServer, result.Stage);
            yield return null;

            bool hasNavMesh = NavMesh.CalculateTriangulation().indices.Length > 0;
            if (!asServer)
            {
                result.ClientHadNavMesh = hasNavMesh;
            }

            GameObject map = GameObject.Find(MapRootName);
            if (map == null)
            {
                result.Failures.Add($"{Label(asServer)}: 맵 생성 실패");
                _environmentBroken = true;
                yield break;
            }

            // 실제 멀티플레이와 같다. 서버는 NavMesh로 고르고, 클라이언트는 서버 목록을 그대로 놓는다.
            if (asServer)
            {
                _placer.PlaceAsHost(map.transform, seed, Label(true));
                result.Picks = _placer.LastPicks.ToList();
            }
            else
            {
                _placer.PlaceFromPicks(map.transform, seed, Label(false), result.Picks);
            }

            var modules = CollectModules(map.transform);

            if (asServer)
            {
                result.FloorsInMap = CountFloors(map.transform);
                result.ServerCensus = _placer.LastCensus;
                result.ServerDoorAudit = _placer.LastDoorAudit;
                result.ForeignColliders = _placer.LastForeignColliders;
                result.ServerPlaced = _placer.PlacedCount > 0;
                result.ServerCount = _placer.PlacedCount;
                result.ServerSignature = _placer.LastSignature;
                result.ServerFloors = FloorBreakdown(modules);
                result.AuditRan = hasNavMesh;
                result.AuditPassed = _placer.LastAuditPassed;
                result.AuditDetail = _placer.LastAudit;

                if (!result.ServerPlaced)
                {
                    result.Failures.Add($"서버 조건: 배치 실패 — {_placer.LastReport}");
                }

                if (hasNavMesh && !_placer.LastAuditPassed)
                {
                    result.Failures.Add($"괴물 진입 지점 감사 실패 — {_placer.LastAudit}");
                }

                CheckFloorCounts(modules, result);
            }
            else
            {
                result.ClientPlaced = _placer.PlacedCount > 0;
                result.ClientCount = _placer.PlacedCount;
                result.ClientSignature = _placer.LastSignature;
                if (!result.ClientPlaced)
                {
                    result.Failures.Add($"클라이언트 조건: 배치 실패 — {_placer.LastReport}");
                }
            }
        }

        private void CheckFloorCounts(List<VentModule> modules, SeedResult result)
        {
            // 한 층이라도 환풍구가 없으면 괴물이 그 층을 환풍구로 드나들 수 없다.
            // 후보가 없어 층이 통째로 빠지는 경우를 잡으려고 맵의 층 수부터 센다.
            var counts = modules
                .GroupBy(module => module.FloorIndex)
                .ToDictionary(group => group.Key, group => group.Count());
            for (int floor = 0; floor < result.FloorsInMap; floor++)
            {
                counts.TryGetValue(floor, out int placed);
                if (placed == 0)
                {
                    result.EmptyFloors++;
                }
                else if (placed < _ventsPerFloor)
                {
                    result.ShortFloors++;
                }

                if (placed != _ventsPerFloor)
                {
                    result.Failures.Add(
                        $"{floor + 1}층 환풍구 {placed}개 (기대 {_ventsPerFloor}개)"
                    );
                }
            }

            foreach (VentModule module in modules)
            {
                if (module.MonsterVent == null)
                {
                    result.Failures.Add($"{module.VentId}: MonsterVent 참조 없음");
                    continue;
                }

                Vector3 access = module.MonsterAccessPosition;
                if (Mathf.Abs(access.y - module.transform.position.y) > 1f)
                {
                    result.Failures.Add(
                        $"{module.VentId}: 괴물 진입 지점 높이가 환풍구와 {access.y:F2} 차이"
                    );
                }
            }
        }

        private static string MatchLabel(SeedResult result)
        {
            if (!result.ComparisonPossible)
            {
                return "비교 불가";
            }

            return result.SignaturesMatch ? "일치" : "**불일치**";
        }

        private static string AuditLabel(SeedResult result)
        {
            if (!result.AuditRan)
            {
                return "건너뜀";
            }

            return result.AuditPassed ? "통과" : "**실패**";
        }

        // 맵이 실제로 몇 개 층을 쓰는지 센다. 방 오브젝트의 y 를 층 높이로 나눈다.
        private static int CountFloors(Transform mapRoot)
        {
            int top = -1;
            foreach (Transform room in mapRoot)
            {
                if (room.Find("Points") == null)
                {
                    continue;
                }

                top = Mathf.Max(top, Mathf.RoundToInt(room.position.y / 9f));
            }

            return top + 1;
        }

        private static string Label(bool asServer)
        {
            return asServer ? "서버 조건 (NavMesh 있음)" : "클라이언트 조건 (NavMesh 없음)";
        }

        private static void ClearMap()
        {
            foreach (var root in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (root != null && root.parent == null && root.name == MapRootName)
                {
                    Object.Destroy(root.gameObject);
                }
            }
        }

        private static List<VentModule> CollectModules(Transform root)
        {
            Transform generated = root.Find("GeneratedVents");
            if (generated == null)
            {
                return new List<VentModule>();
            }

            return generated.GetComponentsInChildren<VentModule>().ToList();
        }

        private static string FloorBreakdown(List<VentModule> modules)
        {
            return string.Join(
                ", ",
                modules
                    .GroupBy(module => module.FloorIndex)
                    .OrderBy(group => group.Key)
                    .Select(group => $"{group.Key + 1}층 {group.Count()}개")
            );
        }

        private void WriteReport()
        {
            var text = new StringBuilder();
            var culture = CultureInfo.InvariantCulture;
            int pass = _results.Count(r => r.IsPass);
            int matched = _results.Count(r => r.SignaturesMatch);
            int audited = _results.Count(r => r.AuditRan);
            int auditPass = _results.Count(r => r.AuditRan && r.AuditPassed);

            text.AppendLine("# 환풍구 Gameplay 배치 검증 보고서");
            text.AppendLine();
            text.AppendLine($"- 실행 시각: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            text.AppendLine($"- 시드 {_seedCount}개 ({_firstSeed} 부터 {_seedStep} 간격)");
            text.AppendLine($"- 층 높이 {_floorHeight:0.#}m, 층당 환풍구 {_ventsPerFloor}개");
            text.AppendLine($"- **전체 PASS {pass}/{_results.Count}**");
            if (_environmentBroken)
            {
                text.AppendLine();
                text.AppendLine(
                    "> **테스트 환경이 깨져 중단했습니다.** 맵 자체가 생성되지 않아 "
                        + "환풍구 결정성은 확인되지 않았습니다. 아래 숫자는 의미가 없습니다."
                );
            }
            text.AppendLine($"- 서버·클라이언트 배치 일치 {matched}/{_results.Count}");
            text.AppendLine($"- 괴물 진입 지점 감사 통과 {auditPass}/{audited}");
            text.AppendLine(
                $"- **환풍구가 없는 층 {_results.Sum(r => r.EmptyFloors)}개** "
                    + $"(시드 {_results.Count(r => r.EmptyFloors > 0)}개)"
            );
            text.AppendLine(
                $"- {_ventsPerFloor}개보다 적은 층 {_results.Sum(r => r.ShortFloors)}개 "
                    + $"(시드 {_results.Count(r => r.ShortFloors > 0)}개)"
            );
            text.AppendLine(
                "- 배치 방식: 서버 조건은 NavMesh로 골라 목록을 만들고(PlaceAsHost), "
                    + "클라이언트 조건은 그 목록을 그대로 놓는다(PlaceFromPicks). 실제 멀티플레이와 같다."
            );
            text.AppendLine(
                "- 방 목록: Horror·Office 를 시드로 고른다. 단계 1~6 을 돌아가며 쓴다."
            );
            text.AppendLine();
            text.AppendLine("## 시드별 결과");
            text.AppendLine();
            text.AppendLine(
                "| 시드 | 단계 | 서버 배치 | 클라 배치 | 서명 일치 | 층별(서버) | 진입 감사 | 결과 |"
            );
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var r in _results)
            {
                text.AppendLine(
                    string.Format(
                        culture,
                        "| {0} | {7} | {1}개 | {2}개 | {3} | {4} | {5} | {6} |",
                        r.Seed,
                        r.ServerCount,
                        r.ClientCount,
                        MatchLabel(r),
                        string.IsNullOrEmpty(r.ServerFloors) ? "-" : r.ServerFloors,
                        AuditLabel(r),
                        r.IsPass ? "PASS" : "FAIL",
                        r.Stage
                    )
                );
            }

            var failed = _results.Where(r => r.Failures.Count > 0).ToList();
            text.AppendLine();
            text.AppendLine("## FAIL 상세");
            text.AppendLine();
            if (failed.Count == 0)
            {
                text.AppendLine("없음");
            }
            else
            {
                foreach (var r in failed)
                {
                    foreach (string f in r.Failures)
                    {
                        text.AppendLine($"- 시드 {r.Seed}: {f}");
                    }
                }
            }

            var censusRows = _results
                .Where(r =>
                    r.Failures.Count > 0
                    && (
                        !string.IsNullOrEmpty(r.ServerCensus)
                        || !string.IsNullOrEmpty(r.ServerDoorAudit)
                    )
                )
                .ToList();
            if (censusRows.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("## 실패 시드의 후보 집계 (서버 조건)");
                text.AppendLine();
                foreach (var r in censusRows)
                {
                    text.AppendLine($"### 시드 {r.Seed} (맵 {r.FloorsInMap}개 층)");
                    text.AppendLine();
                    text.AppendLine("```");
                    text.AppendLine(r.ServerCensus);
                    text.AppendLine("```");
                    if (string.IsNullOrEmpty(r.ServerDoorAudit))
                    {
                        continue;
                    }

                    text.AppendLine();
                    text.AppendLine("문 전수 조사 (DoorPoint 를 하나도 빠뜨리지 않고 분류)");
                    text.AppendLine();
                    text.AppendLine("```");
                    text.AppendLine(r.ServerDoorAudit);
                    text.AppendLine("```");
                }
            }

            var foreign = _results.Where(r => !string.IsNullOrEmpty(r.ForeignColliders)).ToList();
            text.AppendLine();
            text.AppendLine("## 배치 시점의 맵 밖 콜라이더 (결정성 위험 신호)");
            text.AppendLine();
            if (foreign.Count == 0)
            {
                text.AppendLine(
                    "없음. 이 Sandbox 에는 플레이어·괴물이 없으므로 당연한 결과이고, "
                        + "실제 Gameplay 에서도 없다는 뜻은 아닙니다."
                );
            }
            else
            {
                foreach (var r in foreign)
                {
                    text.AppendLine($"- 시드 {r.Seed}: {r.ForeignColliders}");
                }
            }

            text.AppendLine();
            text.AppendLine("## 배치 서명 (서버 조건)");
            text.AppendLine();
            foreach (var r in _results.Take(3))
            {
                text.AppendLine($"- 시드 {r.Seed}: `{r.ServerSignature}`");
            }

            text.AppendLine();
            text.AppendLine("## NOT TESTED");
            text.AppendLine();
            text.AppendLine(
                "- **실제 Netcode 메시지 전송**. 이 도구는 같은 프로세스에서 서버가 고른 목록을 "
                    + "클라이언트 조건에 그대로 넘긴 것이고, 메시지 요청·전송은 거치지 않습니다."
            );
            text.AppendLine("- 괴물이 실제로 환풍구를 타고 층을 옮기는 플레이 동작");
            text.AppendLine("- 긁힘 소리 (AudioSource 에 클립 미할당 상태)");
            text.AppendLine("- Gameplay 씬에서의 실행 (씬 수정 승인 전까지 연결 안 됨)");

            File.WriteAllText(ReportPath, text.ToString());
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            Debug.Log(
                $"[VentGameplayTest] 시드 {_results.Count}개 완료. PASS {pass}/{_results.Count}, "
                    + $"서명 일치 {matched}/{_results.Count}, 감사 통과 {auditPass}/{audited}, "
                    + $"빈 층 {_results.Sum(r => r.EmptyFloors)}개, "
                    + $"{_ventsPerFloor}개 미만 층 {_results.Sum(r => r.ShortFloors)}개. "
                    + $"보고서: {ReportPath}"
            );
        }
    }
}
