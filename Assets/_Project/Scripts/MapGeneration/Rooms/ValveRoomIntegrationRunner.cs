using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Rooms
{
    // ValveRoom_A / ValveRoom_Mission 을 박준성님 절차적 맵 생성기에 통합해 여러 시드로 검증한다.
    //
    // 왜 Play Mode 인가
    //   TempMapGenerator.Build 안의 Marker() 가 UnityEngine.Object.Destroy 를 쓴다.
    //   Destroy 는 Edit Mode 에서 예외를 던지므로 Edit Mode 검증기로는 생성 자체가 불가능하다.
    //   또 TempMapGenerator.Generate 는 internal 이라 Assembly-CSharp 안에 있어야 부를 수 있다.
    //
    // 2차 실행(2026-10-22)에서 PASS 0/24 의 유일한 원인이었던
    // "빈 메시 @ SpawnMarkers/BatterySpawnPoint" 를 추적한 결과
    //   - TempMapGenerator 는 catalog.BatteryItem 이 있을 때만 BatterySpawnPoint 를 만든다.
    //     (없으면 이름이 ItemSpawnPoint 인 초록 상자로 떨어진다.) 즉 빈 자리 표식이 아니라
    //     실제 모델 프리팹 인스턴스다.
    //   - 그 프리팹 EnergyCell_1_1 은 MeshFilter 에 메시 guid 를 들고 있지만,
    //     그 메시가 들어 있는 EnergyCell_1_1.obj 가 프로젝트에 없다.
    //     .gitignore 521행의 *.obj 규칙이 3D 모델까지 같이 걸러서 커밋된 적이 없다.
    //   - MaxItems 8 - 층별 회복 아이템 3 = 맵마다 배터리 5개. 보고서의 5건과 정확히 맞는다.
    // 따라서 이것은 정상적인 빈 마커가 아니라 **진짜 Missing Mesh** 이므로 검사에서 빼지 않는다.
    // 대신 실패의 책임 범위를 나눠 "밸브실 문제"와 "맵 공통 에셋 문제"를 따로 읽을 수 있게 한다.
    // 전체 PASS 기준은 그대로 엄격하게 둔다.
    public sealed class ValveRoomIntegrationRunner : MonoBehaviour
    {
        private const float Tile = 6f;
        private const float FloorHeight = 9f;
        private const int GridSize = 10;
        private const float AgentEye = 0.5f;
        private const float DoorInset = 1.2f;
        private const float DoorSampleRadius = 1f;
        private const float SkidSampleRadius = 0.6f;
        private const float StartSampleRadius = 2f;
        private const int MaxListedRefs = 25;
        private const string RoomA = "ValveRoom_A";
        private const string RoomMission = "ValveRoom_Mission";
        private const string ValveScope = "밸브실";
        private const string MapScope = "맵 공통";
        private const string ReportPath =
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Integration.Report.md";

        [SerializeField]
        private int _firstSeed = 1001;

        [SerializeField]
        private int _seedStep = 977;

        [SerializeField]
        private int _seedCount = 24;

        [SerializeField]
        private bool _runOnStart = true;

        [SerializeField]
        private bool _exitPlayModeWhenDone = true;

        private readonly List<SeedResult> _results = new List<SeedResult>();
        private readonly SortedDictionary<string, int> _brokenRefs =
            new SortedDictionary<string, int>();

        private readonly struct Failure
        {
            public Failure(string scope, string text)
            {
                Scope = scope;
                Text = text;
            }

            public string Scope { get; }
            public string Text { get; }
        }

        private sealed class RoomHit
        {
            public string Label;
            public int Floor;
            public float Yaw;
            public int LinkedDoors;
            public int TotalDoors;
            public bool ThresholdsOnMesh;
            public bool InsideLoopOk;
            public bool ReachableFromStart;
            public bool SkidInteriorWalkable;
        }

        private sealed class SeedResult
        {
            public int Seed;
            public bool Generated;
            public int RoomCount;
            public int ValveACount;
            public int ValveMissionCount;
            public int LinkedDoors;
            public int TotalValveDoors;
            public int NavReachable;
            public int NavChecked;
            public int MissingRefs;
            public int MissingRefsInValveRooms;
            public readonly List<float> Yaws = new List<float>();
            public readonly List<Failure> Failures = new List<Failure>();
            public readonly List<RoomHit> Hits = new List<RoomHit>();

            // 전체 판정. 어떤 범위든 실패가 하나라도 있으면 FAIL. (기준을 바꾸지 않는다.)
            public bool IsPass => Generated && Failures.Count == 0;

            // 밸브실 통합 자체의 판정. 맵 공통 에셋 문제와 섞이지 않게 따로 본다.
            public bool IsValvePass => Generated && !Failures.Any(f => f.Scope == ValveScope);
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
            _brokenRefs.Clear();
            for (int i = 0; i < _seedCount; i++)
            {
                int seed = _firstSeed + (i * _seedStep);
                ClearMap();
                yield return null;

                TempMapGenerator.Generate(seed, true);
                yield return null;

                _results.Add(Evaluate(seed));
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

        private static void ClearMap()
        {
            foreach (var root in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (root != null && root.parent == null && root.name == "GeneratedMap")
                {
                    Object.Destroy(root.gameObject);
                }
            }
        }

        private SeedResult Evaluate(int seed)
        {
            var result = new SeedResult { Seed = seed };
            var root = GameObject.Find("GeneratedMap");
            if (root == null)
            {
                result.Failures.Add(new Failure(MapScope, "GeneratedMap 없음 (생성 실패)"));
                return result;
            }

            result.Generated = true;
            var rooms = root.transform.Cast<Transform>().Where(t => t.name.Contains("F_")).ToList();
            result.RoomCount = rooms.Count;

            var cellOwner = new Dictionary<Vector3Int, string>();
            foreach (var room in rooms)
            {
                string prefabName = room.name.Substring(room.name.IndexOf("F_") + 2);
                string scope = prefabName.StartsWith("ValveRoom") ? ValveScope : MapScope;
                foreach (var cell in CellsOf(room))
                {
                    if (cellOwner.TryGetValue(cell, out string other))
                    {
                        result.Failures.Add(
                            new Failure(scope, $"격자 중복 {cell} : {prefabName} vs {other}")
                        );
                    }
                    else
                    {
                        cellOwner[cell] = prefabName;
                    }

                    if (cell.x < 0 || cell.x >= GridSize || cell.z < 0 || cell.z >= GridSize)
                    {
                        result.Failures.Add(
                            new Failure(scope, $"격자 범위 밖 {cell} : {prefabName}")
                        );
                    }
                }
            }

            var valveRooms = rooms
                .Where(r => r.name.EndsWith(RoomA) || r.name.EndsWith(RoomMission))
                .ToList();
            result.ValveACount = valveRooms.Count(r => r.name.EndsWith(RoomA));
            result.ValveMissionCount = valveRooms.Count(r => r.name.EndsWith(RoomMission));

            var playerStart = root.transform.Find("PlayerStart");
            if (playerStart == null)
            {
                result.Failures.Add(new Failure(MapScope, "PlayerStart 없음"));
            }

            foreach (var valve in valveRooms)
            {
                CheckOneRoom(valve, rooms, playerStart, result);
            }

            CollectMissingReferences(root.transform, valveRooms, result);
            int outside = result.MissingRefs - result.MissingRefsInValveRooms;
            if (result.MissingRefsInValveRooms > 0)
            {
                result.Failures.Add(
                    new Failure(
                        ValveScope,
                        $"밸브실 안 끊어진 메시/머티리얼 참조 {result.MissingRefsInValveRooms}개"
                    )
                );
            }

            if (outside > 0)
            {
                result.Failures.Add(
                    new Failure(MapScope, $"밸브실 밖 끊어진 메시/머티리얼 참조 {outside}개")
                );
            }

            return result;
        }

        private void CheckOneRoom(
            Transform valve,
            List<Transform> rooms,
            Transform playerStart,
            SeedResult result
        )
        {
            bool isMission = valve.name.EndsWith(RoomMission);
            string label = isMission ? RoomMission : RoomA;
            int wantWidth = isMission ? 3 : 2;
            int wantDepth = 2;
            var hit = new RoomHit
            {
                Label = label,
                Floor = Mathf.RoundToInt(valve.position.y / FloorHeight),
                Yaw = Mathf.Round(valve.eulerAngles.y),
            };
            result.Hits.Add(hit);
            result.Yaws.Add(hit.Yaw);
            string where = $"{label} {hit.Floor + 1}F";

            var cells = CellsOf(valve).Distinct().ToList();
            if (cells.Count != wantWidth * wantDepth)
            {
                Fail(result, $"{where} 점유 칸 {cells.Count}개 (기대 {wantWidth * wantDepth}개)");
            }

            int spanX = cells.Max(c => c.x) - cells.Min(c => c.x) + 1;
            int spanZ = cells.Max(c => c.z) - cells.Min(c => c.z) + 1;
            bool rotated =
                Mathf.Abs(Mathf.DeltaAngle(hit.Yaw, 90f)) < 1f
                || Mathf.Abs(Mathf.DeltaAngle(hit.Yaw, 270f)) < 1f;
            int expectX = rotated ? wantDepth : wantWidth;
            int expectZ = rotated ? wantWidth : wantDepth;
            if (spanX != expectX || spanZ != expectZ)
            {
                Fail(
                    result,
                    $"{where} yaw {hit.Yaw:0} 점유 모양 {spanX}x{spanZ} (기대 {expectX}x{expectZ})"
                );
            }

            var points = valve.Find("Points");
            var doors =
                points == null
                    ? new List<Transform>()
                    : points.Cast<Transform>().Where(t => t.name.StartsWith("DoorPoint")).ToList();
            hit.TotalDoors = doors.Count;
            result.TotalValveDoors += doors.Count;

            var entries = new List<Vector3>();
            bool thresholdsOk = true;
            foreach (var door in doors)
            {
                if (FindPartner(door, valve, rooms) == null)
                {
                    continue;
                }

                hit.LinkedDoors++;
                var inside = door.position - (door.forward * DoorInset) + (Vector3.up * AgentEye);
                if (
                    NavMesh.SamplePosition(
                        inside,
                        out var insideHit,
                        DoorSampleRadius,
                        NavMesh.AllAreas
                    )
                )
                {
                    entries.Add(insideHit.position);
                }
                else
                {
                    thresholdsOk = false;
                    Fail(result, $"{where} {door.name} 문 안쪽에 NavMesh 가 없음");
                }
            }

            result.LinkedDoors += hit.LinkedDoors;
            hit.ThresholdsOnMesh = thresholdsOk;
            result.NavChecked++;

            if (hit.LinkedDoors == 0)
            {
                Fail(result, $"{where} 어느 방과도 연결되지 않음");
                return;
            }

            if (entries.Count == 0)
            {
                return;
            }

            if (entries.Count >= 2)
            {
                var loop = new NavMeshPath();
                NavMesh.CalculatePath(entries[0], entries[1], NavMesh.AllAreas, loop);
                hit.InsideLoopOk = loop.status == NavMeshPathStatus.PathComplete;
                if (!hit.InsideLoopOk)
                {
                    Fail(result, $"{where} 방 안에서 문과 문 사이를 걸을 수 없음 ({loop.status})");
                }
            }
            else
            {
                hit.InsideLoopOk = true;
            }

            // 설비 안쪽은 Mission 설계상 막혀 있어야 한다 (ValveRoomMissionValidator 와 같은 기준).
            var skidCenter = valve.TransformPoint(
                new Vector3(wantWidth * Tile / 2f, 0.2f, wantDepth * Tile / 2f)
            );
            if (
                NavMesh.SamplePosition(
                    skidCenter,
                    out var skidHit,
                    SkidSampleRadius,
                    NavMesh.AllAreas
                )
            )
            {
                var into = new NavMeshPath();
                NavMesh.CalculatePath(entries[0], skidHit.position, NavMesh.AllAreas, into);
                hit.SkidInteriorWalkable = into.status == NavMeshPathStatus.PathComplete;
            }

            if (isMission && hit.SkidInteriorWalkable)
            {
                Fail(result, $"{where} 설비 안으로 걸어 들어갈 수 있음 (밀폐 실패)");
            }

            if (playerStart == null)
            {
                return;
            }

            if (
                !NavMesh.SamplePosition(
                    playerStart.position,
                    out var startHit,
                    StartSampleRadius,
                    NavMesh.AllAreas
                )
            )
            {
                result.Failures.Add(new Failure(MapScope, "PlayerStart 에 NavMesh 없음"));
                return;
            }

            var path = new NavMeshPath();
            NavMesh.CalculatePath(startHit.position, entries[0], NavMesh.AllAreas, path);
            hit.ReachableFromStart = path.status == NavMeshPathStatus.PathComplete;
            if (hit.ReachableFromStart)
            {
                result.NavReachable++;
            }
            else
            {
                Fail(
                    result,
                    $"{where} 시작 지점에서 도달 불가 ({path.status})"
                        + (hit.Floor > 0 ? " — 층간 이동(계단) NavMesh 를 의심" : "")
                );
            }
        }

        private static void Fail(SeedResult result, string text)
        {
            result.Failures.Add(new Failure(ValveScope, text));
        }

        private static Transform FindPartner(Transform door, Transform owner, List<Transform> rooms)
        {
            foreach (var room in rooms)
            {
                if (room == owner)
                {
                    continue;
                }

                var points = room.Find("Points");
                if (points == null)
                {
                    continue;
                }

                foreach (Transform other in points)
                {
                    if (!other.name.StartsWith("DoorPoint"))
                    {
                        continue;
                    }

                    if ((other.position - door.position).sqrMagnitude >= 0.01f)
                    {
                        continue;
                    }

                    if (Vector3.Dot(other.forward, door.forward) < -0.99f)
                    {
                        return other;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<Vector3Int> CellsOf(Transform room)
        {
            var structure = room.Find("Structure");
            if (structure == null)
            {
                yield break;
            }

            foreach (Transform tile in structure)
            {
                if (!tile.name.StartsWith("Floor Tile") || Mathf.Abs(tile.localPosition.y) > 0.01f)
                {
                    continue;
                }

                var center =
                    tile.position + (tile.rotation * new Vector3(Tile / 2f, 0f, Tile / 2f));
                yield return new Vector3Int(
                    Mathf.FloorToInt(center.x / Tile),
                    Mathf.RoundToInt(room.position.y / FloorHeight),
                    Mathf.FloorToInt(center.z / Tile)
                );
            }
        }

        // 끊어진 참조를 "몇 개"가 아니라 "어느 오브젝트"인지 남긴다.
        // 이름만 보고 걸러내지 않는다. 스폰 마커라도 메시가 비어 있으면 그대로 실패로 센다.
        private void CollectMissingReferences(
            Transform root,
            List<Transform> valveRooms,
            SeedResult result
        )
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    Record(filter.transform, "빈 메시", valveRooms, result);
                }
            }

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null)
                    {
                        Record(renderer.transform, $"빈 머티리얼[{i}]", valveRooms, result);
                    }
                    else if (
                        material.shader == null
                        || material.shader.name == "Hidden/InternalErrorShader"
                    )
                    {
                        Record(renderer.transform, $"깨진 셰이더[{i}]", valveRooms, result);
                    }
                }
            }
        }

        private void Record(
            Transform target,
            string kind,
            List<Transform> valveRooms,
            SeedResult result
        )
        {
            result.MissingRefs++;
            if (valveRooms.Any(v => target.IsChildOf(v)))
            {
                result.MissingRefsInValveRooms++;
            }

            string key = $"{kind} @ {PathOf(target)} [{OwnerOf(target)}]";
            _brokenRefs.TryGetValue(key, out int count);
            _brokenRefs[key] = count + 1;
        }

        // 끊어진 참조가 어느 방 프리팹 또는 어느 생성물에서 왔는지 한 단계로 알려 준다.
        private static string OwnerOf(Transform target)
        {
            var cursor = target;
            while (cursor != null && cursor.parent != null && cursor.parent.parent != null)
            {
                cursor = cursor.parent;
            }

            return cursor == null ? "?" : cursor.name;
        }

        private static string PathOf(Transform target)
        {
            var parts = new List<string>();
            var cursor = target;
            while (cursor != null && cursor.parent != null)
            {
                parts.Add(cursor.name);
                cursor = cursor.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        private void WriteReport()
        {
            var text = new StringBuilder();
            var culture = CultureInfo.InvariantCulture;
            int generated = _results.Count(r => r.Generated);
            int withA = _results.Count(r => r.ValveACount > 0);
            int withMission = _results.Count(r => r.ValveMissionCount > 0);
            int pass = _results.Count(r => r.IsPass);
            int valvePass = _results.Count(r => r.IsValvePass);
            var hits = _results.SelectMany(r => r.Hits).ToList();
            var control = _results
                .Where(r => r.ValveACount == 0 && r.ValveMissionCount == 0)
                .ToList();

            text.AppendLine("# ValveRoom 절차적 맵 통합 검증 보고서");
            text.AppendLine();
            text.AppendLine($"- 실행 시각: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            text.AppendLine($"- 시드 {_seedCount}개 ({_firstSeed} 부터 {_seedStep} 간격)");
            text.AppendLine($"- 생성 성공 {generated}/{_results.Count}");
            text.AppendLine(
                $"- ValveRoom_A 배치된 시드 {withA}개, 인스턴스 "
                    + $"{hits.Count(h => h.Label == RoomA)}개"
            );
            text.AppendLine(
                $"- ValveRoom_Mission 배치된 시드 {withMission}개, 인스턴스 "
                    + $"{hits.Count(h => h.Label == RoomMission)}개"
            );
            text.AppendLine(
                $"- **전체 PASS {pass}/{_results.Count}** (어떤 범위든 실패가 있으면 FAIL)"
            );
            text.AppendLine(
                $"- **밸브실 범위 PASS {valvePass}/{_results.Count}** "
                    + "(맵 공통 에셋 문제를 뺀 판정)"
            );
            text.AppendLine();
            text.AppendLine("## 시드별 결과");
            text.AppendLine();
            text.AppendLine(
                "| 시드 | 생성 | 방 수 | ValveA | Mission | 연결된 문 | 도달 | 끊어진 참조(밸브실) "
                    + "| 밸브실 | 전체 |"
            );
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var r in _results)
            {
                text.AppendLine(
                    string.Format(
                        culture,
                        "| {0} | {1} | {2} | {3} | {4} | {5}/{6} | {7}/{8} | {9} ({10}) "
                            + "| {11} | {12} |",
                        r.Seed,
                        r.Generated ? "OK" : "FAIL",
                        r.RoomCount,
                        r.ValveACount,
                        r.ValveMissionCount,
                        r.LinkedDoors,
                        r.TotalValveDoors,
                        r.NavReachable,
                        r.NavChecked,
                        r.MissingRefs,
                        r.MissingRefsInValveRooms,
                        r.IsValvePass ? "PASS" : "FAIL",
                        r.IsPass ? "PASS" : "FAIL"
                    )
                );
            }

            text.AppendLine();
            text.AppendLine("## 층별 집계 (층간 이동 NavMesh 판정용)");
            text.AppendLine();
            text.AppendLine("| 방 | 층 | 인스턴스 | 문턱 NavMesh | 방 안 통행 | 시작점에서 도달 |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- |");
            foreach (
                var group in hits.GroupBy(h => (h.Label, h.Floor))
                    .OrderBy(g => g.Key.Label)
                    .ThenBy(g => g.Key.Floor)
            )
            {
                text.AppendLine(
                    string.Format(
                        culture,
                        "| {0} | {1}F | {2} | {3}/{2} | {4}/{2} | {5}/{2} |",
                        group.Key.Label,
                        group.Key.Floor + 1,
                        group.Count(),
                        group.Count(h => h.ThresholdsOnMesh),
                        group.Count(h => h.InsideLoopOk),
                        group.Count(h => h.ReachableFromStart)
                    )
                );
            }

            text.AppendLine();
            text.AppendLine("## 설비 안쪽 통행 여부");
            text.AppendLine();
            text.AppendLine(
                "ValveRoom_Mission 은 설비(x 6~12, z 4~8) 안으로 들어갈 수 없어야 합니다. "
                    + "ValveRoom_A 는 막지 않은 설계라 들어가도 FAIL 이 아닙니다."
            );
            text.AppendLine();
            foreach (var group in hits.GroupBy(h => h.Label).OrderBy(g => g.Key))
            {
                text.AppendLine(
                    $"- {group.Key}: 설비 안까지 걸어 들어갈 수 있는 인스턴스 "
                        + $"{group.Count(h => h.SkidInteriorWalkable)}/{group.Count()}개"
                );
            }

            text.AppendLine();
            text.AppendLine("## 회전 분포");
            text.AppendLine();
            foreach (var group in hits.GroupBy(h => h.Yaw).OrderBy(g => g.Key))
            {
                text.AppendLine($"- {group.Key:0}도: {group.Count()}개");
            }

            text.AppendLine();
            text.AppendLine("## 끊어진 메시/머티리얼 참조 상세");
            text.AppendLine();
            if (_brokenRefs.Count == 0)
            {
                text.AppendLine("없음");
            }
            else
            {
                text.AppendLine(
                    $"서로 다른 위치 {_brokenRefs.Count}종. 아래는 상위 {MaxListedRefs}개입니다. "
                        + "대괄호 안은 이 오브젝트가 속한 최상위 생성물입니다."
                );
                text.AppendLine();
                text.AppendLine("| 발생 횟수 | 종류와 경로 |");
                text.AppendLine("| --- | --- |");
                foreach (
                    var entry in _brokenRefs.OrderByDescending(e => e.Value).Take(MaxListedRefs)
                )
                {
                    text.AppendLine($"| {entry.Value} | `{entry.Key}` |");
                }

                text.AppendLine();
                if (control.Count > 0)
                {
                    text.AppendLine(
                        "**대조군**: 밸브실이 하나도 배치되지 않은 시드 "
                            + $"{control.Count}개에서도 끊어진 참조가 "
                            + $"{string.Join(", ", control.Select(c => $"{c.Seed}→{c.MissingRefs}개"))} "
                            + "나왔습니다. 밸브실 밖에서 오는 참조인지 여기서 갈립니다."
                    );
                }
                else
                {
                    text.AppendLine(
                        "**대조군 없음**: 모든 시드에 밸브실이 배치되어 원인 분리를 못 했습니다. "
                            + "시드 범위를 바꿔 다시 돌리면 비교할 수 있습니다."
                    );
                }
            }

            var failures = _results.Where(r => r.Failures.Count > 0).ToList();
            text.AppendLine();
            text.AppendLine("## FAIL 상세 (범위 표시)");
            text.AppendLine();
            if (failures.Count == 0)
            {
                text.AppendLine("없음");
            }
            else
            {
                foreach (var r in failures)
                {
                    foreach (var f in r.Failures)
                    {
                        text.AppendLine($"- [{f.Scope}] 시드 {r.Seed}: {f.Text}");
                    }
                }
            }

            text.AppendLine();
            text.AppendLine("## NOT TESTED (이 도구로 확인할 수 없는 항목)");
            text.AppendLine();
            text.AppendLine(
                "- 실제 플레이어 캐릭터의 이동·충돌·문턱 걸림 (CharacterController 조작 필요)"
            );
            text.AppendLine("- 화면 밝기와 공포 분위기 체감");
            text.AppendLine("- 멀티플레이 동기화 상태에서의 생성 일치");
            text.AppendLine("- 미션 로직 동작 (아직 구현 범위 밖)");

            File.WriteAllText(ReportPath, text.ToString());
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
#endif
            Debug.Log(
                $"[ValveRoomIntegration] 시드 {_results.Count}개 검증 완료. "
                    + $"전체 PASS {pass}/{_results.Count}, 밸브실 범위 PASS "
                    + $"{valvePass}/{_results.Count}. 보고서: {ReportPath}"
            );
        }
    }
}
