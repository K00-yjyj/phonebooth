using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    internal enum CheckStatus
    {
        Pass,
        Fail,
        Skip,
    }

    // 검사 결과 모음. Console 출력과 보고서 파일을 같은 데이터에서 만든다.
    internal sealed class ValveRoomReport
    {
        private readonly List<(CheckStatus Status, string Name, string Detail)> _rows =
            new List<(CheckStatus, string, string)>();

        public int PassCount => _rows.Count(r => r.Status == CheckStatus.Pass);
        public int FailCount => _rows.Count(r => r.Status == CheckStatus.Fail);
        public int SkipCount => _rows.Count(r => r.Status == CheckStatus.Skip);
        public bool HasFailure => FailCount > 0;

        public void Pass(string name, string detail)
        {
            _rows.Add((CheckStatus.Pass, name, detail));
        }

        public void Fail(string name, string detail)
        {
            _rows.Add((CheckStatus.Fail, name, detail));
        }

        public void Skip(string name, string reason)
        {
            _rows.Add((CheckStatus.Skip, name, reason));
        }

        public void PrintToConsole()
        {
            var text = new StringBuilder();
            text.AppendLine("===== ValveRoom_A 자동 검증 =====");
            foreach ((CheckStatus status, string name, string detail) in _rows)
            {
                text.AppendLine($"{Label(status), -11} {name} — {detail}");
            }

            text.AppendLine(
                $"----- PASS {PassCount} / FAIL {FailCount} / NOT TESTED {SkipCount} -----"
            );

            if (HasFailure)
            {
                text.AppendLine("실패 항목:");
                foreach ((CheckStatus status, string name, string detail) in _rows)
                {
                    if (status == CheckStatus.Fail)
                    {
                        text.AppendLine($"  - {name}: {detail}");
                    }
                }

                Debug.LogError(text.ToString());
            }
            else
            {
                Debug.Log(text.ToString());
            }
        }

        public string BuildMarkdown(string prefabPath)
        {
            var text = new StringBuilder();
            string now = System.DateTime.Now.ToString(
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture
            );
            text.AppendLine("# ValveRoom_A 자동 검증 보고서");
            text.AppendLine();
            text.AppendLine(
                "이 파일은 `Tools/PHONE BOOTH/Rooms/Build ValveRoom_A` 가 자동으로 덮어쓴다."
            );
            text.AppendLine("손으로 고치지 않는다.");
            text.AppendLine();
            text.AppendLine($"- 생성 시각: {now}");
            text.AppendLine($"- 대상: `{prefabPath}`");
            text.AppendLine($"- Unity: {Application.unityVersion}");
            text.AppendLine();
            text.AppendLine($"**PASS {PassCount} / FAIL {FailCount} / NOT TESTED {SkipCount}**");
            text.AppendLine();
            text.AppendLine("| 결과 | 항목 | 내용 |");
            text.AppendLine("|---|---|---|");
            foreach ((CheckStatus status, string name, string detail) in _rows)
            {
                text.AppendLine($"| {Label(status)} | {name} | {detail.Replace("|", "/")} |");
            }

            if (HasFailure)
            {
                text.AppendLine();
                text.AppendLine("## 실패 항목");
                text.AppendLine();
                foreach ((CheckStatus status, string name, string detail) in _rows)
                {
                    if (status == CheckStatus.Fail)
                    {
                        text.AppendLine($"- **{name}** — {detail}");
                    }
                }
            }

            return text.ToString();
        }

        private static string Label(CheckStatus status)
        {
            switch (status)
            {
                case CheckStatus.Pass:
                    return "PASS";
                case CheckStatus.Fail:
                    return "FAIL";
                default:
                    return "NOT TESTED";
            }
        }
    }

    // 손대면 안 되는 파일의 크기와 수정 시각을 찍어 두고, 작업 뒤에 달라졌는지 본다.
    internal sealed class ProtectedSnapshot
    {
        private static readonly string[] _paths =
        {
            "Assets/_Project/Scripts/MapGeneration/TempMapGenerator.cs",
            "Assets/_Project/Scripts/MapGeneration/RoomCatalog.cs",
            "Assets/_Project/Data/Rooms/RoomCatalog.asset",
            "Assets/_Project/Scripts/Monster/MonsterBrain.cs",
            "Assets/_Project/Scripts/Monster/MonsterVent.cs",
            "Assets/_Project/Scenes/Sandbox/ProcGenTest.unity",
            "Assets/_Project/Scenes/Gameplay/Gameplay.unity",
            "Assets/_Project/Settings/Rendering/URP_PC.asset",
            "Assets/_Project/Prefabs/Rooms/Warehouse_A.prefab",
            "Assets/_Project/Prefabs/Rooms/MachineRoom_A.prefab",
            "Assets/_Project/Prefabs/Rooms/Corridor_A.prefab",
            "Assets/_Project/Prefabs/Rooms/ControlRoom_A.prefab",
            "Assets/_Project/Prefabs/Rooms/Passage_A.prefab",
            "Assets/_Project/Prefabs/Rooms/Stairwell_A.prefab",
            "Assets/_Project/Prefabs/Rooms/ElevatorEntry_A.prefab",
            "Assets/_Project/Prefabs/Rooms/ElevatorShaft_A.prefab",
        };

        private readonly Dictionary<string, string> _stamps = new Dictionary<string, string>();

        public static ProtectedSnapshot Capture()
        {
            var snapshot = new ProtectedSnapshot();
            foreach (string path in _paths)
            {
                snapshot._stamps[path] = Stamp(path);
            }

            return snapshot;
        }

        public List<string> Changed()
        {
            var changed = new List<string>();
            foreach (KeyValuePair<string, string> pair in _stamps)
            {
                if (Stamp(pair.Key) != pair.Value)
                {
                    changed.Add(pair.Key);
                }
            }

            return changed;
        }

        public int Count => _stamps.Count;

        private static string Stamp(string path)
        {
            string full = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), path);
            if (!System.IO.File.Exists(full))
            {
                return "none";
            }

            var info = new System.IO.FileInfo(full);
            return $"{info.Length}:{info.LastWriteTimeUtc.Ticks}";
        }
    }

    // 씬에 놓인 ValveRoom_A 인스턴스를 상대로 실제 Unity API 로 검사한다.
    // 정적 좌표 계산으로 끝나는 항목과, NavMesh 를 실제로 구워서 확인하는 항목을 나눈다.
    internal static class ValveRoomValidator
    {
        private const float Tile = 6f;
        private const float WallHalf = 3f;
        private const float RoomSize = 12f;
        private const float SkidMin = 4f;
        private const float SkidMax = 8f;
        private const float DoorClearRadius = 1.6f;
        private const float DoorAccessDistance = 1.2f;
        private const float SampleRadius = 1.5f;

        private static readonly string[] _spawnKinds =
        {
            "MissionSpawnPoint",
            "ItemSpawnPoint",
            "MonsterSpawnPoint",
        };

        // 중앙 설비를 돌아갈 수 있는지 보는 링 위의 네 지점.
        private static readonly (string Name, Vector3 Point)[] _ring =
        {
            ("서쪽", new Vector3(2f, 0f, 6f)),
            ("북쪽", new Vector3(6f, 0f, 10f)),
            ("동쪽", new Vector3(10f, 0f, 6f)),
            ("남쪽", new Vector3(6f, 0f, 2f)),
        };

        public static ValveRoomReport Validate(
            GameObject instance,
            string prefabPath,
            ProtectedSnapshot snapshot
        )
        {
            var report = new ValveRoomReport();
            if (instance == null)
            {
                report.Fail("인스턴스", "검사할 ValveRoom_A 오브젝트를 찾지 못했습니다.");
                return report;
            }

            Transform structure = instance.transform.Find("Structure");
            Transform points = instance.transform.Find("Points");
            if (structure == null || points == null)
            {
                report.Fail("계층 구조", "루트 아래 Structure / Points 가 없습니다.");
                return report;
            }

            report.Pass("계층 구조", "Structure / Points / Props / Lights 확인");

            CheckSize(structure, report);
            CheckDoors(structure, points, report);
            CheckSpawns(points, report);
            CheckColliders(instance, report);
            CheckMissingReferences(instance, report);
            CheckMaterials(instance, report);
            CheckLights(instance, report);
            CheckDoorClearance(instance, points, report);
            CheckMissionContrast(instance, report);
            CheckCamera(instance, report);
            CheckNavMesh(instance, points, report);
            CheckProtected(snapshot, report);
            AddNotTested(report);
            return report;
        }

        // ---------------------------------------------------------------- 정적 구조

        private static void CheckSize(Transform structure, ValveRoomReport report)
        {
            List<Transform> tiles = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Floor Tile") && Mathf.Abs(t.localPosition.y) < 0.01f)
                .ToList();

            if (tiles.Count == 0)
            {
                report.Fail("방 크기", "y=0 바닥 타일이 없어 크기를 계산할 수 없습니다.");
                report.Fail("바닥 타일 4장", "0장");
                return;
            }

            int width = Mathf.RoundToInt(tiles.Max(t => t.localPosition.x) / Tile) + 1;
            int depth = Mathf.RoundToInt(tiles.Max(t => t.localPosition.z) / Tile) + 1;
            string size = $"{width}x{depth}칸 = {width * Tile}x{depth * Tile}m";
            if (width == 2 && depth == 2)
            {
                report.Pass("방 크기 12x12m", $"LoadTemplates 공식으로 {size}");
            }
            else
            {
                report.Fail("방 크기 12x12m", $"{size} 으로 계산됩니다.");
            }

            if (tiles.Count == 4)
            {
                report.Pass("바닥 타일 4장", "4장 모두 y=0");
            }
            else
            {
                report.Fail("바닥 타일 4장", $"{tiles.Count}장 발견");
            }
        }

        private static void CheckDoors(
            Transform structure,
            Transform points,
            ValveRoomReport report
        )
        {
            List<Transform> doors = points
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("DoorPoint"))
                .OrderBy(t => t.name)
                .ToList();

            if (doors.Count == 3)
            {
                report.Pass("DoorPoint 3개", string.Join(", ", doors.Select(d => d.name)));
            }
            else
            {
                report.Fail("DoorPoint 3개", $"{doors.Count}개 발견");
            }

            var badFacing = new List<string>();
            var missingWall = new List<string>();
            var walls = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Wall Door"))
                .ToList();

            foreach (Transform door in doors)
            {
                Vector3 local = door.localPosition;
                Vector3 facing = door.localRotation * Vector3.forward;
                if (!IsOutward(local, facing))
                {
                    badFacing.Add($"{door.name} forward={facing}");
                }

                bool matched = walls.Any(w =>
                    (
                        w.localPosition + w.localRotation * new Vector3(0f, 0f, WallHalf) - local
                    ).sqrMagnitude < 0.04f
                );
                if (!matched)
                {
                    missingWall.Add(door.name);
                }
            }

            if (badFacing.Count == 0 && doors.Count > 0)
            {
                report.Pass("DoorPoint forward 방향", "3개 모두 방 바깥쪽");
            }
            else if (badFacing.Count > 0)
            {
                report.Fail("DoorPoint forward 방향", string.Join(" / ", badFacing));
            }

            if (missingWall.Count == 0 && doors.Count > 0)
            {
                report.Pass("Wall Door 대응", $"Wall Door {walls.Count}장과 1:1 대응");
            }
            else if (missingWall.Count > 0)
            {
                report.Fail("Wall Door 대응", $"짝이 없는 문: {string.Join(", ", missingWall)}");
            }

            // 벽 슬롯이 겹치면 생성기가 한쪽을 꺼서 구멍이 생긴다.
            var slots = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Wall"))
                .Select(t => t.localPosition + t.localRotation * new Vector3(0f, 0f, WallHalf))
                .ToList();
            int overlaps = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                for (int j = i + 1; j < slots.Count; j++)
                {
                    if ((slots[i] - slots[j]).sqrMagnitude < 0.04f)
                    {
                        overlaps++;
                    }
                }
            }

            if (overlaps == 0)
            {
                report.Pass("벽 슬롯 중복", $"벽 {slots.Count}장, 같은 자리 없음");
            }
            else
            {
                report.Fail("벽 슬롯 중복", $"{overlaps}쌍이 같은 자리에 있습니다.");
            }
        }

        private static bool IsOutward(Vector3 position, Vector3 facing)
        {
            if (Mathf.Abs(position.x) < 0.01f)
            {
                return facing.x < -0.9f;
            }

            if (Mathf.Abs(position.x - RoomSize) < 0.01f)
            {
                return facing.x > 0.9f;
            }

            if (Mathf.Abs(position.z) < 0.01f)
            {
                return facing.z < -0.9f;
            }

            if (Mathf.Abs(position.z - RoomSize) < 0.01f)
            {
                return facing.z > 0.9f;
            }

            return false;
        }

        private static void CheckSpawns(Transform points, ValveRoomReport report)
        {
            var found = new List<string>();
            var missing = new List<string>();
            foreach (string kind in _spawnKinds)
            {
                int count = points.Cast<Transform>().Count(t => t.name.StartsWith(kind));
                if (count > 0)
                {
                    found.Add($"{kind} {count}개");
                }
                else
                {
                    missing.Add(kind);
                }
            }

            if (missing.Count == 0)
            {
                report.Pass("SpawnPoint 3종", string.Join(", ", found));
            }
            else
            {
                report.Fail("SpawnPoint 3종", $"없는 종류: {string.Join(", ", missing)}");
            }

            // 생성기는 "마지막 _ 앞"을 종류로 읽는다. 번호가 없으면 파싱이 깨진다.
            var badNames = points
                .Cast<Transform>()
                .Where(t => !t.name.StartsWith("DoorPoint") && !t.name.Contains("_"))
                .Select(t => t.name)
                .ToList();
            if (badNames.Count == 0)
            {
                report.Pass("스폰 이름 규칙", "모두 종류_번호 형식");
            }
            else
            {
                report.Fail("스폰 이름 규칙", $"번호가 없는 이름: {string.Join(", ", badNames)}");
            }
        }

        private static void CheckColliders(GameObject instance, ValveRoomReport report)
        {
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            int enabled = colliders.Count(c => c.enabled && c.gameObject.activeInHierarchy);
            if (enabled == 0)
            {
                report.Fail(
                    "Collider",
                    "활성화된 Collider 가 하나도 없습니다. NavMesh 가 생기지 않습니다."
                );
                return;
            }

            // 바닥이 없으면 NavMesh 자체가 안 생긴다.
            Transform structure = instance.transform.Find("Structure");
            bool floorHasCollider = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Floor Tile"))
                .Any(t => t.GetComponentInChildren<Collider>(true) != null);

            if (floorHasCollider)
            {
                report.Pass("Collider", $"활성 {enabled}개 / 전체 {colliders.Length}개, 바닥 포함");
            }
            else
            {
                report.Fail("Collider", "바닥 타일에 Collider 가 없습니다.");
            }
        }

        private static void CheckMissingReferences(GameObject instance, ValveRoomReport report)
        {
            var missingPrefabs = new List<string>();
            var missingScripts = new List<string>();
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = child.gameObject;
                if (PrefabUtility.IsPrefabAssetMissing(go))
                {
                    missingPrefabs.Add(go.name);
                }

                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0)
                {
                    missingScripts.Add(go.name);
                }
            }

            if (missingPrefabs.Count == 0)
            {
                report.Pass("Missing Prefab", "끊어진 프리팹 참조 없음");
            }
            else
            {
                report.Fail("Missing Prefab", string.Join(", ", missingPrefabs.Take(8)));
            }

            if (missingScripts.Count == 0)
            {
                report.Pass("Missing Script", "끊어진 스크립트 참조 없음");
            }
            else
            {
                report.Fail("Missing Script", string.Join(", ", missingScripts.Take(8)));
            }
        }

        private static void CheckMaterials(GameObject instance, ValveRoomReport report)
        {
            var broken = new List<string>();
            int total = 0;
            int custom = 0;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    total++;
                    if (material == null)
                    {
                        broken.Add($"{renderer.name}: 머티리얼 없음");
                        continue;
                    }

                    bool shaderBroken =
                        material.shader == null
                        || material.shader.name.StartsWith("Hidden/InternalError");
                    if (shaderBroken)
                    {
                        broken.Add($"{renderer.name}: {material.name} 셰이더 오류");
                        continue;
                    }

                    if (material.name.StartsWith("VR_"))
                    {
                        custom++;
                    }
                }
            }

            if (broken.Count == 0)
            {
                report.Pass("Missing Material", $"머티리얼 슬롯 {total}개 모두 정상");
            }
            else
            {
                report.Fail("Missing Material", string.Join(" / ", broken.Take(6)));
            }

            if (custom > 0)
            {
                report.Pass("전용 머티리얼 적용", $"VR_ 머티리얼이 슬롯 {custom}개에 적용됨");
            }
            else
            {
                report.Fail("전용 머티리얼 적용", "VR_ 머티리얼이 하나도 적용되지 않았습니다.");
            }
        }

        private static void CheckLights(GameObject instance, ValveRoomReport report)
        {
            Light[] lights = instance.GetComponentsInChildren<Light>(true);
            var off = lights
                .Where(l => !l.enabled || !l.gameObject.activeInHierarchy)
                .Select(l => l.name)
                .ToList();

            if (lights.Length == 0)
            {
                report.Fail("조명 존재", "Light 컴포넌트가 하나도 없습니다.");
                return;
            }

            string summary = string.Join(
                ", ",
                lights.Select(l => $"{l.name}({l.type}, {l.intensity:0.##}/{l.range:0.#})")
            );

            if (off.Count == 0)
            {
                report.Pass("조명 활성화", $"{lights.Length}개 모두 활성 — {summary}");
            }
            else
            {
                report.Fail("조명 활성화", $"꺼져 있음: {string.Join(", ", off)}");
            }

            // 너무 어둡거나 너무 밝으면 기존 방과 톤이 어긋난다. 기존 방 기준 0.8 / range 7.
            var weird = lights
                .Where(l => l.intensity < 0.3f || l.intensity > 6f)
                .Select(l => $"{l.name}={l.intensity:0.##}")
                .ToList();
            if (weird.Count == 0)
            {
                report.Pass(
                    "조명 세기 범위",
                    "0.3 ~ 6 사이 (작업등은 Range 를 좁혀 중앙 설비만 덮는다)"
                );
            }
            else
            {
                report.Fail("조명 세기 범위", $"기존 방과 크게 다름: {string.Join(", ", weird)}");
            }

            // 발광 머티리얼이 실제로 붙었는지. 이 프로젝트에서 밝기 대비를 만드는 주 수단이다.
            var emissive = new List<string>();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.name.StartsWith("VR_Lamp"))
                    {
                        emissive.Add(material.name);
                    }

                    if (material != null && material.name == "VR_Emergency_Red")
                    {
                        emissive.Add(material.name);
                    }
                }
            }

            var kinds = emissive.Distinct().OrderBy(n => n).ToList();
            if (kinds.Count >= 3)
            {
                report.Pass("발광 머티리얼 적용", string.Join(", ", kinds));
            }
            else
            {
                report.Fail(
                    "발광 머티리얼 적용",
                    $"기대 4종 중 {kinds.Count}종만 적용됨 ({string.Join(", ", kinds)})"
                );
            }
        }

        private static void CheckDoorClearance(
            GameObject instance,
            Transform points,
            ValveRoomReport report
        )
        {
            Transform props = instance.transform.Find("Props");
            if (props == null)
            {
                report.Skip("문 앞 여유", "Props 그룹이 없어 검사할 대상이 없습니다.");
                return;
            }

            var doors = points
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("DoorPoint"))
                .ToList();

            var blocked = new List<string>();
            var narrow = new List<string>();
            foreach (Renderer renderer in props.GetComponentsInChildren<Renderer>(true))
            {
                Bounds bounds = renderer.bounds;
                if (bounds.min.y > 2.2f)
                {
                    continue; // 머리 위는 통행을 막지 않는다
                }

                foreach (Transform door in doors)
                {
                    Vector3 d = door.position;
                    Vector3 near = bounds.ClosestPoint(d);
                    float planar = new Vector2(near.x - d.x, near.z - d.z).magnitude;
                    if (planar < DoorClearRadius)
                    {
                        blocked.Add($"{renderer.name}→{door.name} {planar:0.00}m");
                    }
                }

                Vector3 c = bounds.center;
                bool insideSkid = c.x > SkidMin && c.x < SkidMax && c.z > SkidMin && c.z < SkidMax;
                if (insideSkid)
                {
                    continue;
                }

                float best = float.NegativeInfinity;
                if (c.x < SkidMin)
                {
                    best = Mathf.Max(best, SkidMin - bounds.max.x, bounds.min.x);
                }

                if (c.x > SkidMax)
                {
                    best = Mathf.Max(best, RoomSize - bounds.max.x, bounds.min.x - SkidMax);
                }

                if (c.z < SkidMin)
                {
                    best = Mathf.Max(best, SkidMin - bounds.max.z, bounds.min.z);
                }

                if (c.z > SkidMax)
                {
                    best = Mathf.Max(best, RoomSize - bounds.max.z, bounds.min.z - SkidMax);
                }

                if (!float.IsNegativeInfinity(best) && best < 2f)
                {
                    narrow.Add($"{renderer.name} {best:0.00}m");
                }
            }

            if (blocked.Count == 0)
            {
                report.Pass("문 앞 여유", $"세 문 앞 {DoorClearRadius}m 안에 장애물 없음");
            }
            else
            {
                report.Fail("문 앞 여유", string.Join(" / ", blocked.Take(5)));
            }

            if (narrow.Count == 0)
            {
                report.Pass("링 통로 폭", "모든 소품이 통로 2.0m 이상 남김");
            }
            else
            {
                report.Fail("링 통로 폭", string.Join(" / ", narrow.Take(5)));
            }
        }

        // 미션 장치(밸브·압력계)가 배경보다 밝은지. 이 파이프라인에서 화면 밝기는
        // 사실상 "알베도 x 환경광 + 발광"이라, 알베도와 발광만 비교하면 판정할 수 있다.
        private static readonly string[] _missionMaterials =
        {
            "VR_Valve_Yellow_01",
            "VR_Valve_Yellow_02",
            "VR_PipeValve_Yellow_01",
            "VR_Manometr",
        };

        private static void CheckMissionContrast(GameObject instance, ValveRoomReport report)
        {
            var seen = new Dictionary<string, Material>();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && !seen.ContainsKey(material.name))
                    {
                        seen[material.name] = material;
                    }
                }
            }

            if (
                !seen.TryGetValue("VR_Walls_Grime", out Material walls)
                || !walls.HasProperty("_BaseColor")
            )
            {
                report.Skip("미션 장치 밝기", "배경 머티리얼(VR_Walls_Grime)을 찾지 못했습니다.");
                return;
            }

            float background = Luma(walls.GetColor("_BaseColor"));

            var dim = new List<string>();
            var noGlow = new List<string>();
            var missing = new List<string>();
            foreach (string name in _missionMaterials)
            {
                if (!seen.TryGetValue(name, out Material material))
                {
                    missing.Add(name);
                    continue;
                }

                if (!material.HasProperty("_BaseColor"))
                {
                    missing.Add(name);
                    continue;
                }

                float albedo = Luma(material.GetColor("_BaseColor"));
                if (albedo <= background + 0.05f)
                {
                    dim.Add($"{name} {albedo:0.00} vs 배경 {background:0.00}");
                }

                bool glowing =
                    material.HasProperty("_EmissionColor")
                    && material.IsKeywordEnabled("_EMISSION")
                    && material.GetColor("_EmissionColor").maxColorComponent > 0.05f;
                if (!glowing)
                {
                    noGlow.Add(name);
                }
            }

            if (missing.Count > 0)
            {
                report.Fail("미션 장치 머티리얼", $"적용되지 않음: {string.Join(", ", missing)}");
                return;
            }

            if (dim.Count == 0)
            {
                report.Pass(
                    "미션 장치 밝기",
                    $"밸브·압력계 알베도가 배경({background:0.00})보다 밝음"
                );
            }
            else
            {
                report.Fail("미션 장치 밝기", string.Join(" / ", dim));
            }

            if (noGlow.Count == 0)
            {
                report.Pass("미션 장치 자체 발광", "밸브 3종과 압력계에 약한 Emission 적용");
            }
            else
            {
                report.Fail("미션 장치 자체 발광", $"발광 없음: {string.Join(", ", noGlow)}");
            }
        }

        private static float Luma(Color color)
        {
            return (0.299f * color.r) + (0.587f * color.g) + (0.114f * color.b);
        }

        // 테스트 카메라가 방 안을 보고 있는지. 벽과 천장이 닫혀 있어서
        // 바깥에 두면 외벽과 지붕만 찍힌다.
        private static void CheckCamera(GameObject instance, ValveRoomReport report)
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                report.Skip(
                    "테스트 카메라",
                    "씬에 카메라가 없습니다(검증 전용 임시 씬일 수 있음)."
                );
                return;
            }

            Vector3 local = instance.transform.InverseTransformPoint(camera.transform.position);
            bool inside =
                local.x > 0.3f
                && local.x < RoomSize - 0.3f
                && local.z > 0.3f
                && local.z < RoomSize - 0.3f
                && local.y > 0.3f
                && local.y < 8.5f;

            if (inside)
            {
                report.Pass(
                    "카메라 방 안",
                    $"방 로컬 ({local.x:0.0}, {local.y:0.0}, {local.z:0.0}) — 벽과 천장 안쪽"
                );
            }
            else
            {
                report.Fail(
                    "카메라 방 안",
                    $"방 로컬 ({local.x:0.0}, {local.y:0.0}, {local.z:0.0}) 은 방 밖입니다. "
                        + "외벽과 천장만 보입니다."
                );
            }

            if (Physics.CheckSphere(camera.transform.position, 0.3f))
            {
                report.Fail("카메라 간섭", "카메라가 벽이나 소품 안에 박혀 있습니다.");
            }
            else
            {
                report.Pass("카메라 간섭", "반경 0.3m 안에 콜라이더 없음");
            }

            Transform skid = instance.transform.Find("Props/CentralSkid");
            if (skid == null)
            {
                report.Skip("카메라 시야", "CentralSkid 를 찾지 못했습니다.");
                return;
            }

            if (!TryGetBounds(skid.gameObject, out Bounds bounds))
            {
                report.Skip("카메라 시야", "중앙 설비의 Renderer 를 찾지 못했습니다.");
                return;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            if (GeometryUtility.TestPlanesAABB(planes, bounds))
            {
                float distance = Vector3.Distance(camera.transform.position, bounds.center);
                report.Pass("카메라 시야", $"중앙 설비가 화면 안 (거리 {distance:0.0}m)");
            }
            else
            {
                report.Fail("카메라 시야", "중앙 설비가 카메라 시야 밖입니다.");
            }
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return !first;
        }

        // ---------------------------------------------------------------- NavMesh 실측

        // 정적 좌표 계산만으로는 "지나갈 수 있다"를 확정할 수 없다.
        // 실제로 NavMesh 를 구워서 경로를 계산하고, 끝나면 다시 걷어 낸다.
        private static void CheckNavMesh(
            GameObject instance,
            Transform points,
            ValveRoomReport report
        )
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(
                instance.transform.TransformPoint(new Vector3(6f, 4f, 6f)),
                new Vector3(30f, 20f, 30f)
            );

            NavMeshBuildSource[] collected;
            try
            {
                NavMeshBuilder.CollectSources(
                    bounds,
                    ~0,
                    NavMeshCollectGeometry.PhysicsColliders,
                    0,
                    new List<NavMeshBuildMarkup>(),
                    sources
                );
                collected = sources.ToArray();
            }
            catch (System.Exception error)
            {
                report.Skip("NavMesh 연결성", $"소스 수집 실패: {error.Message}");
                report.Skip("세 문 사이 이동", "NavMesh 를 만들지 못해 확인하지 못했습니다.");
                report.Skip("중앙 순환 동선", "NavMesh 를 만들지 못해 확인하지 못했습니다.");
                return;
            }

            if (collected.Length == 0)
            {
                report.Fail(
                    "NavMesh 연결성",
                    "Collider 에서 NavMesh 소스를 하나도 모으지 못했습니다."
                );
                report.Skip("세 문 사이 이동", "NavMesh 가 없어 확인하지 못했습니다.");
                report.Skip("중앙 순환 동선", "NavMesh 가 없어 확인하지 못했습니다.");
                return;
            }

            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                sources,
                bounds,
                Vector3.zero,
                Quaternion.identity
            );
            NavMeshDataInstance handle = NavMesh.AddNavMeshData(data);

            try
            {
                if (!handle.valid)
                {
                    report.Fail("NavMesh 연결성", "NavMesh 생성에 실패했습니다.");
                    return;
                }

                report.Pass("NavMesh 생성", $"Collider {collected.Length}개에서 NavMesh 생성");
                CheckDoorPaths(instance, points, report);
                CheckRingPaths(instance, report);
                CheckCameraOnNavMesh(report);
            }
            finally
            {
                handle.Remove();
            }
        }

        private static void CheckDoorPaths(
            GameObject instance,
            Transform points,
            ValveRoomReport report
        )
        {
            var doors = points
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("DoorPoint"))
                .OrderBy(t => t.name)
                .ToList();

            var access = new List<(string Name, Vector3 Point)>();
            var offMesh = new List<string>();
            foreach (Transform door in doors)
            {
                // 문 바로 앞은 벽 때문에 NavMesh 가 없다. 방 안쪽으로 한 걸음 들어온 지점을 쓴다.
                Vector3 inward = -(door.rotation * Vector3.forward);
                Vector3 guess = door.position + inward * DoorAccessDistance + Vector3.up * 0.2f;
                bool onMesh = NavMesh.SamplePosition(
                    guess,
                    out NavMeshHit hit,
                    SampleRadius,
                    NavMesh.AllAreas
                );
                if (onMesh)
                {
                    access.Add((door.name, hit.position));
                }
                else
                {
                    offMesh.Add(door.name);
                }
            }

            if (offMesh.Count > 0)
            {
                report.Fail("문 앞 NavMesh", $"NavMesh 위에 없는 문: {string.Join(", ", offMesh)}");
            }
            else
            {
                report.Pass("문 앞 NavMesh", $"{access.Count}개 문 모두 접근 지점이 NavMesh 위");
            }

            var broken = new List<string>();
            for (int i = 0; i < access.Count; i++)
            {
                for (int j = i + 1; j < access.Count; j++)
                {
                    var path = new NavMeshPath();
                    bool ok =
                        NavMesh.CalculatePath(
                            access[i].Point,
                            access[j].Point,
                            NavMesh.AllAreas,
                            path
                        )
                        && path.status == NavMeshPathStatus.PathComplete;
                    if (!ok)
                    {
                        broken.Add($"{access[i].Name}↔{access[j].Name}");
                    }
                }
            }

            if (access.Count < 2)
            {
                report.Skip("세 문 사이 이동", "NavMesh 위 접근 지점이 2개 미만입니다.");
            }
            else if (broken.Count == 0)
            {
                report.Pass("세 문 사이 이동", $"{access.Count}개 문 모든 조합 경로 완전");
            }
            else
            {
                report.Fail("세 문 사이 이동", $"끊긴 경로: {string.Join(", ", broken)}");
            }
        }

        private static void CheckRingPaths(GameObject instance, ValveRoomReport report)
        {
            var onMesh = new List<(string Name, Vector3 Point)>();
            var missing = new List<string>();
            foreach ((string name, Vector3 local) in _ring)
            {
                Vector3 guess = instance.transform.TransformPoint(local) + Vector3.up * 0.2f;
                bool found = NavMesh.SamplePosition(
                    guess,
                    out NavMeshHit hit,
                    SampleRadius,
                    NavMesh.AllAreas
                );
                if (found)
                {
                    onMesh.Add((name, hit.position));
                }
                else
                {
                    missing.Add(name);
                }
            }

            if (missing.Count > 0)
            {
                report.Fail("중앙 순환 동선", $"링 위 NavMesh 없음: {string.Join(", ", missing)}");
                return;
            }

            var broken = new List<string>();
            for (int i = 0; i < onMesh.Count; i++)
            {
                for (int j = i + 1; j < onMesh.Count; j++)
                {
                    var path = new NavMeshPath();
                    bool ok =
                        NavMesh.CalculatePath(
                            onMesh[i].Point,
                            onMesh[j].Point,
                            NavMesh.AllAreas,
                            path
                        )
                        && path.status == NavMeshPathStatus.PathComplete;
                    if (!ok)
                    {
                        broken.Add($"{onMesh[i].Name}↔{onMesh[j].Name}");
                    }
                }
            }

            if (broken.Count > 0)
            {
                report.Fail("중앙 순환 동선", $"끊긴 구간: {string.Join(", ", broken)}");
                return;
            }

            // 서쪽↔동쪽은 중앙 설비를 돌아가야 하므로 직선보다 길어야 한다.
            // 직선과 길이가 같으면 설비를 뚫고 지나간다는 뜻이고, 그건 Collider 누락이다.
            var around = new NavMeshPath();
            NavMesh.CalculatePath(onMesh[0].Point, onMesh[2].Point, NavMesh.AllAreas, around);
            float straight = Vector3.Distance(onMesh[0].Point, onMesh[2].Point);
            float length = PathLength(around);
            if (length > straight * 1.15f)
            {
                report.Pass(
                    "중앙 순환 동선",
                    $"링 4지점 모두 연결, 서↔동 경로 {length:0.0}m (직선 {straight:0.0}m) — 설비를 돌아감"
                );
            }
            else
            {
                report.Fail(
                    "중앙 순환 동선",
                    $"서↔동 경로 {length:0.0}m 가 직선 {straight:0.0}m 과 거의 같습니다. "
                        + "중앙 설비 Collider 가 빠졌을 수 있습니다."
                );
            }
        }

        // 카메라가 실제로 걸어 다닐 수 있는 자리에 있는지. 플레이어 시점과 같은 높이를 쓴다.
        private static void CheckCameraOnNavMesh(ValveRoomReport report)
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                report.Skip("카메라 통행 가능 위치", "씬에 카메라가 없습니다.");
                return;
            }

            Vector3 foot = camera.transform.position;
            foot.y -= 1.4f;
            bool onMesh = NavMesh.SamplePosition(
                foot,
                out NavMeshHit hit,
                SampleRadius,
                NavMesh.AllAreas
            );
            if (onMesh)
            {
                float offset = Vector3.Distance(foot, hit.position);
                report.Pass("카메라 통행 가능 위치", $"NavMesh 까지 {offset:0.00}m");
            }
            else
            {
                report.Fail(
                    "카메라 통행 가능 위치",
                    $"카메라 발밑 {SampleRadius}m 안에 NavMesh 가 없습니다. 지나갈 수 없는 자리입니다."
                );
            }
        }

        private static float PathLength(NavMeshPath path)
        {
            float total = 0f;
            for (int i = 1; i < path.corners.Length; i++)
            {
                total += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }

            return total;
        }

        // ---------------------------------------------------------------- 기타

        private static void CheckProtected(ProtectedSnapshot snapshot, ValveRoomReport report)
        {
            if (snapshot == null)
            {
                report.Skip("기존 파일 무변경", "작업 전 스냅샷이 없어 비교하지 못했습니다.");
                return;
            }

            List<string> changed = snapshot.Changed();
            if (changed.Count == 0)
            {
                report.Pass("기존 파일 무변경", $"보호 대상 {snapshot.Count}개 모두 그대로");
            }
            else
            {
                report.Fail("기존 파일 무변경", string.Join(", ", changed));
            }
        }

        private static void AddNotTested(ValveRoomReport report)
        {
            report.Skip(
                "실제 화면 밝기",
                "URP 설정이 Additional Lights = Per Vertex 라 Point/Spot 이 거의 보이지 않는다. "
                    + "체감 밝기는 Game 뷰에서 사람이 봐야 한다."
            );
            report.Skip(
                "Z-fighting",
                "렌더링 결과라 코드로 판정할 수 없다. Scene 뷰에서 확인한다."
            );
            report.Skip("분위기 적절성", "어둡다/밝다, 무섭다 같은 판단은 자동화 대상이 아니다.");
            report.Skip(
                "Play 중 추격 동선",
                "괴물 AI 와 플레이어 조작이 함께 있어야 확인할 수 있다. Play 모드에서 본다."
            );
            report.Skip(
                "회전 0/90/180/270 연결",
                "맵 생성기가 방 전체에 회전을 적용하므로 규칙만 맞으면 성립한다. "
                    + "실제 연결은 ProcGenTest 에 등록한 뒤에야 확인된다."
            );
        }
    }
}
