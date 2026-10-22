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
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PdaMapGraphic : UnityEngine.UI.MaskableGraphic
    {
        private static readonly Color _green = new Color(0.33f, 1f, 0.63f);
        private static readonly Color _amber = new Color(1f, 0.78f, 0.28f);
        private static readonly Color _red = new Color(1f, 0.24f, 0.18f);
        private static readonly Color _blue = new Color(0.4f, 0.7f, 1f);
        private PdaMapSource _source;
        private IReadOnlyList<PdaBoothMarker> _booths;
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
            bool located
        )
        {
            _source = source;
            _booths = booths;
            _floor = floor;
            _playerPosition = playerPosition;
            _playerForward = playerForward;
            _playerFloor = playerFloor;
            _located = located;
            FindBounds();
            SetVerticesDirty();
        }

        public Vector2 Project(Vector2 position)
        {
            return rectTransform.rect.center + (position - _world.center) * _scale;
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
                if (room.Floor != _floor)
                {
                    continue;
                }

                Vector2 min = Project(room.Area.min);
                Vector2 max = Project(room.Area.max);
                if (!room.Explored)
                {
                    var unknown = new Color(0.22f, 0.42f, 0.3f, 0.65f);
                    Box(
                        mesh,
                        Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                        new Color(0.008f, 0.035f, 0.02f, 0.9f)
                    );
                    Line(mesh, min, new Vector2(max.x, min.y), unknown, 1.5f);
                    Line(mesh, new Vector2(max.x, min.y), max, unknown, 1.5f);
                    Line(mesh, max, new Vector2(min.x, max.y), unknown, 1.5f);
                    Line(mesh, new Vector2(min.x, max.y), min, unknown, 1.5f);
                    continue;
                }
                Color roomColor = room.Shared ? _amber : _green;
                Box(
                    mesh,
                    Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                    new Color(0.04f, 0.22f, 0.12f, 0.65f)
                );
                var grid = new Color(0.18f, 0.48f, 0.29f, 0.16f);
                for (float x = room.Area.xMin + 6f; x < room.Area.xMax; x += 6f)
                {
                    Line(
                        mesh,
                        Project(new Vector2(x, room.Area.yMin)),
                        Project(new Vector2(x, room.Area.yMax)),
                        grid,
                        0.8f
                    );
                }
                for (float y = room.Area.yMin + 6f; y < room.Area.yMax; y += 6f)
                {
                    Line(
                        mesh,
                        Project(new Vector2(room.Area.xMin, y)),
                        Project(new Vector2(room.Area.xMax, y)),
                        grid,
                        0.8f
                    );
                }
                Line(mesh, min, new Vector2(max.x, min.y), roomColor, 2f);
                Line(mesh, new Vector2(max.x, min.y), max, roomColor, 2f);
                Line(mesh, max, new Vector2(min.x, max.y), roomColor, 2f);
                Line(mesh, new Vector2(min.x, max.y), min, roomColor, 2f);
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
                    && _source.IsKnown(door.FirstRoom)
                    && _source.IsKnown(door.SecondRoom)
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
                if (room.Floor != _floor || !room.Explored || room.LabelKey != "pdaElevator")
                {
                    continue;
                }
                DrawElevator(mesh, Project(room.Area.center));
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
                // 걸 수 있는 부스는 파랑, 누가 쓰거나 통화 중이면 빨강, 내가 든 부스는 노랑.
                Color tint = booth.State == BoothState.Idle ? _blue : _red;
                if (booth.Mine)
                {
                    tint = _amber;
                }
                if (booth.State == BoothState.Ringing)
                {
                    tint = Color.Lerp(_red, _amber, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
                }

                for (int segment = 0; segment < 24; segment++)
                {
                    float angle = segment * Mathf.PI / 12f;
                    float next = (segment + 1) * Mathf.PI / 12f;
                    Line(
                        mesh,
                        center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 19f,
                        center + new Vector2(Mathf.Cos(next), Mathf.Sin(next)) * 19f,
                        tint,
                        2.5f
                    );
                }

                Line(mesh, center + new Vector2(-8f, 8f), center + new Vector2(7f, -8f), tint, 5f);
                Line(
                    mesh,
                    center + new Vector2(-10f, 9f),
                    center + new Vector2(-4f, 12f),
                    tint,
                    6f
                );
                Line(
                    mesh,
                    center + new Vector2(4f, -11f),
                    center + new Vector2(10f, -7f),
                    tint,
                    6f
                );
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
                Vector2 edge = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 110f;
                edge.x = Mathf.Clamp(edge.x, bounds.xMin, bounds.xMax);
                edge.y = Mathf.Clamp(edge.y, bounds.yMin, bounds.yMax);
                mesh.AddVert(edge, new Color(0.64f, 1f, 0.85f, 0f), Vector2.zero);
                if (segment > 0)
                {
                    mesh.AddTriangle(start, start + segment, start + segment + 1);
                }
            }
            Disc(mesh, center, 34f, new Color(0.55f, 1f, 0.8f, 0.2f), 0f);
            Disc(mesh, center, 22f, new Color(0.7f, 1f, 0.88f, 0.42f), 0f);
            Disc(mesh, center, 12f, new Color(0.7f, 1f, 0.88f), 1f);
            Disc(mesh, center, 8f, new Color(1f, 0.98f, 0.9f), 1f);
        }

        private static void Disc(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            float radius,
            Color tint,
            float edgeAlpha
        )
        {
            const int Segments = 32;
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            Color edgeTint = tint;
            edgeTint.a = edgeAlpha;
            for (int segment = 0; segment <= Segments; segment++)
            {
                float angle = segment * Mathf.PI * 2f / Segments;
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                    edgeTint,
                    Vector2.zero
                );
                if (segment > 0)
                {
                    mesh.AddTriangle(start, start + segment, start + segment + 1);
                }
            }
        }

        private static void DrawElevator(UnityEngine.UI.VertexHelper mesh, Vector2 center)
        {
            var tint = new Color(0.84f, 0.93f, 0.88f);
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
            return booth.Floor == _floor && _source != null && _source.IsKnown(booth.RoomId);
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
