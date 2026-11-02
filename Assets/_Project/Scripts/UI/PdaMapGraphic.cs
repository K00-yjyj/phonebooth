using System.Collections.Generic;
using FactoryEscape.Telephone;
using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class PdaBoothMarker
    {
        public int Floor;
        public Vector3 Position;
        public BoothState State;
        public string RoomId;

        // 내가 수화기를 든 부스.
        public bool Mine;
        public bool Repair;
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PdaMapGraphic : UnityEngine.UI.MaskableGraphic
    {
        private static readonly Color _green = new Color(0.33f, 1f, 0.63f);
        private static readonly Color _amber = new Color(1f, 0.78f, 0.28f);
        private static readonly Color _red = new Color(1f, 0.24f, 0.18f);
        private static readonly Color _orange = new Color32(255, 150, 60, 255);
        internal static Color EscapeColor => new Color32(255, 64, 48, 255);
        private PdaMapSource _source;
        private IReadOnlyList<PdaBoothMarker> _booths;
        private IReadOnlyList<PdaMissionMarker> _missions;
        private readonly List<Vector2> _missionPoints = new();
        private int _floor;
        private Vector3 _playerPosition;
        private Vector3 _playerForward;
        private int _playerFloor;
        private bool _located;
        private Rect _world;
        private float _scale;

        public void Show(
            PdaMapSource source,
            IReadOnlyList<PdaBoothMarker> booths,
            int floor,
            Vector3 playerPosition,
            Vector3 playerForward,
            int playerFloor,
            bool located,
            IReadOnlyList<PdaMissionMarker> missions = null
        )
        {
            _source = source;
            _booths = booths;
            _missions = missions;
            _floor = floor;
            _playerPosition = playerPosition;
            _playerForward = playerForward;
            _playerFloor = playerFloor;
            _located = located;
            FindBounds();
            PlaceMissionMarkers();
            SetVerticesDirty();
        }

        public Vector2 Project(Vector2 position)
        {
            return rectTransform.rect.center + (position - _world.center) * _scale;
        }

        public Vector2 MissionPoint(Vector3 position)
        {
            for (int index = 0; _missions != null && index < _missions.Count; index++)
            {
                if (_missions[index].Floor == _floor && _missions[index].Position == position)
                {
                    return _missionPoints[index];
                }
            }
            return ClampMissionPoint(Project(new Vector2(position.x, position.z)));
        }

        private Vector2 ClampMissionPoint(Vector2 point)
        {
            Rect bounds = rectTransform.rect;
            point.x = Mathf.Clamp(point.x, bounds.xMin + 38f, bounds.xMax - 38f);
            point.y = Mathf.Clamp(point.y, bounds.yMin + 60f, bounds.yMax - 36f);
            return point;
        }

        private void PlaceMissionMarkers()
        {
            _missionPoints.Clear();
            if (_missions == null)
            {
                return;
            }
            for (int index = 0; index < _missions.Count; index++)
            {
                var mission = _missions[index];
                Vector2 anchor = Project(new Vector2(mission.Position.x, mission.Position.z));
                Vector2 point = ClampMissionPoint(anchor);
                if (mission.Floor == _floor)
                {
                    for (int attempt = 0; attempt < 25; attempt++)
                    {
                        Vector2 offset = Vector2.zero;
                        if (attempt > 0)
                        {
                            float angle = (attempt - 1) % 8 * Mathf.PI / 4f;
                            float radius = ((attempt - 1) / 8 + 1) * 72f;
                            offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                        }
                        point = ClampMissionPoint(anchor + offset);
                        bool overlaps = false;
                        for (int other = 0; other < index; other++)
                        {
                            if (
                                _missions[other].Floor == _floor
                                && (point - _missionPoints[other]).sqrMagnitude < 68f * 68f
                            )
                            {
                                overlaps = true;
                                break;
                            }
                        }
                        if (!overlaps && _booths != null)
                        {
                            foreach (var booth in _booths)
                            {
                                Vector2 phone =
                                    Project(new Vector2(booth.Position.x, booth.Position.z))
                                    + Vector2.left * 28f;
                                if (Known(booth) && (point - phone).sqrMagnitude < 54f * 54f)
                                {
                                    overlaps = true;
                                    break;
                                }
                            }
                        }
                        if (!overlaps)
                        {
                            break;
                        }
                    }
                }
                _missionPoints.Add(point);
            }
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            if (_source == null)
            {
                return;
            }

            foreach (var room in _source.Rooms)
            {
                if (room.Floor != _floor || !room.Explored)
                {
                    continue;
                }

                Vector2 min = Project(room.Area.min);
                Vector2 max = Project(room.Area.max);
                Color roomColor = room.Shared ? _amber : _green;
                if (room.EscapeElevator)
                {
                    roomColor = EscapeColor;
                }
                Box(
                    mesh,
                    Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                    room.EscapeElevator
                        ? new Color(0.18f, 0.035f, 0.025f, 0.85f)
                        : new Color(0.04f, 0.22f, 0.12f, 0.65f)
                );
                Line(mesh, min, new Vector2(max.x, min.y), roomColor, 3f);
                Line(mesh, new Vector2(max.x, min.y), max, roomColor, 3f);
                Line(mesh, max, new Vector2(min.x, max.y), roomColor, 3f);
                Line(mesh, new Vector2(min.x, max.y), min, roomColor, 3f);
                if (room.LabelKey == "pdaStairs")
                {
                    Vector2 center = (min + max) * 0.5f;
                    for (int step = 0; step < 6; step++)
                    {
                        float y = center.y + 18f - step * 6f;
                        Line(
                            mesh,
                            new Vector2(center.x - 17f, y),
                            new Vector2(center.x + 17f, y),
                            roomColor,
                            1.5f
                        );
                    }
                }
            }

            foreach (var door in _source.Doors)
            {
                if (
                    door.Floor == _floor
                    && (_source.IsKnown(door.FirstRoom) || _source.IsKnown(door.SecondRoom))
                )
                {
                    Vector2 center = Project(door.Position);
                    Vector2 half = door.Vertical
                        ? new Vector2(3f, _scale)
                        : new Vector2(_scale, 3f);
                    Box(mesh, new Rect(center - half, half * 2f), new Color(0f, 0.065f, 0.03f, 1f));
                }
            }

            foreach (var room in _source.Rooms)
            {
                if (
                    room.Floor != _floor
                    || room.LabelKey != "pdaElevator"
                    || !IsElevatorKnown(room)
                )
                {
                    continue;
                }
                Vector2 center = Project(room.Area.center);
                if (room.EscapeElevator)
                {
                    DrawEscapeElevator(mesh, center);
                }
                else
                {
                    DrawElevator(mesh, center);
                }
            }

            if (_missions != null)
            {
                foreach (var mission in _missions)
                {
                    if (mission.Floor == _floor)
                    {
                        Vector2 anchor = Project(
                            new Vector2(mission.Position.x, mission.Position.z)
                        );
                        Vector2 point = MissionPoint(mission.Position);
                        if ((point - anchor).sqrMagnitude > 4f)
                        {
                            Line(mesh, anchor, point, new Color(0.33f, 1f, 0.63f, 0.55f), 1f);
                        }
                        PdaMissionIcon.Draw(
                            mesh,
                            mission.Kind,
                            point,
                            20f,
                            mission.Completed,
                            true,
                            false
                        );
                    }
                }
            }

            if (_booths == null)
            {
                return;
            }

            foreach (var booth in _booths)
            {
                if (!Known(booth))
                {
                    continue;
                }

                Vector2 center =
                    Project(new Vector2(booth.Position.x, booth.Position.z))
                    + new Vector2(-28f, 0f);
                // 걸 수 있는 부스는 주황, 누가 쓰거나 통화 중이면 빨강, 내가 든 부스는 노랑.
                Color tint = booth.State == BoothState.Idle ? _orange : _red;
                if (booth.Mine)
                {
                    tint = _amber;
                }
                if (booth.State == BoothState.Ringing)
                {
                    tint = Color.Lerp(_red, _amber, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
                }
                if (booth.Repair)
                {
                    tint = booth.Mine ? _amber : new Color(0.45f, 1f, 0.68f);
                    tint.a = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f ? 1f : 0.28f;
                }

                DrawTelephone(mesh, center, tint);
            }
            if (_located && _playerFloor == _floor)
            {
                Vector2 center = Project(new Vector2(_playerPosition.x, _playerPosition.z));
                Vector2 direction = new Vector2(_playerForward.x, _playerForward.z).normalized;
                if (direction.sqrMagnitude < 0.01f)
                {
                    direction = Vector2.up;
                }
                DrawPlayer(mesh, center, direction, rectTransform.rect);
            }
        }

        private static void DrawTelephone(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            Color tint
        )
        {
            Vector2 min = center - Vector2.one * 17.5f;
            Vector2 max = center + Vector2.one * 17.5f;
            Color background = new Color(0.015f, 0.04f, 0.025f);
            Box(mesh, new Rect(min, max - min), background);
            Line(mesh, min, new Vector2(max.x, min.y), tint, 2.5f);
            Line(mesh, new Vector2(max.x, min.y), max, tint, 2.5f);
            Line(mesh, max, new Vector2(min.x, max.y), tint, 2.5f);
            Line(mesh, new Vector2(min.x, max.y), min, tint, 2.5f);

            for (int segment = 0; segment < 12; segment++)
            {
                float angle = segment * Mathf.PI / 12f;
                float next = (segment + 1) * Mathf.PI / 12f;
                int vertex = mesh.currentVertCount;
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(angle) * 12f, 3f + Mathf.Sin(angle) * 9f),
                    tint,
                    Vector2.zero
                );
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(angle) * 8f, 3f + Mathf.Sin(angle) * 4f),
                    tint,
                    Vector2.up
                );
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(next) * 8f, 3f + Mathf.Sin(next) * 4f),
                    tint,
                    Vector2.one
                );
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(next) * 12f, 3f + Mathf.Sin(next) * 9f),
                    tint,
                    Vector2.right
                );
                mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
                mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
            }
            Box(mesh, new Rect(center + new Vector2(-15f, 0f), new Vector2(7f, 6f)), tint);
            Box(mesh, new Rect(center + new Vector2(8f, 0f), new Vector2(7f, 6f)), tint);

            int start = mesh.currentVertCount;
            mesh.AddVert(center + new Vector2(-13f, -13f), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-9f, -2f), tint, Vector2.up);
            mesh.AddVert(center + new Vector2(9f, -2f), tint, Vector2.one);
            mesh.AddVert(center + new Vector2(13f, -13f), tint, Vector2.right);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    Vector2 key = center + new Vector2(-5f + column * 5f, -5f - row * 4f);
                    Box(mesh, new Rect(key - Vector2.one * 1.2f, Vector2.one * 2.4f), background);
                }
            }
        }

        private static void DrawPlayer(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            Vector2 direction,
            Rect bounds
        )
        {
            const int Segments = 20;
            float facing = Mathf.Atan2(direction.y, direction.x);
            float halfAngle = 42f * Mathf.Deg2Rad;
            int start = mesh.currentVertCount;
            mesh.AddVert(center, new Color(0.64f, 1f, 0.85f, 0.4f), Vector2.zero);
            for (int segment = 0; segment <= Segments; segment++)
            {
                float angle = facing - halfAngle + 2f * halfAngle * segment / Segments;
                Vector2 edge = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 80f;
                edge.x = Mathf.Clamp(edge.x, bounds.xMin, bounds.xMax);
                edge.y = Mathf.Clamp(edge.y, bounds.yMin, bounds.yMax);
                mesh.AddVert(edge, new Color(0.64f, 1f, 0.85f, 0f), Vector2.zero);
                if (segment > 0)
                {
                    mesh.AddTriangle(start, start + segment, start + segment + 1);
                }
            }
            Vector2 side = new Vector2(-direction.y, direction.x);
            int arrow = mesh.currentVertCount;
            Color white = new Color(0.9f, 1f, 0.95f);
            mesh.AddVert(center + direction * 16f, white, Vector2.zero);
            mesh.AddVert(center - direction * 10f + side * 10f, white, Vector2.zero);
            mesh.AddVert(center - direction * 10f - side * 10f, white, Vector2.zero);
            mesh.AddTriangle(arrow, arrow + 1, arrow + 2);
        }

        private static void DrawElevator(UnityEngine.UI.VertexHelper mesh, Vector2 center)
        {
            var tint = new Color(0.54f, 1f, 0.73f);
            Vector2 min = center - new Vector2(21f, 23f);
            Vector2 max = center + new Vector2(21f, 23f);
            Box(mesh, Rect.MinMaxRect(min.x, min.y, max.x, max.y), new Color(0.015f, 0.07f, 0.04f));
            Line(mesh, min, new Vector2(max.x, min.y), tint, 2f);
            Line(mesh, new Vector2(max.x, min.y), max, tint, 2f);
            Line(mesh, max, new Vector2(min.x, max.y), tint, 2f);
            Line(mesh, new Vector2(min.x, max.y), min, tint, 2f);
            for (int arrow = 0; arrow < 2; arrow++)
            {
                Vector2 direction = arrow == 0 ? Vector2.up : Vector2.down;
                Vector2 origin = center + new Vector2(arrow == 0 ? -8f : 8f, 0f);
                Line(mesh, origin - direction * 10f, origin + direction * 10f, tint, 2.5f);
                Line(
                    mesh,
                    origin + direction * 10f,
                    origin + direction * 3f + Vector2.left * 5f,
                    tint,
                    2.5f
                );
                Line(
                    mesh,
                    origin + direction * 10f,
                    origin + direction * 3f + Vector2.right * 5f,
                    tint,
                    2.5f
                );
            }
        }

        private bool Known(PdaBoothMarker booth)
        {
            return booth.Floor == _floor
                && _source != null
                && (booth.Repair || _source.IsKnown(booth.RoomId));
        }

        private static void DrawEscapeElevator(UnityEngine.UI.VertexHelper mesh, Vector2 center)
        {
            Color glow = EscapeColor;
            for (int ring = 3; ring > 0; ring--)
            {
                Vector2 half = new Vector2(52f, 22f) + Vector2.one * ring * 3f;
                glow.a = 0.035f * (4 - ring);
                Box(mesh, new Rect(center - half, half * 2f), glow);
            }
            Box(
                mesh,
                new Rect(center - new Vector2(52f, 22f), new Vector2(104f, 44f)),
                new Color(0.01f, 0.012f, 0.01f)
            );
        }

        internal bool IsElevatorKnown(PdaRoom room)
        {
            if (room.Explored)
            {
                return true;
            }

            foreach (var door in _source.Doors)
            {
                if (
                    door.Floor == room.Floor
                    && (
                        (door.FirstRoom == room.Id && _source.IsKnown(door.SecondRoom))
                        || (door.SecondRoom == room.Id && _source.IsKnown(door.FirstRoom))
                    )
                )
                {
                    return true;
                }
            }

            return false;
        }

        private void FindBounds()
        {
            _world = new Rect(0f, 0f, 1f, 1f);
            bool first = true;
            foreach (var room in _source.Rooms)
            {
                if (room.Floor != _floor)
                {
                    continue;
                }
                _world = first
                    ? room.Area
                    : Rect.MinMaxRect(
                        Mathf.Min(_world.xMin, room.Area.xMin),
                        Mathf.Min(_world.yMin, room.Area.yMin),
                        Mathf.Max(_world.xMax, room.Area.xMax),
                        Mathf.Max(_world.yMax, room.Area.yMax)
                    );
                first = false;
            }

            _scale = Mathf.Min(
                (rectTransform.rect.width - 64f) / Mathf.Max(_world.width, 1f),
                (rectTransform.rect.height - 64f) / Mathf.Max(_world.height, 1f)
            );
        }

        private static void Box(UnityEngine.UI.VertexHelper mesh, Rect rect, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(rect.xMin, rect.yMin), tint, Vector2.zero);
            mesh.AddVert(new Vector2(rect.xMin, rect.yMax), tint, Vector2.up);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMax), tint, Vector2.one);
            mesh.AddVert(new Vector2(rect.xMax, rect.yMin), tint, Vector2.right);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private static void Line(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 start,
            Vector2 end,
            Color tint,
            float width
        )
        {
            Vector2 normal =
                new Vector2(-(end - start).y, (end - start).x).normalized * width * 0.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(start + normal, tint, Vector2.up);
            mesh.AddVert(end + normal, tint, Vector2.one);
            mesh.AddVert(end - normal, tint, Vector2.right);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
