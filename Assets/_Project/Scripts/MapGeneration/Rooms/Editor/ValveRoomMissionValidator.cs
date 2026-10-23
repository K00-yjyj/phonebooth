using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // ValveRoom_Mission(18 x 12m) 전용 검증.
    //
    // 보고서 틀(ValveRoomReport)과 보호 파일 스냅샷(ProtectedSnapshot)은
    // ValveRoomValidator.cs 의 것을 그대로 쓴다. 그 파일은 읽기만 하고 고치지 않는다.
    // 방 크기와 링 좌표가 다르므로 검사 본체는 따로 둔다.
    internal static class ValveRoomMissionValidator
    {
        private const float Tile = 6f;
        private const float WallHalf = 3f;
        private const float RoomWidth = 18f;
        private const float RoomDepth = 12f;
        private const float SkidMinX = 6f;
        private const float SkidMaxX = 12f;
        private const float SkidMinZ = 4f;
        private const float SkidMaxZ = 8f;
        private const float DoorClearRadius = 1.6f;
        private const float DoorAccessDistance = 1.2f;
        private const float SampleRadius = 1.5f;

        // 배관 끝점 판정. 관 반지름이 0.175 라 그보다 조금 큰 값을 쓴다.
        private const float PipeEndTolerance = 0.18f;
        private const float RoomEdgeTolerance = 0.02f;

        // SciFi 키트 벽은 두께 0.30, 피벗 평면이 그 가운데다. 방 안쪽 면은 0.15 안쪽.
        private const float WallInnerInset = 0.15f;
        private const float PlateTolerance = 0.03f;

        // 관 입구 덮임 판정. 닿기만 한 것이 아니라 실제로 가려져야 하므로 아주 작게 둔다.
        private const float MouthTolerance = 0.02f;

        // 천장 타일 아랫면. 여기보다 위로 올라간 관은 천장을 뚫고 들어간 것으로 본다.
        private const float CeilingUnderY = 8.8f;

        // 입구는 점이 아니라 원판이다. 중심만 보면 테두리가 드러난 것을 놓친다.
        //
        // 반지름은 관 바깥(0.175)이 아니라 속구멍 쪽(0.12)을 쓴다.
        // 까맣게 보이는 것은 관의 '속'이지 바깥 테두리가 아니다. 바깥에 맞추면
        // 관보다 굵은 이음쇠를 끼운 자리마다 테두리가 드러났다고 잘못 잡는다.
        private const int MouthSamples = 8;
        private const float MouthRadius = 0.12f;

        private static readonly string[] _spawnKinds =
        {
            "MissionSpawnPoint",
            "ItemSpawnPoint",
            "MonsterSpawnPoint",
        };

        // 중앙 설비를 돌아갈 수 있는지 보는 링 위 네 지점.
        private static readonly (string Name, Vector3 Point)[] _ring =
        {
            ("서쪽", new Vector3(3f, 0f, 6f)),
            ("북쪽", new Vector3(9f, 0f, 10f)),
            ("동쪽", new Vector3(15f, 0f, 6f)),
            ("남쪽", new Vector3(9f, 0f, 2f)),
        };

        private static readonly string[] _missionMaterials =
        {
            "VRM_Valve_Yellow_01",
            "VRM_Valve_Yellow_02",
            "VRM_PipeValve_Yellow_01",
            "VRM_Manometr",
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
                report.Fail("인스턴스", "검사할 ValveRoom_Mission 오브젝트를 찾지 못했습니다.");
                return report;
            }

            Transform structure = instance.transform.Find("Structure");
            Transform points = instance.transform.Find("Points");
            Transform interactions = instance.transform.Find("Interactions");
            if (structure == null || points == null)
            {
                report.Fail("계층 구조", "루트 아래 Structure / Points 가 없습니다.");
                return report;
            }

            report.Pass("계층 구조", "Structure / Props / Lights / Points / Interactions");

            CheckSize(structure, report);
            CheckDoors(structure, points, report);
            CheckRotation(points, report);
            CheckSpawns(points, report);
            CheckMissionRig(instance, interactions, report);
            CheckColliders(instance, report);
            CheckMissingReferences(instance, report);
            CheckMaterials(instance, report);
            CheckMissionContrast(instance, report);
            CheckLights(instance, report);
            CheckDoorClearance(instance, points, report);
            CheckCamera(instance, report);
            CheckNavMesh(instance, points, report);
            CheckProtected(snapshot, report);
            AddNotTested(report);
            return report;
        }

        // ---------------------------------------------------------------- 구조

        private static void CheckSize(Transform structure, ValveRoomReport report)
        {
            List<Transform> tiles = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Floor Tile") && Mathf.Abs(t.localPosition.y) < 0.01f)
                .ToList();

            if (tiles.Count == 0)
            {
                report.Fail("방 크기 18x12m", "y=0 바닥 타일이 없습니다.");
                return;
            }

            int width = Mathf.RoundToInt(tiles.Max(t => t.localPosition.x) / Tile) + 1;
            int depth = Mathf.RoundToInt(tiles.Max(t => t.localPosition.z) / Tile) + 1;
            string size = $"{width}x{depth}칸 = {width * Tile}x{depth * Tile}m";
            if (width == 3 && depth == 2)
            {
                report.Pass("방 크기 18x12m", $"LoadTemplates 공식으로 {size}");
            }
            else
            {
                report.Fail("방 크기 18x12m", $"{size} 으로 계산됩니다.");
            }

            if (tiles.Count == 6)
            {
                report.Pass("격자 3x2칸", "바닥 타일 6장 모두 y=0");
            }
            else
            {
                report.Fail("격자 3x2칸", $"바닥 타일 {tiles.Count}장 (6장이어야 함)");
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
                report.Pass("문 3개", string.Join(", ", doors.Select(d => d.name)));
            }
            else
            {
                report.Fail("문 3개", $"{doors.Count}개 발견");
            }

            var walls = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Wall Door"))
                .ToList();
            var badFacing = new List<string>();
            var missingWall = new List<string>();
            var sameWall = new Dictionary<string, int>();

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

                string side = WallSide(local);
                sameWall[side] = sameWall.TryGetValue(side, out int n) ? n + 1 : 1;
            }

            if (badFacing.Count == 0 && doors.Count > 0)
            {
                report.Pass("문 forward 방향", "전부 방 바깥쪽");
            }
            else if (badFacing.Count > 0)
            {
                report.Fail("문 forward 방향", string.Join(" / ", badFacing));
            }

            if (missingWall.Count == 0 && doors.Count > 0)
            {
                report.Pass("Wall Door 대응", $"Wall Door {walls.Count}장과 1:1 대응");
            }
            else if (missingWall.Count > 0)
            {
                report.Fail("Wall Door 대응", $"짝 없는 문: {string.Join(", ", missingWall)}");
            }

            if (sameWall.Count == doors.Count && doors.Count > 0)
            {
                report.Pass("문이 서로 다른 벽", string.Join(", ", sameWall.Keys));
            }
            else
            {
                report.Fail(
                    "문이 서로 다른 벽",
                    $"같은 벽에 몰림: {string.Join(", ", sameWall.Keys)}"
                );
            }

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

            // 경계 4면은 동서 2칸씩, 남북 3칸씩 = 10칸이 빠짐없이 막혀야 한다.
            int expected = 10;
            if (slots.Count == expected && overlaps == 0)
            {
                report.Pass("경계 벽 10장", "동서 2칸 x 2면 + 남북 3칸 x 2면, 중복 없음");
            }
            else
            {
                report.Fail(
                    "경계 벽 10장",
                    $"벽 {slots.Count}장(기대 {expected}), 같은 자리 {overlaps}쌍"
                );
            }
        }

        // 생성기는 방 전체에 yaw 0/90/180/270 을 곱한다. DoorPoint 가
        // "한 축은 6의 배수, 다른 축은 6의 배수 + 3" 위에 있으면 네 회전 모두 격자에 맞는다.
        private static void CheckRotation(Transform points, ValveRoomReport report)
        {
            var bad = new List<string>();
            foreach (Transform door in points.Cast<Transform>())
            {
                if (!door.name.StartsWith("DoorPoint"))
                {
                    continue;
                }

                Vector3 p = door.localPosition;
                bool xOnGrid = Mathf.Abs(Mathf.Repeat(p.x, Tile)) < 0.01f;
                bool zOnGrid = Mathf.Abs(Mathf.Repeat(p.z, Tile)) < 0.01f;
                bool xMid = Mathf.Abs(Mathf.Repeat(p.x, Tile) - WallHalf) < 0.01f;
                bool zMid = Mathf.Abs(Mathf.Repeat(p.z, Tile) - WallHalf) < 0.01f;
                bool ok = (xOnGrid && zMid) || (zOnGrid && xMid);
                if (!ok)
                {
                    bad.Add($"{door.name} ({p.x}, {p.z})");
                }
            }

            if (bad.Count == 0)
            {
                report.Pass(
                    "90도 회전 호환",
                    "모든 DoorPoint 가 6m 벽 정중앙 — 0/90/180/270 모두 격자에 맞음"
                );
            }
            else
            {
                report.Fail("90도 회전 호환", string.Join(" / ", bad));
            }
        }

        private static string WallSide(Vector3 local)
        {
            if (Mathf.Abs(local.x) < 0.01f)
            {
                return "서";
            }

            if (Mathf.Abs(local.x - RoomWidth) < 0.01f)
            {
                return "동";
            }

            if (Mathf.Abs(local.z) < 0.01f)
            {
                return "남";
            }

            return "북";
        }

        private static bool IsOutward(Vector3 position, Vector3 facing)
        {
            if (Mathf.Abs(position.x) < 0.01f)
            {
                return facing.x < -0.9f;
            }

            if (Mathf.Abs(position.x - RoomWidth) < 0.01f)
            {
                return facing.x > 0.9f;
            }

            if (Mathf.Abs(position.z) < 0.01f)
            {
                return facing.z < -0.9f;
            }

            if (Mathf.Abs(position.z - RoomDepth) < 0.01f)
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
                report.Fail("스폰 이름 규칙", string.Join(", ", badNames));
            }
        }

        // ---------------------------------------------------------------- 미션 설비

        private static void CheckMissionRig(
            GameObject instance,
            Transform interactions,
            ValveRoomReport report
        )
        {
            Transform skid = instance.transform.Find("Props/MissionSkid");
            if (skid == null)
            {
                report.Fail("중앙 미션 설비", "Props/MissionSkid 가 없습니다.");
                return;
            }

            var names = skid.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();

            // "접두사 + 숫자" 만 센다. StartsWith 만 쓰면 지선(ValveBranch_01_01)이나
            // 스템(PressureGauge_01_Stem_01) 같은 부속까지 장치로 세어 버린다.
            var wheelNames = names.Where(n => IsNumbered(n, "ValveWheel_")).Distinct().ToList();
            var gaugeNames = names.Where(n => IsNumbered(n, "PressureGauge_")).Distinct().ToList();
            int wheels = wheelNames.Count;
            int gauges = gaugeNames.Count;
            int pipes = names.Count(n => n.StartsWith("Pipe_"));

            if (wheels >= 2 && wheels <= 3)
            {
                report.Pass(
                    "밸브 휠 개수",
                    $"{wheels}개 (요구 2~3개) — {string.Join(", ", wheelNames)}"
                );
            }
            else
            {
                report.Fail(
                    "밸브 휠 개수",
                    $"{wheels}개 — 2~3개여야 합니다. ({string.Join(", ", wheelNames)})"
                );
            }

            if (gauges >= 1 && gauges <= 2)
            {
                report.Pass(
                    "압력계 개수",
                    $"{gauges}개 (요구 1~2개) — {string.Join(", ", gaugeNames)}"
                );
            }
            else
            {
                report.Fail(
                    "압력계 개수",
                    $"{gauges}개 — 1~2개여야 합니다. ({string.Join(", ", gaugeNames)})"
                );
            }

            if (pipes > 0)
            {
                report.Pass("배관 구성", $"파이프 조각 {pipes}개로 밸브와 연결");
            }
            else
            {
                report.Fail("배관 구성", "파이프 조각이 없습니다.");
            }

            // 설비가 지정한 사각형 안에 있어야 링 통로가 보장된다.
            if (TryGetBounds(skid.gameObject, out Bounds bounds))
            {
                Vector3 min = instance.transform.InverseTransformPoint(bounds.min);
                Vector3 max = instance.transform.InverseTransformPoint(bounds.max);
                bool groundInside =
                    min.x > SkidMinX - 0.6f
                    && max.x < SkidMaxX + 0.6f
                    && min.z > SkidMinZ - 0.6f
                    && max.z < SkidMaxZ + 0.6f;

                // 벽 연결관은 일부러 밖으로 나가므로, 지면 높이 조각만 본다.
                var low = skid.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.bounds.min.y < 2.2f)
                    .ToList();
                bool lowInside = true;
                foreach (Renderer renderer in low)
                {
                    Vector3 c = instance.transform.InverseTransformPoint(renderer.bounds.center);
                    if (
                        c.x < SkidMinX - 0.7f
                        || c.x > SkidMaxX + 0.7f
                        || c.z < SkidMinZ - 0.7f
                        || c.z > SkidMaxZ + 0.7f
                    )
                    {
                        lowInside = false;
                        break;
                    }
                }

                if (lowInside)
                {
                    report.Pass(
                        "설비 점유 범위",
                        $"지면 높이 조각이 x {SkidMinX}~{SkidMaxX}, z {SkidMinZ}~{SkidMaxZ} 안"
                    );
                }
                else
                {
                    report.Fail("설비 점유 범위", "지면 높이 설비가 링 통로를 침범합니다.");
                }

                if (!groundInside)
                {
                    report.Pass("벽 연결관", "일부 배관이 설비 밖 벽까지 뻗어 있음(의도)");
                }
            }
            else
            {
                report.Skip("설비 점유 범위", "MissionSkid 의 Renderer 를 찾지 못했습니다.");
            }

            if (interactions == null)
            {
                report.Fail("상호작용 지점", "Interactions 그룹이 없습니다.");
                return;
            }

            var anchors = interactions.Cast<Transform>().Select(t => t.name).ToList();
            var missing = new List<string>();
            foreach (string name in wheelNames)
            {
                if (!anchors.Contains($"{name}_Interact"))
                {
                    missing.Add($"{name}_Interact");
                }
            }

            foreach (string name in gaugeNames)
            {
                if (!anchors.Contains($"{name}_Read"))
                {
                    missing.Add($"{name}_Read");
                }
            }

            if (missing.Count == 0 && anchors.Count > 0)
            {
                report.Pass("상호작용 지점", $"{anchors.Count}개 — {string.Join(", ", anchors)}");
            }
            else
            {
                report.Fail("상호작용 지점", $"없는 지점: {string.Join(", ", missing)}");
            }

            CheckPipeConnection(skid, report);
            CheckPipeEndpoints(skid, report);
            CheckPipeBounds(skid, report);
            CheckWallPenetrations(skid, report);
            CheckOpenPipeMouths(skid, report);
            CheckDeviceVisibility(instance, wheelNames, gaugeNames, report);
        }

        // 미션 장치 5개(밸브 휠 3 + 압력계 2)가 테스트 카메라 화면 안에 들어오는지.
        // 플레이어 시점에서 장치를 구분할 수 있어야 미션 방으로 쓸 수 있다.
        private static void CheckDeviceVisibility(
            GameObject instance,
            List<string> wheelNames,
            List<string> gaugeNames,
            ValveRoomReport report
        )
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                report.Skip("장치 시인성", "씬에 카메라가 없습니다(검증 전용 임시 씬).");
                return;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            var outside = new List<string>();
            var targets = new List<string>(wheelNames);
            targets.AddRange(gaugeNames);

            foreach (string name in targets)
            {
                Transform device = FindByName(instance.transform, name);
                if (device == null)
                {
                    outside.Add($"{name}(없음)");
                    continue;
                }

                var renderers = device.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    continue;
                }

                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                if (!GeometryUtility.TestPlanesAABB(planes, bounds))
                {
                    outside.Add(name);
                }
            }

            if (outside.Count == 0)
            {
                report.Pass("장치 시인성", $"밸브 휠·압력계 {targets.Count}개 모두 카메라 화면 안");
            }
            else
            {
                report.Fail("장치 시인성", $"화면 밖: {string.Join(", ", outside)}");
            }
        }

        private static Transform FindByName(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        // "ValveWheel_01" 은 참, "ValveWheel_01_Branch_01" 은 거짓.
        private static bool IsNumbered(string name, string prefix)
        {
            if (!name.StartsWith(prefix) || name.Length == prefix.Length)
            {
                return false;
            }

            for (int i = prefix.Length; i < name.Length; i++)
            {
                if (!char.IsDigit(name[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // 밸브 휠과 압력계가 배관에 실제로 닿아 있는지. 지선이 짧거나 좌표가 어긋나면
        // 공중에 뜬 것처럼 보인다. 바운즈가 닿거나 아주 가까우면 이어진 것으로 본다.
        // 배관 끝점이 다른 조각이나 벽에 닿는지 본다.
        //
        // 아래 CheckPipeConnection 은 밸브·압력계가 배관에 닿는지만 본다.
        // 그래서 배관끼리 끊긴 자리는 잡지 못했다. 여기서는 직선관의 양 끝을 직접 구해
        // 그 점이 다른 조각의 바운즈 안이거나 벽면인지 하나씩 따진다.
        private static void CheckPipeEndpoints(Transform skid, ValveRoomReport report)
        {
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces = CollectPieces(skid);
            if (pieces.Count == 0)
            {
                report.Skip("배관 끝점", "MissionSkid 아래에서 Renderer 를 찾지 못했습니다.");
                return;
            }

            var open = new List<string>();
            int checkedTips = 0;
            foreach ((string name, Bounds bounds, Vector3 axis) in pieces)
            {
                if (!IsStraightPipe(name))
                {
                    continue;
                }

                foreach (Vector3 tip in EndPoints(bounds, axis))
                {
                    checkedTips++;
                    if (TouchesWall(tip) || TouchesOther(tip, name, pieces))
                    {
                        continue;
                    }

                    open.Add($"{name} ({tip.x:0.00}, {tip.y:0.00}, {tip.z:0.00})");
                }
            }

            if (open.Count == 0)
            {
                report.Pass(
                    "배관 끝점",
                    $"직선관 끝점 {checkedTips}개가 모두 조각 또는 벽에 맞닿음"
                );
                return;
            }

            report.Fail(
                "배관 끝점",
                $"열린 끝단 {open.Count}곳: {string.Join(", ", open.Take(8))}"
            );
        }

        // 배관이 방 밖으로 삐져나가지 않는지 본다.
        // 벽을 뚫고 나가면 문이 연결됐을 때 옆 방에서 그대로 보인다.
        private static void CheckPipeBounds(Transform skid, ValveRoomReport report)
        {
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces = CollectPieces(skid);
            if (pieces.Count == 0)
            {
                report.Skip("배관 방 범위", "MissionSkid 아래에서 Renderer 를 찾지 못했습니다.");
                return;
            }

            var outside = new List<string>();
            foreach ((string name, Bounds bounds, Vector3 axis) in pieces)
            {
                bool over =
                    bounds.min.x < -RoomEdgeTolerance
                    || bounds.max.x > RoomWidth + RoomEdgeTolerance
                    || bounds.min.z < -RoomEdgeTolerance
                    || bounds.max.z > RoomDepth + RoomEdgeTolerance;
                if (over)
                {
                    outside.Add($"{name} {bounds.min:0.00}~{bounds.max:0.00}");
                }
            }

            if (outside.Count == 0)
            {
                report.Pass("배관 방 범위", $"조각 {pieces.Count}개가 모두 18x12m 안");
                return;
            }

            report.Fail("배관 방 범위", $"방 밖으로 나감: {string.Join(", ", outside.Take(6))}");
        }

        // 드러난 관 입구가 없는지 본다.
        //
        // 예전에는 끝점을 중심점 하나로만 봤다. 입구는 지름 0.35 의 원판이라
        // 중심이 다른 조각에 걸쳐 있어도 테두리가 드러나면 까만 구멍으로 보인다.
        // 실제로 엘보 방향이 틀어져 입구가 뚫려 있었는데 검증은 계속 통과했다.
        //
        // 그래서 입구마다 중심 1점 + 테두리 8점을 찍어, 한 점이라도 드러나면 실패로 본다.
        // 벽 슬래브나 천장 슬래브 안으로 들어간 점은 가려진 것으로 센다.
        private static void CheckOpenPipeMouths(Transform skid, ValveRoomReport report)
        {
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces = CollectPieces(skid);
            if (pieces.Count == 0)
            {
                report.Skip("드러난 관 입구", "MissionSkid 아래에서 Renderer 를 찾지 못했습니다.");
                return;
            }

            var open = new List<string>();
            int looked = 0;
            foreach ((string name, Bounds bounds, Vector3 axis) in pieces)
            {
                if (!IsStraightPipe(name))
                {
                    continue;
                }

                float half = Vector3.Scale(bounds.extents, axis).magnitude;
                for (int side = -1; side <= 1; side += 2)
                {
                    looked++;
                    Vector3 mouth = bounds.center + (axis * half * side);
                    if (RimCovered(mouth, axis, name, pieces))
                    {
                        continue;
                    }

                    open.Add($"{name} ({mouth.x:0.00}, {mouth.y:0.00}, {mouth.z:0.00})");
                }
            }

            if (open.Count == 0)
            {
                report.Pass("드러난 관 입구", $"관 입구 {looked}개가 모두 가려짐");
                return;
            }

            report.Fail("드러난 관 입구", $"{open.Count}곳: {string.Join(", ", open.Take(8))}");
        }

        // 입구 원판 위 9점이 모두 가려졌는지 본다.
        private static bool RimCovered(
            Vector3 center,
            Vector3 axis,
            string self,
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces
        )
        {
            Vector3 u = Vector3.Cross(axis, Vector3.up);
            if (u.sqrMagnitude < 0.01f)
            {
                u = Vector3.Cross(axis, Vector3.forward);
            }

            u.Normalize();
            Vector3 v = Vector3.Cross(axis, u);

            for (int i = 0; i <= MouthSamples; i++)
            {
                Vector3 point = center;
                if (i > 0)
                {
                    float angle = (2f * Mathf.PI * (i - 1)) / MouthSamples;
                    point += ((u * Mathf.Cos(angle)) + (v * Mathf.Sin(angle))) * MouthRadius;
                }

                if (!InBuilding(point) && !Covered(point, self, pieces))
                {
                    return false;
                }
            }

            return true;
        }

        // 벽 슬래브(두께 0.30) 또는 천장 슬래브 안쪽이면 가려진 것으로 본다.
        private static bool InBuilding(Vector3 point)
        {
            return point.y >= CeilingUnderY
                || point.x <= WallInnerInset
                || point.x >= RoomWidth - WallInnerInset
                || point.z <= WallInnerInset
                || point.z >= RoomDepth - WallInnerInset;
        }

        private static bool Covered(
            Vector3 point,
            string self,
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces
        )
        {
            foreach ((string name, Bounds bounds, Vector3 axis) in pieces)
            {
                if (name == self)
                {
                    continue;
                }

                Bounds grown = bounds;
                grown.Expand(MouthTolerance);
                if (grown.Contains(point))
                {
                    return true;
                }
            }

            return false;
        }

        // 벽 관통 자리의 마감 디스크가 '보이는 위치'에 있는지 본다.
        //
        // 벽 안쪽 면이 명목 좌표(x 0, x 18, z 12)에서 0.15 안쪽이라,
        // 디스크를 명목 좌표 가까이 두면 벽 속에 묻혀 아무것도 보이지 않는다.
        // 검증기는 통과하는데 눈으로는 배관이 그냥 끊겨 보이는 상태가 된다.
        private static void CheckWallPenetrations(Transform skid, ValveRoomReport report)
        {
            List<(string Name, Bounds Bounds, Vector3 Axis)> plates = CollectPieces(skid)
                .Where(p => p.Name.Contains("WallPlate"))
                .ToList();
            if (plates.Count == 0)
            {
                report.Skip("벽 관통 마감", "WallPlate 조각을 찾지 못했습니다.");
                return;
            }

            var buried = new List<string>();
            foreach ((string name, Bounds bounds, Vector3 axis) in plates)
            {
                bool visible =
                    bounds.min.x >= WallInnerInset - PlateTolerance
                    && bounds.max.x <= RoomWidth - WallInnerInset + PlateTolerance
                    && bounds.min.z >= WallInnerInset - PlateTolerance
                    && bounds.max.z <= RoomDepth - WallInnerInset + PlateTolerance;
                if (!visible)
                {
                    buried.Add($"{name} {bounds.center:0.00}");
                }
            }

            if (buried.Count == 0)
            {
                report.Pass("벽 관통 마감", $"마감 디스크 {plates.Count}개가 모두 벽 안쪽 면 앞");
                return;
            }

            report.Fail("벽 관통 마감", $"벽 속에 묻혀 안 보임: {string.Join(", ", buried)}");
        }

        private static List<(string Name, Bounds Bounds, Vector3 Axis)> CollectPieces(
            Transform skid
        )
        {
            var pieces = new List<(string Name, Bounds Bounds, Vector3 Axis)>();
            foreach (Transform piece in skid)
            {
                if (TryPieceBounds(piece, out Bounds bounds))
                {
                    // 관 축은 바운즈가 아니라 트랜스폼에서 읽는다.
                    // 길이가 지름보다 짧은 토막은 바운즈로 축을 고르면 옆으로 누운 관으로
                    // 잘못 본다. 실제로 게이지 리저(길이 0.30, 지름 0.35)에서 오탐이 났다.
                    pieces.Add((piece.name, bounds, piece.rotation * Vector3.forward));
                }
            }

            return pieces;
        }

        private static bool TryPieceBounds(Transform piece, out Bounds bounds)
        {
            bounds = default;
            var renderers = piece.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return false;
            }

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return true;
        }

        // 엘보·캡·벽 디스크는 끝점을 따질 대상이 아니다. 이어 주는 쪽이다.
        private static bool IsStraightPipe(string name)
        {
            bool pipeLike =
                name.StartsWith("Pipe_")
                || name.StartsWith("ValveBranch_")
                || name.Contains("_Stem");
            return pipeLike
                && !name.Contains("Elbow")
                && !name.Contains("Cap")
                && !name.Contains("WallPlate");
        }

        // 관 축을 따라 양 끝을 돌려준다. 축은 트랜스폼에서 받은 값을 쓴다.
        private static IEnumerable<Vector3> EndPoints(Bounds bounds, Vector3 axis)
        {
            float half = Vector3.Scale(bounds.extents, axis).magnitude;
            yield return bounds.center - (axis * half);
            yield return bounds.center + (axis * half);
        }

        // 벽 슬래브 또는 천장 슬래브 안으로 들어간 끝은 열린 것으로 보지 않는다.
        private static bool TouchesWall(Vector3 tip)
        {
            return tip.y >= CeilingUnderY
                || tip.x <= PipeEndTolerance
                || tip.x >= RoomWidth - PipeEndTolerance
                || tip.z <= PipeEndTolerance
                || tip.z >= RoomDepth - PipeEndTolerance;
        }

        private static bool TouchesOther(
            Vector3 tip,
            string self,
            List<(string Name, Bounds Bounds, Vector3 Axis)> pieces
        )
        {
            foreach ((string name, Bounds bounds, Vector3 axis) in pieces)
            {
                if (name == self)
                {
                    continue;
                }

                if (bounds.SqrDistance(tip) <= PipeEndTolerance * PipeEndTolerance)
                {
                    return true;
                }
            }

            return false;
        }

        private static void CheckPipeConnection(Transform skid, ValveRoomReport report)
        {
            var pipes = skid.GetComponentsInChildren<Renderer>(true)
                .Where(r =>
                    r.transform.name.StartsWith("Pipe_")
                    || r.transform.name.StartsWith("ValveBranch_")
                    || r.transform.name.Contains("_Stem")
                )
                .Select(r => r.bounds)
                .ToList();

            if (pipes.Count == 0)
            {
                report.Skip("배관 연결", "배관 Renderer 를 찾지 못했습니다.");
                return;
            }

            var floating = new List<string>();
            foreach (Transform device in skid.GetComponentsInChildren<Transform>(true))
            {
                bool isDevice =
                    IsNumbered(device.name, "ValveWheel_")
                    || IsNumbered(device.name, "PressureGauge_");
                if (!isDevice)
                {
                    continue;
                }

                var renderers = device.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    continue;
                }

                Bounds own = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    own.Encapsulate(renderers[i].bounds);
                }

                float nearest = float.MaxValue;
                foreach (Bounds pipe in pipes)
                {
                    float gap =
                        Vector3.Distance(pipe.ClosestPoint(own.center), own.center)
                        - own.extents.magnitude;
                    nearest = Mathf.Min(nearest, gap);
                }

                if (nearest > 0.12f)
                {
                    floating.Add($"{device.name} {nearest:0.00}m");
                }
            }

            if (floating.Count == 0)
            {
                report.Pass("배관 연결", $"밸브·압력계가 배관 조각 {pipes.Count}개와 맞닿음");
            }
            else
            {
                report.Fail("배관 연결", $"배관에서 떨어져 있음: {string.Join(", ", floating)}");
            }
        }

        // ---------------------------------------------------------------- 공통 검사

        private static void CheckColliders(GameObject instance, ValveRoomReport report)
        {
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            int enabled = colliders.Count(c => c.enabled && c.gameObject.activeInHierarchy);
            if (enabled == 0)
            {
                report.Fail("Collider", "활성 Collider 가 없습니다. NavMesh 가 생기지 않습니다.");
                return;
            }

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

                    if (material.name.StartsWith("VRM_"))
                    {
                        custom++;
                    }
                }
            }

            if (broken.Count == 0)
            {
                report.Pass("머티리얼 누락", $"머티리얼 슬롯 {total}개 모두 정상");
            }
            else
            {
                report.Fail("머티리얼 누락", string.Join(" / ", broken.Take(6)));
            }

            if (custom > 0)
            {
                report.Pass("전용 머티리얼 적용", $"VRM_ 머티리얼이 슬롯 {custom}개에 적용됨");
            }
            else
            {
                report.Fail("전용 머티리얼 적용", "VRM_ 머티리얼이 하나도 적용되지 않았습니다.");
            }

            // ValveRoom_A 의 VR_ 머티리얼이 섞여 들어오면 두 방이 서로 영향을 받는다.
            bool bleed = instance
                .GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials)
                .Any(m => m != null && m.name.StartsWith("VR_"));
            if (bleed)
            {
                report.Fail(
                    "ValveRoom_A 머티리얼 혼입",
                    "VR_ 머티리얼이 이 방에 적용되어 있습니다."
                );
            }
            else
            {
                report.Pass("ValveRoom_A 분리", "VR_ 머티리얼 없음 — 두 방이 서로 독립");
            }
        }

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
                !seen.TryGetValue("VRM_Walls_Grime", out Material walls)
                || !walls.HasProperty("_BaseColor")
            )
            {
                report.Skip("미션 장치 밝기", "배경 머티리얼(VRM_Walls_Grime)을 찾지 못했습니다.");
                return;
            }

            float background = Luma(walls.GetColor("_BaseColor"));
            var dim = new List<string>();
            var noGlow = new List<string>();
            var missing = new List<string>();
            foreach (string name in _missionMaterials)
            {
                if (
                    !seen.TryGetValue(name, out Material material)
                    || !material.HasProperty("_BaseColor")
                )
                {
                    missing.Add(name);
                    continue;
                }

                if (Luma(material.GetColor("_BaseColor")) <= background + 0.05f)
                {
                    dim.Add(name);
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
                report.Fail("미션 장치 머티리얼", $"적용 안 됨: {string.Join(", ", missing)}");
                return;
            }

            if (dim.Count == 0)
            {
                report.Pass("미션 장치 밝기", $"밸브·압력계가 배경({background:0.00})보다 밝음");
            }
            else
            {
                report.Fail("미션 장치 밝기", string.Join(", ", dim));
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

        private static void CheckLights(GameObject instance, ValveRoomReport report)
        {
            Light[] lights = instance.GetComponentsInChildren<Light>(true);
            if (lights.Length == 0)
            {
                report.Fail("조명 존재", "Light 컴포넌트가 없습니다.");
                return;
            }

            var off = lights
                .Where(l => !l.enabled || !l.gameObject.activeInHierarchy)
                .Select(l => l.name)
                .ToList();
            string summary = string.Join(
                ", ",
                lights.Select(l => $"{l.name}({l.intensity:0.##}/{l.range:0.#})")
            );

            if (off.Count == 0)
            {
                report.Pass("조명 활성화", $"{lights.Length}개 모두 활성 — {summary}");
            }
            else
            {
                report.Fail("조명 활성화", $"꺼져 있음: {string.Join(", ", off)}");
            }

            var emissive = instance
                .GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials)
                .Where(m => m != null && m.name.StartsWith("VRM_Lamp"))
                .Select(m => m.name)
                .Distinct()
                .OrderBy(n => n)
                .ToList();

            // 정상등과 고장 난 등이 섞여 있어야 방치된 느낌이 난다.
            bool mixed = emissive.Contains("VRM_Lamp_Live") && emissive.Contains("VRM_Lamp_Dead");
            if (mixed)
            {
                report.Pass("정상등/고장등 혼합", string.Join(", ", emissive));
            }
            else
            {
                report.Fail(
                    "정상등/고장등 혼합",
                    $"적용된 발광 머티리얼: {string.Join(", ", emissive)}"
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
                report.Skip("문 앞 통행 여유", "Props 그룹이 없습니다.");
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
                    continue;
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

                Vector3 c = instance.transform.InverseTransformPoint(bounds.center);
                bool insideSkid =
                    c.x > SkidMinX && c.x < SkidMaxX && c.z > SkidMinZ && c.z < SkidMaxZ;
                if (insideSkid)
                {
                    continue;
                }

                Vector3 lo = instance.transform.InverseTransformPoint(bounds.min);
                Vector3 hi = instance.transform.InverseTransformPoint(bounds.max);
                float best = float.NegativeInfinity;
                if (c.x < SkidMinX)
                {
                    best = Mathf.Max(best, SkidMinX - hi.x, lo.x);
                }

                if (c.x > SkidMaxX)
                {
                    best = Mathf.Max(best, RoomWidth - hi.x, lo.x - SkidMaxX);
                }

                if (c.z < SkidMinZ)
                {
                    best = Mathf.Max(best, SkidMinZ - hi.z, lo.z);
                }

                if (c.z > SkidMaxZ)
                {
                    best = Mathf.Max(best, RoomDepth - hi.z, lo.z - SkidMaxZ);
                }

                if (!float.IsNegativeInfinity(best) && best < 2f)
                {
                    narrow.Add($"{renderer.name} {best:0.00}m");
                }
            }

            if (blocked.Count == 0)
            {
                report.Pass("문 앞 통행 여유", $"세 문 앞 {DoorClearRadius}m 안에 장애물 없음");
            }
            else
            {
                report.Fail("문 앞 통행 여유", string.Join(" / ", blocked.Take(5)));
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

        private static void CheckCamera(GameObject instance, ValveRoomReport report)
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null)
            {
                report.Skip("카메라 내부 배치", "씬에 카메라가 없습니다(검증 전용 임시 씬).");
                return;
            }

            Vector3 local = instance.transform.InverseTransformPoint(camera.transform.position);
            bool inside =
                local.x > 0.3f
                && local.x < RoomWidth - 0.3f
                && local.z > 0.3f
                && local.z < RoomDepth - 0.3f
                && local.y > 0.3f
                && local.y < 8.5f;

            if (inside)
            {
                report.Pass(
                    "카메라 내부 배치",
                    $"방 로컬 ({local.x:0.0}, {local.y:0.0}, {local.z:0.0})"
                );
            }
            else
            {
                report.Fail(
                    "카메라 내부 배치",
                    $"방 로컬 ({local.x:0.0}, {local.y:0.0}, {local.z:0.0}) 은 방 밖입니다."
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

            Transform skid = instance.transform.Find("Props/MissionSkid");
            if (skid == null || !TryGetBounds(skid.gameObject, out Bounds bounds))
            {
                report.Skip("카메라 시야", "MissionSkid 를 찾지 못했습니다.");
                return;
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            if (GeometryUtility.TestPlanesAABB(planes, bounds))
            {
                float distance = Vector3.Distance(camera.transform.position, bounds.center);
                report.Pass("카메라 시야", $"미션 설비가 화면 안 (거리 {distance:0.0}m)");
            }
            else
            {
                report.Fail("카메라 시야", "미션 설비가 카메라 시야 밖입니다.");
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

        private static void CheckNavMesh(
            GameObject instance,
            Transform points,
            ValveRoomReport report
        )
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(
                instance.transform.TransformPoint(new Vector3(9f, 4f, 6f)),
                new Vector3(40f, 20f, 30f)
            );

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
            }
            catch (System.Exception error)
            {
                report.Skip("NavMesh 생성", $"소스 수집 실패: {error.Message}");
                report.Skip("NavMesh 세 문 사이 연결", "NavMesh 를 만들지 못했습니다.");
                report.Skip("중앙 순환 동선", "NavMesh 를 만들지 못했습니다.");
                report.Skip("설비 관통 경로 없음", "NavMesh 를 만들지 못했습니다.");
                return;
            }

            if (sources.Count == 0)
            {
                report.Fail("NavMesh 생성", "Collider 에서 소스를 하나도 모으지 못했습니다.");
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
                    report.Fail("NavMesh 생성", "NavMesh 생성에 실패했습니다.");
                    return;
                }

                report.Pass("NavMesh 생성", $"Collider {sources.Count}개에서 NavMesh 생성");
                CheckDoorPaths(points, report);
                CheckRingPaths(instance, report);
                CheckCameraOnNavMesh(report);
            }
            finally
            {
                handle.Remove();
            }
        }

        private static void CheckDoorPaths(Transform points, ValveRoomReport report)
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
                Vector3 inward = -(door.rotation * Vector3.forward);
                Vector3 guess = door.position + inward * DoorAccessDistance + Vector3.up * 0.2f;
                bool found = NavMesh.SamplePosition(
                    guess,
                    out NavMeshHit hit,
                    SampleRadius,
                    NavMesh.AllAreas
                );
                if (found)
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
                report.Fail("문 앞 NavMesh", $"NavMesh 밖: {string.Join(", ", offMesh)}");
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
                report.Skip("NavMesh 세 문 사이 연결", "NavMesh 위 접근 지점이 2개 미만입니다.");
            }
            else if (broken.Count == 0)
            {
                report.Pass("NavMesh 세 문 사이 연결", $"{access.Count}개 문 모든 조합 경로 완전");
            }
            else
            {
                report.Fail("NavMesh 세 문 사이 연결", $"끊긴 경로: {string.Join(", ", broken)}");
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
                report.Skip("설비 관통 경로 없음", "링 지점을 다 잡지 못해 확인하지 못했습니다.");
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
                report.Skip("설비 관통 경로 없음", "링이 끊겨 확인하지 못했습니다.");
                return;
            }

            report.Pass("중앙 순환 동선", "링 4지점(서·북·동·남) 모든 조합 경로 완전");
            CheckNoPassThrough(instance, onMesh, report);
        }

        // 경로가 중앙 설비를 뚫고 지나가는지 직접 본다.
        //
        // 예전에는 "서↔동 경로가 직선보다 10% 이상 길면 돌아간 것"으로 판정했는데,
        // 그 기준은 방 비율에 따라 달라져서 쓸 수 없다. 18x12m 방에서는 설비 6m 를
        // 정상적으로 돌아가도 우회율이 9.7% 뿐이라 멀쩡한 경로가 FAIL 로 찍힌다.
        //
        // 그래서 길이 대신 "경로 위의 점이 설비 사각형 안에 들어가는가"를 본다.
        // 이 판정은 방 크기나 설비 크기가 바뀌어도 그대로 성립한다.
        private static void CheckNoPassThrough(
            GameObject instance,
            List<(string Name, Vector3 Point)> onMesh,
            ValveRoomReport report
        )
        {
            var crossing = new List<string>();
            float worstDetour = float.MaxValue;
            string worstPair = string.Empty;

            for (int i = 0; i < onMesh.Count; i++)
            {
                for (int j = i + 1; j < onMesh.Count; j++)
                {
                    var path = new NavMeshPath();
                    if (
                        !NavMesh.CalculatePath(
                            onMesh[i].Point,
                            onMesh[j].Point,
                            NavMesh.AllAreas,
                            path
                        )
                    )
                    {
                        continue;
                    }

                    if (PathCrossesSkid(path, instance.transform, out Vector3 where))
                    {
                        crossing.Add(
                            $"{onMesh[i].Name}↔{onMesh[j].Name} ({where.x:0.0}, {where.z:0.0})"
                        );
                    }

                    float straight = Vector3.Distance(onMesh[i].Point, onMesh[j].Point);
                    if (straight > 0.1f)
                    {
                        float ratio = PathLength(path) / straight;
                        if (ratio < worstDetour)
                        {
                            worstDetour = ratio;
                            worstPair = $"{onMesh[i].Name}↔{onMesh[j].Name}";
                        }
                    }
                }
            }

            if (crossing.Count == 0)
            {
                report.Pass(
                    "설비 관통 경로 없음",
                    $"링 지점 모든 조합의 경로가 설비 사각형 밖으로 지나감 "
                        + $"(최소 우회율 {worstPair} {worstDetour:P0})"
                );
            }
            else
            {
                report.Fail(
                    "설비 관통 경로 없음",
                    $"설비 안을 지나는 경로: {string.Join(", ", crossing)} — "
                        + "중앙 설비 Collider 가 빠졌을 수 있습니다."
                );
            }

            CheckSkidInteriorSealed(instance, onMesh, report);
        }

        // 경로 꺾임점 사이를 0.2m 간격으로 훑어 설비 사각형 안에 들어가는 점을 찾는다.
        // 꺾임점만 보면 사각형을 가로지르는 직선 구간을 놓친다.
        private static bool PathCrossesSkid(NavMeshPath path, Transform room, out Vector3 where)
        {
            where = Vector3.zero;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                float segment = Vector3.Distance(corners[i - 1], corners[i]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(segment / 0.2f));
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 world = Vector3.Lerp(corners[i - 1], corners[i], (float)s / steps);
                    Vector3 local = room.InverseTransformPoint(world);
                    bool inside =
                        local.x > SkidMinX + 0.1f
                        && local.x < SkidMaxX - 0.1f
                        && local.z > SkidMinZ + 0.1f
                        && local.z < SkidMaxZ - 0.1f;
                    if (inside)
                    {
                        where = local;
                        return true;
                    }
                }
            }

            return false;
        }

        // 설비 한가운데가 걸어 들어갈 수 있는 자리인지. NavMesh 가 있더라도 링에서
        // 닿지 않으면(고립된 조각이면) 통행에는 문제가 없다.
        private static void CheckSkidInteriorSealed(
            GameObject instance,
            List<(string Name, Vector3 Point)> onMesh,
            ValveRoomReport report
        )
        {
            Vector3 center = instance.transform.TransformPoint(
                new Vector3((SkidMinX + SkidMaxX) / 2f, 0.2f, (SkidMinZ + SkidMaxZ) / 2f)
            );

            // 반경을 좁게 잡아야 설비 바깥 NavMesh 를 잘못 집지 않는다.
            bool found = NavMesh.SamplePosition(center, out NavMeshHit hit, 0.6f, NavMesh.AllAreas);
            if (!found)
            {
                report.Pass("설비 내부 진입 불가", "설비 한가운데에 NavMesh 가 없음");
                return;
            }

            if (onMesh.Count == 0)
            {
                report.Skip("설비 내부 진입 불가", "비교할 링 지점이 없습니다.");
                return;
            }

            var path = new NavMeshPath();
            bool reachable =
                NavMesh.CalculatePath(onMesh[0].Point, hit.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;

            if (reachable)
            {
                report.Fail(
                    "설비 내부 진입 불가",
                    "링에서 설비 한가운데까지 걸어 들어갈 수 있습니다."
                );
            }
            else
            {
                report.Pass("설비 내부 진입 불가", "설비 안쪽 NavMesh 는 링에서 닿지 않음(고립)");
            }
        }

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
                report.Pass(
                    "카메라 통행 가능 위치",
                    $"NavMesh 까지 {Vector3.Distance(foot, hit.position):0.00}m"
                );
            }
            else
            {
                report.Fail("카메라 통행 가능 위치", "카메라 발밑에 NavMesh 가 없습니다.");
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

        private static void CheckProtected(ProtectedSnapshot snapshot, ValveRoomReport report)
        {
            if (snapshot == null)
            {
                report.Skip("기존 파일 무변경", "작업 전 스냅샷이 없습니다.");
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
            report.Skip("분위기 적절성", "어둡다/무섭다 같은 판단은 자동화 대상이 아니다.");
            report.Skip(
                "Play 중 추격 동선",
                "괴물 AI 와 플레이어 조작이 함께 있어야 확인할 수 있다."
            );
            report.Skip(
                "실제 맵 연결",
                "RoomCatalog.asset 에 등록해야 확인된다. 등록은 이번 작업 범위 밖이다."
            );
            report.Skip(
                "미션 로직",
                "밸브 조작·압력 판정·네트워크 동기화는 구현하지 않았다. 지점만 준비했다."
            );
        }
    }
}
