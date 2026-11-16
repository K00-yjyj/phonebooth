using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // SpiderCrab 몸통 크기와 표면 사이 간격 계산(S15P31E107-582). 경로망과 이동기가 같이 쓴다.
    // 값은 SpiderCrab 메시 정점을 Idle·Walk·Run·Scuttle 전체에서 모아 잰 것이다(루트 기준 m, z 앞 · y 위 · x 오른쪽).
    public static class SpiderCrabBody
    {
        // 좌우 폭은 몸통 상자로 본다.
        public const float MinX = -0.83f;
        public const float MaxX = 0.8f;

        // 몸통 상자(다리 제외) 높이와 앞뒤 + 앞다리 한 쌍까지 넣은 앞쪽 끝.
        public const float BottomY = 0.3f;
        public const float TopY = 2.08f;
        public const float BackZ = -1.64f;
        public const float FrontZ = 1.32f;

        // 몸통·표면 간격과, 발 기준점을 벽·천장에서 띄우는 거리.
        public const float Clearance = 0.06f;
        public const float Lift = 0.02f;

        // 천장에 매달린 몸통 아래와 벽에 붙은 몸통 아래에 남길 플레이어 공간(서 있는 플레이어 키 + 여유).
        public const float PlayerSpace = 1.95f;

        // 몸통 아래가 PlayerSpace보다 낮아도 이 높이(서 있는 플레이어 카메라 1.6 m + 여유) 이상이면 "낮은 표면"으로 쓴다.
        // 공장 맵 방 대부분(천장 약 3.9 m)이 여기에 든다. 낮은 표면에서는 플레이어가 몸 아래로 오기 전에 떨어지거나 내려간다.
        public const float HeadSpace = 1.7f;

        // 기는 동안 몸통 흔들림(SpiderCrabSurfaceCrawl.ApplySway)이 표면에서 멀어지는 최대 거리.
        public const float SwayReach = 0.06f;

        // 옆에서 본 몸통 + 앞다리 한 쌍의 볼록 외곽선(z, y). 직사각형보다 실제 모양에 가까워 모서리를 돌 수 있다.
        public static readonly Vector2[] SectionHull =
        {
            new Vector2(1.32f, 0.68f),
            new Vector2(1.26f, 0.86f),
            new Vector2(1.24f, 0.9f),
            new Vector2(0.78f, 1.52f),
            new Vector2(0.7f, 1.6f),
            new Vector2(0.68f, 1.62f),
            new Vector2(0.64f, 1.64f),
            new Vector2(-0.46f, 2.06f),
            new Vector2(-0.54f, 2.06f),
            new Vector2(-0.64f, 2.06f),
            new Vector2(-1.04f, 1.92f),
            new Vector2(-1.1f, 1.88f),
            new Vector2(-1.16f, 1.82f),
            new Vector2(-1.5f, 1.26f),
            new Vector2(-1.56f, 1.14f),
            new Vector2(-1.58f, 1.08f),
            new Vector2(-1.64f, 0.84f),
            new Vector2(-1.64f, 0.62f),
            new Vector2(-1.64f, 0.58f),
            new Vector2(-1.62f, 0.54f),
            new Vector2(-1.28f, 0.38f),
            new Vector2(-1.1f, 0.32f),
            new Vector2(-1.0f, 0.3f),
            new Vector2(1.08f, 0.1f),
            new Vector2(1.12f, 0.1f),
            new Vector2(1.16f, 0.1f),
            new Vector2(1.18f, 0.14f),
            new Vector2(1.32f, 0.54f),
        };

        // 단면에서 외곽선의 범위. 몸 앞(z)은 (cos θ, sin θ), 몸 위(y)는 (-sin θ, cos θ) 방향이다(u 벽 쪽, v 위쪽).
        // reversed면 앞뒤를 뒤집는다(머리를 반대로 향한 자세).
        public static void Support(
            float theta,
            bool reversed,
            out float minU,
            out float maxU,
            out float minV,
            out float maxV
        )
        {
            float radians = theta * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            minU = float.MaxValue;
            maxU = float.MinValue;
            minV = float.MaxValue;
            maxV = float.MinValue;
            foreach (Vector2 point in SectionHull)
            {
                float z = reversed ? -point.x : point.x;
                float u = cos * z - sin * point.y;
                float v = sin * z + cos * point.y;
                minU = Mathf.Min(minU, u);
                maxU = Mathf.Max(maxU, u);
                minV = Mathf.Min(minV, v);
                maxV = Mathf.Max(maxV, v);
            }
        }

        // 바닥·벽(floorCorner) 또는 벽·천장 모서리를 θ로 도는 몸의 기준점(u 벽 쪽, v 높이). 몸통이 두 면에서 간격만큼 떨어진 가장 가까운 자리다.
        public static Vector2 CornerPose(
            float theta,
            bool reversed,
            bool floorCorner,
            float wallDistance,
            float ceiling
        )
        {
            Support(theta, reversed, out _, out float maxU, out float minV, out float maxV);
            float u = Mathf.Min(wallDistance - Lift, wallDistance - Clearance - maxU);
            float v = floorCorner
                ? Mathf.Max(0f, Clearance - minV)
                : Mathf.Min(ceiling - Lift, ceiling - Clearance - maxV);
            return new Vector2(u, v);
        }

        // 벽에 붙어 머리를 위(0도)에서 옆(90도)까지 돌릴 때, 몸통이 바닥·천장에 닿지 않는 기준점 높이 범위. reversed면 아래로 향한다.
        public static Vector2 WallTurnRange(float ceiling, bool reversed)
        {
            float low = float.MinValue;
            float high = float.MaxValue;
            for (float angle = 0f; angle <= 90.01f; angle += 15f)
            {
                float radians = angle * Mathf.Deg2Rad;
                float cos = Mathf.Cos(radians);
                float sin = Mathf.Sin(radians);
                float min = float.MaxValue;
                float max = float.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i & 1) == 0 ? MinX : MaxX;
                    float z = (i & 2) == 0 ? BackZ : FrontZ;
                    if (reversed)
                    {
                        z = -z;
                    }

                    float vertical = z * cos - x * sin;
                    min = Mathf.Min(min, vertical);
                    max = Mathf.Max(max, vertical);
                }

                low = Mathf.Max(low, Clearance - min);
                high = Mathf.Min(high, ceiling - Clearance - max);
            }

            return new Vector2(low, high);
        }

        // 외곽선 안을 상자 네 개로 채워 보고, 테두리 꼭짓점마다 좌우 두 줄로 작은 구를 짚는다.
        // 구 반지름은 표면 간격보다 작아서 붙어 갈 바닥·벽·천장 자체에는 걸리지 않는다.
        public static bool IsBlocked(Vector3 origin, Quaternion rotation)
        {
            float radius = Clearance * 0.7f;
            foreach (Box box in _innerBoxes)
            {
                Vector3 center = new Vector3(
                    (MinX + MaxX) * 0.5f,
                    (box.Bottom + box.Top) * 0.5f,
                    (box.Back + box.Front) * 0.5f
                );
                Vector3 half =
                    new Vector3(
                        (MaxX - MinX) * 0.5f,
                        (box.Top - box.Bottom) * 0.5f,
                        (box.Front - box.Back) * 0.5f
                    )
                    - Vector3.one * Clearance;
                if (
                    Physics.CheckBox(
                        origin + rotation * center,
                        half,
                        rotation,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    return true;
                }
            }

            for (int i = 0; i < SectionHull.Length; i++)
            {
                Vector2 point = SectionHull[i];
                for (int row = 0; row < 2; row++)
                {
                    float x = row == 0 ? MinX : MaxX;
                    Vector3 world = origin + rotation * new Vector3(x, point.y, point.x);
                    if (
                        Physics.CheckSphere(
                            world,
                            radius,
                            Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore
                        )
                    )
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // 외곽선 안을 채우는 상자 네 개(z 뒤·앞, y 아래·위). 테두리 점 사이로 얇은 들보·배관이 빠지지 않게 한다.
        private struct Box
        {
            public float Back;
            public float Front;
            public float Bottom;
            public float Top;
        }

        private static readonly Box[] _innerBoxes =
        {
            new Box
            {
                Back = -1.0f,
                Front = 0.6f,
                Bottom = 0.35f,
                Top = 1.6f,
            },
            new Box
            {
                Back = -1.55f,
                Front = -1.0f,
                Bottom = 0.6f,
                Top = 1.1f,
            },
            new Box
            {
                Back = 0.6f,
                Front = 1.2f,
                Bottom = 0.3f,
                Top = 0.85f,
            },
            new Box
            {
                Back = -0.9f,
                Front = -0.1f,
                Bottom = 1.6f,
                Top = 1.95f,
            },
        };

        // 천장에 매달려 어느 방향으로든 돌 수 있는지(몸통 상자를 45도마다 여덟 방향으로 돌려 본다).
        public static bool IsCeilingSpotClear(Vector3 origin)
        {
            Vector3 center = new Vector3(0f, (BottomY + TopY) * 0.5f, (BackZ + FrontZ) * 0.5f);
            Vector3 half =
                new Vector3((MaxX - MinX) * 0.5f, (TopY - BottomY) * 0.5f, (FrontZ - BackZ) * 0.5f)
                - Vector3.one * (Clearance * 0.5f);
            for (int i = 0; i < 8; i++)
            {
                Quaternion rotation = Quaternion.LookRotation(
                    Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward,
                    Vector3.down
                );
                if (
                    Physics.CheckBox(
                        origin + rotation * center,
                        half,
                        rotation,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    return false;
                }
            }

            return true;
        }
    }

    // SpiderCrab 전용 표면 경로망(S15P31E107-582). 서버가 판 시작 뒤 여러 프레임에 나눠 만든다. 공용 NavMesh는 읽기만 한다.
    // - 천장 칸: NavMesh 위 0.5 m 간격. 매달린 몸통이 어느 방향으로든 돌 수 있고, 몸통 아래가 HeadSpace 이상인 천장만.
    //   PlayerSpace보다 낮으면 낮은 칸(Node.Low)이다.
    // - 벽 칸: 곧은 벽을 따라 0.5 m 간격의 "기둥". 몸을 옆으로 눕혀 벽을 따라가는 높이(레인)는 플레이어 머리 위로 잡고,
    //   천장이 낮아 안 되면 천장 바로 아래로 잡아 낮은 칸으로 둔다.
    // - 바닥 칸: 기둥마다 벽을 보고 서는 바닥 자리. 여기서만 바닥 ↔ 벽 ↔ 천장을 오간다.
    // 같은 방·복도 안에서만 이어진다(문틀을 넘는 볼록 모서리는 없다). 다른 방은 바닥으로 내려가 기존 NavMesh로 간다.
    public sealed class SpiderCrabSurfaceNav
    {
        public enum Kind : byte
        {
            Floor,
            Wall,
            Ceiling,
        }

        public struct Node
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Kind Kind;
            public int Column;
            public int Island;

            // 몸통 아래가 PlayerSpace보다 낮다(서 있는 플레이어 머리 높이에 걸린다).
            public bool Low;
        }

        public struct Column
        {
            public Vector3 Anchor;
            public Vector3 Normal;
            public Vector3 Along;
            public float Distance;
            public float Ceiling;
            public float LaneHeight;
            public float TurnUp;
            public float TurnDown;
            public bool CanTurnUp;
            public bool CanTurnDown;

            // 이 기둥에서 레인 진행 방향을 뒤집을 때(머리를 위·아래로 거쳐 벽 위에서 반 바퀴) 몸통이 옆 문틀·벽에 닿지 않는지.
            public bool TurnClearUp;
            public bool TurnClearDown;
            public int FloorNode;
            public int WallNode;
            public int CeilingNode;
        }

        public struct Edge
        {
            public int To;
            public float Cost;
        }

        private const float Cell = 0.5f;
        private const float MinCeiling = 3.6f;
        private const float MaxCeiling = 5.2f;
        private const float AnchorMin = 0.85f;
        private const float AnchorMax = 1.7f;
        private const float AnchorBest = 1.2f;
        private const float LaneHalfWidth = 0.83f;
        private const int WorkPerYield = 300;

        private readonly List<Node> _nodes = new List<Node>();
        private readonly List<List<Edge>> _edges = new List<List<Edge>>();
        private readonly List<Column> _columns = new List<Column>();
        private readonly Dictionary<(int, int, int), int> _ceilingCells =
            new Dictionary<(int, int, int), int>();
        private readonly Dictionary<(int, int, int, int), int> _columnKeys =
            new Dictionary<(int, int, int, int), int>();

        public bool Ready { get; private set; }
        public int NodeCount => _nodes.Count;
        public int ColumnCount => _columns.Count;
        public int CeilingCount { get; private set; }
        public int LowCount { get; private set; }
        public int LaneCount { get; private set; }
        public int ClimbCount { get; private set; }
        public int CeilingLinkCount { get; private set; }
        public float BuildSeconds { get; private set; }

        public Node this[int index] => _nodes[index];

        public IReadOnlyList<Edge> EdgesOf(int index) => _edges[index];

        public Column ColumnAt(int index) => _columns[index];

        // 판 시작 뒤 서버에서 코루틴으로 돈다. 한 프레임에 WorkPerYield개씩 처리한다.
        public IEnumerator Build()
        {
            float started = Time.realtimeSinceStartup;
            Ready = false;
            _nodes.Clear();
            _edges.Clear();
            _columns.Clear();
            _ceilingCells.Clear();
            _columnKeys.Clear();
            LowCount = 0;

            List<Vector3> floor = SampleFloor();
            yield return null;

            int work = 0;
            var columnCandidates =
                new Dictionary<
                    (int, int, int, int),
                    (Vector3 Anchor, Vector3 Normal, float Distance, float Ceiling)
                >();
            foreach (Vector3 point in floor)
            {
                if (++work % WorkPerYield == 0)
                {
                    yield return null;
                }

                if (!MeasureCeiling(point, out float ceiling))
                {
                    continue;
                }

                TryAddCeilingCell(point, ceiling);
                for (int d = 0; d < 4; d++)
                {
                    Vector3 direction = Quaternion.Euler(0f, 90f * d, 0f) * Vector3.forward;
                    if (
                        !MeasureWall(
                            point,
                            direction,
                            ceiling,
                            out float distance,
                            out Vector3 normal,
                            out Vector3 hit
                        )
                    )
                    {
                        continue;
                    }

                    Vector3 along = Vector3.Cross(Vector3.up, normal);
                    var key = (
                        d,
                        Mathf.RoundToInt(Vector3.Dot(hit, normal) * 20f),
                        Mathf.RoundToInt(Vector3.Dot(point, along) / Cell),
                        Mathf.RoundToInt(point.y)
                    );
                    if (
                        !columnCandidates.TryGetValue(key, out var existing)
                        || Mathf.Abs(distance - AnchorBest)
                            < Mathf.Abs(existing.Distance - AnchorBest)
                    )
                    {
                        columnCandidates[key] = (point, normal, distance, ceiling);
                    }
                }
            }

            CeilingCount = _nodes.Count;
            foreach (var pair in columnCandidates)
            {
                if (++work % (WorkPerYield / 10) == 0)
                {
                    yield return null;
                }

                TryAddColumn(
                    pair.Key,
                    pair.Value.Anchor,
                    pair.Value.Normal,
                    pair.Value.Distance,
                    pair.Value.Ceiling
                );
            }

            LinkCeiling();
            yield return null;
            LinkLanes();
            yield return null;
            AssignIslands();
            BuildSeconds = Time.realtimeSinceStartup - started;
            Ready = true;
            Debug.Log(
                $"[SpiderCrabSurfaceNav] 천장 {CeilingCount}칸, 낮은 칸 {LowCount}개(천장·벽), 기둥 {ColumnCount}개(벽 레인 {LaneCount}, 오르기 {ClimbCount}, 천장 연결 {CeilingLinkCount}), {BuildSeconds:F1}초"
            );
        }

        // NavMesh 위를 0.5 m 격자로 짚는다(바닥 층별).
        private static List<Vector3> SampleFloor()
        {
            NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
            var points = new List<Vector3>();
            var seen = new HashSet<(int, int, int)>();
            int[] indices = triangulation.indices;
            Vector3[] vertices = triangulation.vertices;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]];
                Vector3 b = vertices[indices[i + 1]];
                Vector3 c = vertices[indices[i + 2]];
                Vector3 min = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 max = Vector3.Max(a, Vector3.Max(b, c));
                float y = (a.y + b.y + c.y) / 3f;
                for (float x = Mathf.Floor(min.x / Cell) * Cell; x <= max.x; x += Cell)
                {
                    for (float z = Mathf.Floor(min.z / Cell) * Cell; z <= max.z; z += Cell)
                    {
                        var key = (
                            Mathf.RoundToInt(x / Cell),
                            Mathf.RoundToInt(y),
                            Mathf.RoundToInt(z / Cell)
                        );
                        if (seen.Contains(key))
                        {
                            continue;
                        }

                        if (
                            NavMesh.SamplePosition(
                                new Vector3(x, y, z),
                                out NavMeshHit hit,
                                0.3f,
                                NavMesh.AllAreas
                            )
                            && Mathf.Abs(hit.position.x - x) < Cell * 0.51f
                            && Mathf.Abs(hit.position.z - z) < Cell * 0.51f
                        )
                        {
                            seen.Add(key);
                            points.Add(new Vector3(x, hit.position.y, z));
                        }
                    }
                }
            }

            return points;
        }

        private static bool MeasureCeiling(Vector3 floor, out float height)
        {
            height = 0f;
            if (
                !Physics.Raycast(
                    floor + Vector3.up * 0.3f,
                    Vector3.up,
                    out RaycastHit hit,
                    MaxCeiling,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                || hit.normal.y > -0.95f
            )
            {
                return false;
            }

            height = hit.distance + 0.3f;
            return height >= MinCeiling && height <= MaxCeiling;
        }

        // 천장 칸: 매달린 몸통 아래가 HeadSpace 이상이고, 어느 방향으로든 돌 수 있어야 한다.
        private void TryAddCeilingCell(Vector3 floor, float ceiling)
        {
            float below =
                ceiling - SpiderCrabBody.Lift - SpiderCrabBody.TopY - SpiderCrabBody.SwayReach;
            if (below < SpiderCrabBody.HeadSpace)
            {
                return;
            }

            Vector3 origin = floor + Vector3.up * (ceiling - SpiderCrabBody.Lift);
            if (!SpiderCrabBody.IsCeilingSpotClear(origin))
            {
                return;
            }

            var key = (
                Mathf.RoundToInt(floor.x / Cell),
                Mathf.RoundToInt(floor.y),
                Mathf.RoundToInt(floor.z / Cell)
            );
            _ceilingCells[key] = AddNode(
                origin,
                Vector3.down,
                Kind.Ceiling,
                -1,
                below < SpiderCrabBody.PlayerSpace
            );
        }

        // 바닥 근처를 피해(걸레받이) 1 m·가운데·천장 아래에서 같은 평면 벽이 이어지는지 본다.
        private static bool MeasureWall(
            Vector3 floor,
            Vector3 direction,
            float ceiling,
            out float distance,
            out Vector3 normal,
            out Vector3 point
        )
        {
            distance = 0f;
            normal = Vector3.zero;
            point = Vector3.zero;
            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < 3; i++)
            {
                float height = ceiling * 0.5f + 0.25f;
                if (i == 0)
                {
                    height = 1f;
                }
                else if (i == 2)
                {
                    height = ceiling - 0.5f;
                }

                if (
                    !Physics.Raycast(
                        floor + Vector3.up * height,
                        direction,
                        out RaycastHit hit,
                        AnchorMax + 0.1f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                    || Mathf.Abs(hit.normal.y) > 0.05f
                    || Vector3.Dot(hit.normal, -direction) < 0.98f
                )
                {
                    return false;
                }

                min = Mathf.Min(min, hit.distance);
                max = Mathf.Max(max, hit.distance);
                normal += hit.normal;
                point = hit.point;
            }

            if (max - min > 0.05f || min < AnchorMin || min > AnchorMax)
            {
                return false;
            }

            normal.y = 0f;
            normal.Normalize();
            distance = min;
            point.y = floor.y;
            return true;
        }

        // 기둥: 바닥 자리(벽을 보고 섬) · 벽 레인 자리 · (되면) 천장 연결. 오르내림 경로 전체에서 몸통이 막히지 않아야 쓴다.
        private void TryAddColumn(
            (int, int, int, int) key,
            Vector3 anchor,
            Vector3 normal,
            float distance,
            float ceiling
        )
        {
            var column = new Column
            {
                Anchor = anchor,
                Normal = normal,
                Along = Vector3.Cross(Vector3.up, normal),
                Distance = distance,
                Ceiling = ceiling,
                FloorNode = -1,
                WallNode = -1,
                CeilingNode = -1,
            };

            // 벽을 따라 옆으로 가는 높이: 몸통 아래가 플레이어 머리보다 위, 위는 천장 아래.
            // 천장이 낮아 플레이어 머리 위로 못 잡으면 천장 바로 아래(몸통 아래가 HeadSpace 이상)로 잡고 낮은 칸으로 둔다.
            float laneLow = SpiderCrabBody.PlayerSpace + LaneHalfWidth + SpiderCrabBody.Clearance;
            float laneHigh = ceiling - LaneHalfWidth - SpiderCrabBody.Clearance;
            bool low = laneLow > laneHigh;
            if (low)
            {
                laneLow = Mathf.Max(
                    SpiderCrabBody.HeadSpace + LaneHalfWidth + SpiderCrabBody.Clearance,
                    laneHigh
                );
            }
            Vector2 turnUp = SpiderCrabBody.WallTurnRange(ceiling, false);
            Vector2 turnDown = SpiderCrabBody.WallTurnRange(ceiling, true);
            float climbTop = SpiderCrabBody.CornerPose(90f, false, true, distance, ceiling).y;
            float descendBottom = SpiderCrabBody.CornerPose(90f, true, true, distance, ceiling).y;
            if (laneLow > laneHigh)
            {
                return;
            }

            // 레인은 플레이어 머리 위 가장 낮은 높이로 둔다. 몸을 위·아래 ↔ 옆으로 돌릴 수 있는 높이에 가까워 벽에서 오르내리는 길이 짧다.
            column.LaneHeight = laneLow;
            column.TurnUp = Mathf.Clamp(column.LaneHeight, Mathf.Max(turnUp.x, climbTop), turnUp.y);
            column.TurnDown = Mathf.Clamp(
                column.LaneHeight,
                Mathf.Max(turnDown.x, descendBottom),
                turnDown.y
            );
            column.CanTurnUp = turnUp.x <= turnUp.y && column.TurnUp >= climbTop - 0.01f;
            column.CanTurnDown =
                turnDown.x <= turnDown.y && column.TurnDown >= descendBottom - 0.01f;

            // 레인 칸은 레인 자세(몸을 옆으로 눕혀 벽을 따라감)만 들어가면 둔다. 바닥·천장 연결은 따로 검사한다.
            // 들보·배관 옆처럼 머리를 세울 수는 없어도 옆으로는 지나갈 수 있는 자리에서 레인이 끊기지 않게 한다.
            if (
                SpiderCrabBody.IsBlocked(
                    SpiderCrabSurfaceMotion.LanePoint(column),
                    SpiderCrabSurfaceMotion.LaneRotation(column, 1f)
                )
            )
            {
                return;
            }

            int index = _columns.Count;
            column.WallNode = AddNode(
                SpiderCrabSurfaceMotion.LanePoint(column),
                normal,
                Kind.Wall,
                index,
                low
            );
            LaneCount++;
            column.TurnClearUp = column.CanTurnUp && IsTurnClear(column, true);
            column.TurnClearDown = column.CanTurnDown && IsTurnClear(column, false);
            _columns.Add(column);
            _columnKeys[key] = index;

            if (!column.CanTurnUp || !column.CanTurnDown)
            {
                return;
            }

            var keys = new List<SpiderCrabSurfaceMotion.Key>();
            SpiderCrabSurfaceMotion.Climb(column, keys);
            bool climbClear = IsClear(keys);
            keys.Clear();
            SpiderCrabSurfaceMotion.Descend(column, keys);
            climbClear &= IsClear(keys) && IsOnFloor(keys[keys.Count - 1].Position);
            climbClear &= IsOnFloor(SpiderCrabSurfaceMotion.FloorStart(column));
            if (!climbClear)
            {
                return;
            }

            column.FloorNode = AddNode(
                SpiderCrabSurfaceMotion.FloorStart(column),
                Vector3.up,
                Kind.Floor,
                index
            );
            ClimbCount++;
            Connect(column.FloorNode, column.WallNode, 4f);
            _columns[index] = column;
        }

        // 레인 방향(+) → 머리 위(아래) → 레인 방향(-)으로 벽 위에서 반 바퀴 도는 동안 15도마다 몸통이 막히지 않는지.
        private static bool IsTurnClear(Column column, bool viaUp)
        {
            Vector3 point = SpiderCrabSurfaceMotion.WallPoint(
                column,
                viaUp ? column.TurnUp : column.TurnDown
            );
            Quaternion from = SpiderCrabSurfaceMotion.LaneRotation(column, 1f);
            Quaternion middle = Quaternion.LookRotation(
                viaUp ? Vector3.up : Vector3.down,
                column.Normal
            );
            Quaternion to = SpiderCrabSurfaceMotion.LaneRotation(column, -1f);
            for (int step = 0; step <= 12; step++)
            {
                float t = step / 12f;
                Quaternion rotation =
                    t < 0.5f
                        ? Quaternion.Slerp(from, middle, t * 2f)
                        : Quaternion.Slerp(middle, to, t * 2f - 1f);
                if (SpiderCrabBody.IsBlocked(point, rotation))
                {
                    return false;
                }
            }

            return true;
        }

        // 오르기 시작·착지 자리가 NavMesh 위여야 MonsterBrain이 바로 이어서 걸을 수 있다.
        private static bool IsOnFloor(Vector3 point)
        {
            return NavMesh.SamplePosition(point, out NavMeshHit hit, 0.3f, NavMesh.AllAreas)
                && Mathf.Abs(hit.position.y - point.y) < 0.2f;
        }

        private static bool IsClear(List<SpiderCrabSurfaceMotion.Key> keys)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (SpiderCrabBody.IsBlocked(keys[i].Position, keys[i].Rotation))
                {
                    return false;
                }
            }

            return true;
        }

        private int AddNode(
            Vector3 position,
            Vector3 normal,
            Kind kind,
            int column,
            bool low = false
        )
        {
            if (low)
            {
                LowCount++;
            }

            _nodes.Add(
                new Node
                {
                    Position = position,
                    Normal = normal,
                    Kind = kind,
                    Column = column,
                    Island = -1,
                    Low = low,
                }
            );
            _edges.Add(new List<Edge>());
            return _nodes.Count - 1;
        }

        private void Connect(int a, int b, float extra = 0f)
        {
            float cost = Vector3.Distance(_nodes[a].Position, _nodes[b].Position) + extra;
            _edges[a].Add(new Edge { To = b, Cost = cost });
            _edges[b].Add(new Edge { To = a, Cost = cost });
        }

        // 천장 칸끼리(8방향, 높이 차 10 cm 이내), 벽 기둥 ↔ 천장(벽·천장 모서리를 넘은 자리에서 가장 가까운 천장 칸).
        private void LinkCeiling()
        {
            foreach (var pair in _ceilingCells)
            {
                (int x, int y, int z) = pair.Key;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = 0; dz <= 1; dz++)
                    {
                        if ((dz == 0 && dx <= 0))
                        {
                            continue;
                        }

                        if (
                            _ceilingCells.TryGetValue((x + dx, y, z + dz), out int other)
                            && Mathf.Abs(_nodes[other].Position.y - _nodes[pair.Value].Position.y)
                                < 0.1f
                        )
                        {
                            Connect(pair.Value, other);
                        }
                    }
                }
            }

            for (int i = 0; i < _columns.Count; i++)
            {
                Column column = _columns[i];
                if (!column.CanTurnUp || !column.CanTurnDown)
                {
                    continue;
                }

                // 벽·천장 모서리를 넘은 자리에서 1.2 m 안의 가장 가까운 천장 칸(어느 방향으로든 돌 수 있는 칸)으로 잇는다.
                Vector3 end = SpiderCrabSurfaceMotion.CeilingEntry(column);
                int cell = NearestCeilingCell(end, Mathf.RoundToInt(column.Anchor.y), 1.2f);
                if (cell < 0)
                {
                    continue;
                }

                // 레인 ↔ 천장 오르내림 전체에서 몸통이 막히지 않아야 잇는다.
                var keys = new List<SpiderCrabSurfaceMotion.Key>();
                SpiderCrabSurfaceMotion.LaneToCeiling(column, keys);
                bool clear = IsClear(keys);
                keys.Clear();
                SpiderCrabSurfaceMotion.CeilingToLane(column, keys);
                if (!clear || !IsClear(keys))
                {
                    continue;
                }

                column.CeilingNode = cell;
                _columns[i] = column;
                Connect(column.WallNode, cell, 4f);
                CeilingLinkCount++;
            }
        }

        private int NearestCeilingCell(Vector3 point, int level, float radius)
        {
            int best = -1;
            float bestDistance = radius;
            int reach = Mathf.CeilToInt(radius / Cell);
            int cx = Mathf.RoundToInt(point.x / Cell);
            int cz = Mathf.RoundToInt(point.z / Cell);
            for (int dx = -reach; dx <= reach; dx++)
            {
                for (int dz = -reach; dz <= reach; dz++)
                {
                    if (!_ceilingCells.TryGetValue((cx + dx, level, cz + dz), out int cell))
                    {
                        continue;
                    }

                    float distance = Vector3.Distance(_nodes[cell].Position, point);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = cell;
                    }
                }
            }

            return best;
        }

        // 같은 벽 평면에서 이웃한 기둥의 레인끼리 잇는다. 사이에 몸통이 지나갈 공간이 있어야 한다.
        private void LinkLanes()
        {
            foreach (var pair in _columnKeys)
            {
                (int d, int plane, int along, int level) = pair.Key;
                if (!_columnKeys.TryGetValue((d, plane, along + 1, level), out int next))
                {
                    continue;
                }

                Column a = _columns[pair.Value];
                Column b = _columns[next];
                if (Mathf.Abs(a.LaneHeight - b.LaneHeight) > 0.3f)
                {
                    continue;
                }

                Vector3 from = _nodes[a.WallNode].Position;
                Vector3 to = _nodes[b.WallNode].Position;
                Quaternion rotation = Quaternion.LookRotation((to - from).normalized, a.Normal);
                if (SpiderCrabBody.IsBlocked((from + to) * 0.5f, rotation))
                {
                    continue;
                }

                Connect(a.WallNode, b.WallNode);
            }
        }

        private void AssignIslands()
        {
            int island = 0;
            var queue = new Queue<int>();
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].Island >= 0)
                {
                    continue;
                }

                SetIsland(i, island);
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    foreach (Edge edge in _edges[current])
                    {
                        if (_nodes[edge.To].Island < 0)
                        {
                            SetIsland(edge.To, island);
                            queue.Enqueue(edge.To);
                        }
                    }
                }

                island++;
            }
        }

        private void SetIsland(int index, int island)
        {
            Node node = _nodes[index];
            node.Island = island;
            _nodes[index] = node;
        }

        // 루트 가까이(radius 안)에서 벽을 오를 수 있는 바닥 자리.
        public int FindFloorNode(Vector3 position, float radius)
        {
            int best = -1;
            float bestDistance = radius * radius;
            for (int i = 0; i < _columns.Count; i++)
            {
                int node = _columns[i].FloorNode;
                if (node < 0 || Mathf.Abs(_nodes[node].Position.y - position.y) > 0.5f)
                {
                    continue;
                }

                float distance = (_nodes[node].Position - position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = node;
                }
            }

            return best;
        }

        // 같은 섬에서 position에 가장 가까운 칸(kind로 거르면 그 종류만).
        public int FindNearest(Vector3 position, int island, Kind? kind = null)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _nodes.Count; i++)
            {
                Node node = _nodes[i];
                if (node.Island != island || (kind.HasValue && node.Kind != kind.Value))
                {
                    continue;
                }

                Vector3 offset = node.Position - position;
                offset.y *= 0.3f;
                float distance = offset.sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        // A*. 경로가 없으면 false. stopAtFloor면 goal 대신 가장 가까운 바닥 자리까지(Dijkstra).
        public bool FindPath(int start, int goal, List<int> path, bool stopAtFloor = false)
        {
            path.Clear();
            if (start < 0 || (!stopAtFloor && goal < 0))
            {
                return false;
            }

            var cost = new Dictionary<int, float> { [start] = 0f };
            var from = new Dictionary<int, int>();
            var open = new SortedSet<(float, int)> { (Heuristic(start, goal, stopAtFloor), start) };
            var closed = new HashSet<int>();
            while (open.Count > 0)
            {
                var first = open.Min;
                open.Remove(first);
                int current = first.Item2;
                if (!closed.Add(current))
                {
                    continue;
                }

                if (
                    stopAtFloor
                        ? (_nodes[current].Kind == Kind.Floor && current != start)
                        : current == goal
                )
                {
                    path.Add(current);
                    while (from.TryGetValue(current, out int previous))
                    {
                        current = previous;
                        path.Add(current);
                    }

                    path.Reverse();
                    return true;
                }

                foreach (Edge edge in _edges[current])
                {
                    // 바닥 자리는 출발·도착으로만 쓴다(바닥 자리를 거쳐 다른 기둥으로 가지 않는다).
                    if (_nodes[edge.To].Kind == Kind.Floor && !stopAtFloor && edge.To != goal)
                    {
                        continue;
                    }

                    float next = cost[current] + edge.Cost;
                    if (!cost.TryGetValue(edge.To, out float known) || next < known)
                    {
                        cost[edge.To] = next;
                        from[edge.To] = current;
                        open.Add((next + Heuristic(edge.To, goal, stopAtFloor), edge.To));
                    }
                }
            }

            return false;
        }

        private float Heuristic(int node, int goal, bool stopAtFloor)
        {
            return stopAtFloor
                ? 0f
                : Vector3.Distance(_nodes[node].Position, _nodes[goal].Position);
        }

        // 같은 섬에서 distance 범위 안의 무작위 칸(천장을 더 자주).
        public int RandomNode(
            int island,
            Vector3 from,
            float minDistance,
            float maxDistance,
            float ceilingChance
        )
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int index = Random.Range(0, _nodes.Count);
                Node node = _nodes[index];
                if (node.Island != island || node.Kind == Kind.Floor)
                {
                    continue;
                }

                bool wantCeiling = Random.value < ceilingChance;
                if (wantCeiling != (node.Kind == Kind.Ceiling) && attempt < 30)
                {
                    continue;
                }

                float distance = Vector3.Distance(node.Position, from);
                if (distance >= minDistance && distance <= maxDistance)
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
