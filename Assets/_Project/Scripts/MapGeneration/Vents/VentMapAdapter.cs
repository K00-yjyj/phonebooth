using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Vents
{
    // 절차적으로 생성된 맵에서 막힌 문을 찾아 환풍구 후보로 바꾸고 기존 배치 생성기에 넘긴다.
    // TempMapGenerator는 외부에 아무것도 노출하지 않으므로, 접점은 "GeneratedMap" 하위 구조뿐이다.
    // Room Prefab에 VentPoint를 추가하지 않고도 후보를 얻기 위한 방법이다.
    public static class VentMapAdapter
    {
        // TempMapGenerator가 문 벽을 찾을 때 쓰는 값과 같다. 벽 기준점에서 Tile/2 지점이 벽 중앙이다.
        private const float DoorWallOffset = 3f;
        private const float DoorWallToleranceSqr = 0.04f;
        private const string WallDoorPrefix = "Wall Door";
        private const string DoorPointPrefix = "DoorPoint";
        private const string WallPrefix = "Wall";
        private const string ClosedWallPrefix = "Wall DoorClosed";
        private const string PlainWallPrefix = "Wall Plain";

        // ReplaceClosedDoorWall 이 배치 중에 만드는 벽. 후보를 훑을 때는 아직 없지만 방어한다.
        private const string VentWallMark = "(Vent)";
        private const string StructureName = "Structure";

        // DoorPoint는 벽 중심면에 있다. Wall DoorClosed 콜라이더는 두께 0.3 m라 그 자리에 놓으면
        // 진입 공간 앞쪽 0.15 m가 벽 속에 박혀 LP_Door_Wall_snaps와 겹친다.
        // 두께는 에셋마다 다를 수 있으므로 값을 박지 않고 레이캐스트로 실제 표면을 잰다.
        private const float SurfaceProbeDistance = 1.2f;
        private const float SurfaceProbeHeight = 1f;

        // 표면에 딱 붙이면 OverlapBox가 접촉으로 잡을 수 있어 아주 조금 띄운다.
        private const float SurfaceGap = 0.05f;

        // 벽 법선이 방 안쪽을 향해야 한다. 비스듬히 맞으면 벽이 아니라 다른 물체다.
        private const float FacingTolerance = 0.7f;

        public static bool TryPlaceVents(
            Transform mapRoot,
            GameObject ventPrefab,
            int seed,
            int ventsPerFloor,
            float floorHeight,
            out string report,
            // 멀티플레이에서는 끈다. NavMesh 는 서버에만 있어 켜 두면 피어마다 후보가 달라진다.
            // 끈 경우에도 서버가 배치 후 따로 감사한다(VentGameplayPlacer.AuditNavAccess).
            bool requireNavAccess = true
        )
        {
            return TryPlaceVents(
                mapRoot,
                ventPrefab,
                seed,
                ventsPerFloor,
                floorHeight,
                requireNavAccess,
                null,
                out report,
                out _
            );
        }

        // picks 가 있으면 서버가 고른 목록대로만 놓는다. placed 는 실제로 놓은 목록이라 서버가 클라이언트에 보낸다.
        public static bool TryPlaceVents(
            Transform mapRoot,
            GameObject ventPrefab,
            int seed,
            int ventsPerFloor,
            float floorHeight,
            bool requireNavAccess,
            IReadOnlyList<VentPick> picks,
            out string report,
            out List<VentPick> placed
        )
        {
            placed = new List<VentPick>();
            if (mapRoot == null || ventPrefab == null)
            {
                report = "맵 루트와 환풍구 Prefab이 모두 필요합니다.";
                return false;
            }

            Transform candidateRoot = NewChild(mapRoot, "VentCandidates");
            Transform generatedRoot = NewChild(mapRoot, "GeneratedVents");

            Scan scan = CreateCandidates(mapRoot, candidateRoot, floorHeight);
            Debug.Log(
                $"[VentAdapter] 막힌 문 {scan.Created}개 + 민짜 벽 {scan.PlainWalls}개 "
                    + $"{FloorBreakdown(candidateRoot)}, 열린 통로 {scan.OpenDoors}개 제외"
            );
            if (scan.WallGaps.Count > 0)
            {
                Debug.Log(
                    $"[VentAdapter] 벽 중심면 → 표면 보정 {scan.WallGaps.Min():0.00}~"
                        + $"{scan.WallGaps.Max():0.00}m. 진입 지점은 표면에서 "
                        + $"{scan.NavAccessDistance + SurfaceGap:0.00}m 앞, "
                        + $"진입 공간은 표면에서 {SurfaceGap:0.00}m 앞부터 시작합니다."
                );
            }

            if (scan.Notes.Count > 0)
            {
                Debug.LogWarning($"[VentAdapter] 건너뛴 문: {Join(scan.Notes)}");
            }

            if (scan.Created + scan.PlainWalls == 0)
            {
                report = "막힌 문도 민짜 벽도 찾지 못해 환풍구 후보가 없습니다.";
                return false;
            }

            // 후보를 방금 만들었으므로 진입 공간 검사(OverlapBox) 전에 물리 상태를 맞춘다.
            Physics.SyncTransforms();

            var generatorObject = new GameObject("VentPlacementGenerator");
            generatorObject.transform.SetParent(mapRoot, false);
            VentPlacementGenerator generator =
                generatorObject.AddComponent<VentPlacementGenerator>();

            // generateOnStart를 끈다. 아래에서 직접 호출하므로 Start에서 또 생성하면 안 된다.
            generator.Setup(
                ventPrefab,
                candidateRoot,
                generatedRoot,
                ventsPerFloor,
                seed,
                false,
                requireNavAccess
            );
            bool generated = generator.TryGenerate(seed, picks, out report);
            placed.AddRange(generator.LastPicks);
            return generated;
        }

        private static Scan CreateCandidates(
            Transform mapRoot,
            Transform candidateRoot,
            float floorHeight
        )
        {
            var scan = new Scan();
            foreach (Transform room in mapRoot)
            {
                Transform points = room.Find("Points");
                Transform structure = room.Find("Structure");
                if (points == null || structure == null)
                {
                    continue;
                }

                foreach (Transform doorPoint in points)
                {
                    if (!doorPoint.name.StartsWith(DoorPointPrefix))
                    {
                        continue;
                    }

                    if (!IsClosedDoor(structure, doorPoint))
                    {
                        scan.OpenDoors++;
                        continue;
                    }

                    Vector3 inward = -doorPoint.forward;
                    inward.y = 0f;
                    if (inward.sqrMagnitude < 0.0001f)
                    {
                        scan.Notes.Add($"{room.name}/{doorPoint.name}: 방향을 정할 수 없음");
                        continue;
                    }

                    if (
                        !TryFindWallSurface(
                            structure,
                            doorPoint,
                            inward.normalized,
                            out Vector3 surface,
                            out Vector3 facing,
                            out Transform doorWall,
                            out string surfaceReason
                        )
                    )
                    {
                        scan.Notes.Add($"{room.name}/{doorPoint.name}: {surfaceReason}");
                        continue;
                    }

                    var candidate = new GameObject($"VentCandidate_{room.name}_{doorPoint.name}");
                    candidate.transform.SetParent(candidateRoot, false);
                    candidate.transform.SetPositionAndRotation(
                        surface,
                        Quaternion.LookRotation(facing, Vector3.up)
                    );
                    VentPlacementPoint point = candidate.AddComponent<VentPlacementPoint>();
                    point.Setup(
                        $"{room.name}_{doorPoint.name}",
                        Mathf.RoundToInt(doorPoint.position.y / floorHeight),
                        mapRoot,
                        doorWall
                    );
                    scan.WallGaps.Add(Vector3.Distance(surface, doorPoint.position));
                    scan.NavAccessDistance = point.NavAccessDistance;
                    scan.Created++;
                }

                AddPlainWallCandidates(room, structure, candidateRoot, mapRoot, floorHeight, scan);
            }

            return scan;
        }

        // 막힌 문만으로는 층당 목표를 못 채우는 시드가 있다. 1층은 방이 적고 대부분 이웃과
        // 이어져서 막힌 문이 2~3개뿐인 경우가 나온다. 그래서 민짜 벽 구간도 후보로 올린다.
        //
        // 벽의 어느 쪽이 방 안인지는 추측하지 않는다. 양쪽을 모두 후보로 만들고,
        // 진입 공간(OverlapBox)·바닥·NavMesh 검사가 틀린 쪽을 떨어뜨리게 둔다.
        // 검사는 막힌 문 후보에 쓰던 것과 똑같아서 괴물이 낄 자리는 늘지 않는다.
        //
        // 훑는 순서는 Structure 의 자식 순서로 고정한다. 피어마다 순서가 달라지면
        // 서버와 클라이언트의 환풍구 위치가 어긋난다.
        private static void AddPlainWallCandidates(
            Transform room,
            Transform structure,
            Transform candidateRoot,
            Transform mapRoot,
            float floorHeight,
            Scan scan
        )
        {
            int index = -1;
            foreach (Transform wall in structure)
            {
                index++;
                if (!wall.gameObject.activeSelf || !wall.name.StartsWith(PlainWallPrefix))
                {
                    continue;
                }

                if (wall.name.Contains(VentWallMark))
                {
                    continue;
                }

                // 벽 기준점은 한쪽 끝이고 Tile/2 지점이 한가운데다. 두께 방향은 로컬 +X 다.
                // 둘 다 TempMapGenerator 의 WallSlotKey·WallAxis 가 쓰는 규칙과 같다.
                Vector3 center =
                    wall.position + (wall.rotation * new Vector3(0f, 0f, DoorWallOffset));
                Vector3 normal = wall.rotation * Vector3.right;
                normal.y = 0f;
                if (normal.sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                normal.Normalize();
                for (int side = 0; side < 2; side++)
                {
                    Vector3 probe = side == 0 ? normal : -normal;
                    if (
                        !TryFindSurfaceOnWall(
                            wall,
                            center,
                            probe,
                            out Vector3 surface,
                            out Vector3 facing
                        )
                    )
                    {
                        continue;
                    }

                    var candidate = new GameObject(
                        $"VentCandidate_{room.name}_Wall{index}{(side == 0 ? "A" : "B")}"
                    );
                    candidate.transform.SetParent(candidateRoot, false);
                    candidate.transform.SetPositionAndRotation(
                        surface,
                        Quaternion.LookRotation(facing, Vector3.up)
                    );
                    VentPlacementPoint point = candidate.AddComponent<VentPlacementPoint>();

                    // 이미 민짜 벽이라 봉인 철문 교체가 필요 없다. doorWall 은 비운다.
                    point.Setup(
                        $"{room.name}_Wall{index}{(side == 0 ? "A" : "B")}",
                        Mathf.RoundToInt(wall.position.y / floorHeight),
                        mapRoot,
                        null
                    );
                    scan.NavAccessDistance = point.NavAccessDistance;
                    scan.PlainWalls++;
                }
            }
        }

        // 벽 한가운데의 실제 표면과 법선을 콜라이더에서 읽는다. 두께를 값으로 박지 않는다.
        private static bool TryFindSurfaceOnWall(
            Transform wall,
            Vector3 center,
            Vector3 probe,
            out Vector3 position,
            out Vector3 facing
        )
        {
            position = center;
            facing = probe;

            Vector3 origin =
                center + (probe * SurfaceProbeDistance) + (Vector3.up * SurfaceProbeHeight);
            if (
                !Physics.Raycast(
                    origin,
                    -probe,
                    out RaycastHit hit,
                    SurfaceProbeDistance + 0.5f,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                return false;
            }

            // 같은 슬롯의 다른 벽이나 소품에 맞았으면 이 벽의 표면이 아니다.
            if (FindWallRoot(hit.collider.transform) != wall)
            {
                return false;
            }

            Vector3 normal = hit.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            normal.Normalize();
            if (Vector3.Dot(normal, probe) < FacingTolerance)
            {
                return false;
            }

            facing = normal;
            position =
                new Vector3(hit.point.x, wall.position.y, hit.point.z) + (normal * SurfaceGap);
            return true;
        }

        // 맞은 콜라이더가 이 DoorPoint 자리의 벽인지 기하로 판정한다.
        // 판정식은 TempMapGenerator 가 문 벽을 찾을 때 쓰는 것과 같다.
        // 벽 기준점에서 Tile/2 만큼 간 곳이 벽 중앙이고, 그 자리가 DoorPoint 와 겹쳐야 한다.
        private static bool IsWallForDoor(Transform hit, Transform doorPoint, out string reason)
        {
            Transform wall = FindWallRoot(hit);
            if (wall == null)
            {
                reason = $"벽이 아닌 {hit.name}에 맞았습니다.";
                return false;
            }

            Vector3 center = wall.position + (wall.rotation * new Vector3(0f, 0f, DoorWallOffset));
            if ((center - doorPoint.position).sqrMagnitude >= DoorWallToleranceSqr)
            {
                reason = $"{wall.name}은 이 문 자리의 벽이 아닙니다.";
                return false;
            }

            // 그 자리에 살아남은 벽이 열린 문이면 통행로다. 막으면 안 된다.
            if (wall.name.StartsWith(WallDoorPrefix) && !wall.name.StartsWith(ClosedWallPrefix))
            {
                reason = $"{wall.name}은 열린 출입구입니다.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        // 콜라이더가 벽 오브젝트의 자식일 수 있다.
        // 생성기와 같은 기준으로 "Structure 바로 아래의 Wall* 오브젝트"를 벽으로 본다.
        private static Transform FindWallRoot(Transform start)
        {
            Transform cursor = start;
            while (cursor != null)
            {
                Transform parent = cursor.parent;
                if (
                    parent != null
                    && parent.name == StructureName
                    && cursor.name.StartsWith(WallPrefix)
                )
                {
                    return cursor;
                }

                cursor = parent;
            }

            return null;
        }

        // 문 자리의 벽 표면과 법선을 실제 콜라이더에서 읽는다.
        // 벽 콜라이더를 무시하는 것이 아니라, 환풍구를 벽 "속"이 아니라 "표면"에 놓기 위한 측정이다.
        // 진입 공간 검사와 NavMesh 검사는 그대로 남아 벽과 겹치면 여전히 거절된다.
        private static bool TryFindWallSurface(
            Transform structure,
            Transform doorPoint,
            Vector3 inward,
            out Vector3 position,
            out Vector3 facing,
            out Transform wall,
            out string reason
        )
        {
            position = doorPoint.position;
            facing = inward;
            wall = null;

            Vector3 origin =
                doorPoint.position
                + (inward * SurfaceProbeDistance)
                + (Vector3.up * SurfaceProbeHeight);
            if (
                !Physics.Raycast(
                    origin,
                    -inward,
                    out RaycastHit hit,
                    SurfaceProbeDistance + 0.5f,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                reason = "문 앞에서 벽 표면을 찾지 못했습니다.";
                return false;
            }

            // 맞은 것이 "이 문 자리를 막고 있는 벽"인지 본다. 방 소유로 따지면 안 된다.
            // ResolveOverlappingWalls 는 같은 슬롯에서 우선순위가 가장 높은 벽 하나만 남기는데
            // Wall DoorClosed 가 최하위(0)라서 옆 방의 Wall Plain(1)이 살아남는 일이 흔하다.
            // 그때 실제 벽면은 옆 방 소유지만 위치와 법선은 이 문 자리의 벽과 같다.
            if (!IsWallForDoor(hit.collider.transform, doorPoint, out string wallReason))
            {
                reason = wallReason;
                return false;
            }

            wall = FindWallRoot(hit.collider.transform);

            Vector3 normal = hit.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.0001f)
            {
                reason = "벽 법선이 수평이 아닙니다.";
                return false;
            }

            normal.Normalize();
            if (Vector3.Dot(normal, inward) < FacingTolerance)
            {
                reason = "벽 표면이 방 안쪽을 향하지 않습니다.";
                return false;
            }

            facing = normal;
            position =
                new Vector3(hit.point.x, doorPoint.position.y, hit.point.z) + (facing * SurfaceGap);
            reason = string.Empty;
            return true;
        }

        // TempMapGenerator는 연결되지 않은 문만 원래 벽을 끄고 닫힌 문 벽으로 바꾼다.
        // 교체본 "Wall DoorClosed(Clone)"도 이름이 "Wall Door"로 시작하므로 비활성인 쪽만 센다.
        private static bool IsClosedDoor(Transform structure, Transform doorPoint)
        {
            foreach (Transform wall in structure)
            {
                if (wall.gameObject.activeSelf || !wall.name.StartsWith(WallDoorPrefix))
                {
                    continue;
                }

                Vector3 center =
                    wall.position + wall.rotation * new Vector3(0f, 0f, DoorWallOffset);
                if ((center - doorPoint.position).sqrMagnitude < DoorWallToleranceSqr)
                {
                    return true;
                }
            }

            return false;
        }

        private static string FloorBreakdown(Transform candidateRoot)
        {
            string floors = string.Join(
                ", ",
                candidateRoot
                    .GetComponentsInChildren<VentPlacementPoint>()
                    .GroupBy(point => point.FloorIndex)
                    .OrderBy(group => group.Key)
                    .Select(group => $"{group.Key + 1}F {group.Count()}개")
            );
            return $"({(floors.Length == 0 ? "없음" : floors)})";
        }

        private static string Join(IReadOnlyList<string> notes)
        {
            string head = string.Join(" | ", notes.Take(8));
            return notes.Count > 8 ? $"{head} 외 {notes.Count - 8}곳" : head;
        }

        private static Transform NewChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private sealed class Scan
        {
            public int Created;
            public int PlainWalls;
            public int OpenDoors;
            public float NavAccessDistance;
            public List<string> Notes = new List<string>();
            public List<float> WallGaps = new List<float>();
        }
    }
}
