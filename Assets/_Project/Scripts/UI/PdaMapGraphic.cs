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

        // 받지 못한 전화가 남아 있는 부스.
        public bool Missed;

        // 내가 수화기를 든 부스로 전화를 걸었다가 못 받은 부스. 클릭하면 바로 다시 건다.
        public bool CalledMe;
    }

    public readonly struct PdaMapMarkerPlacement
    {
        public readonly Vector2 Position;
        public readonly float Scale;
        public readonly Rect Bounds;
        public readonly Vector2 NumberOffset;

        public PdaMapMarkerPlacement(
            Vector2 position,
            float scale,
            Rect bounds,
            Vector2 numberOffset
        )
        {
            Position = position;
            Scale = scale;
            Bounds = bounds;
            NumberOffset = numberOffset;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PdaMapGraphic : UnityEngine.UI.MaskableGraphic
    {
        private static readonly Color _green = new Color(0.33f, 1f, 0.63f);
        private static readonly Color _amber = new Color(1f, 0.78f, 0.28f);
        private static readonly Color _red = new Color(1f, 0.24f, 0.18f);
        private static readonly Color _orange = new Color32(255, 150, 60, 255);
        private static readonly Rect _boothFootprint = new Rect(-19f, -19f, 38f, 38f);
        private static readonly Rect _missionFootprint = new Rect(-38f, -70f, 76f, 98f);
        private static readonly Rect _missionNumberRight = new Rect(-28f, -28f, 136f, 56f);
        private static readonly Rect _missionNumberLeft = new Rect(-108f, -28f, 136f, 56f);
        internal static Color EscapeColor => new Color32(255, 64, 48, 255);
        private PdaMapSource _source;
        private IReadOnlyList<PdaBoothMarker> _booths;
        private IReadOnlyList<PdaMissionMarker> _missions;
        private readonly List<PdaMapMarkerPlacement> _boothPlacements = new();
        private readonly List<PdaMapMarkerPlacement> _missionPlacements = new();
        private readonly List<Rect> _occupied = new();
        private readonly List<float> _candidateX = new();
        private readonly List<float> _candidateY = new();
        private readonly List<(
            int Floor,
            Vector3 Position,
            string Room,
            BoothState State,
            bool Mine,
            bool Missed,
            bool CalledMe
        )> _boothStates = new();
        private readonly List<(
            int Floor,
            Vector3 Position,
            int Number,
            PdaMissionKind Kind,
            bool Completed
        )> _missionStates = new();
        private PdaMapSymbols _symbols;
        private int _mapRevision;
        private Rect _mapRect;
        private int _floor;
        private Vector3 _playerPosition;
        private Vector3 _playerForward;
        private bool _located;
        private Rect _world;
        private float _scale;

        public bool Show(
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
            bool mapChanged =
                _source != source
                || _mapRevision != source.Revision
                || _floor != floor
                || _mapRect != rectTransform.rect;
            bool showPlayer = located && playerFloor == floor;
            bool playerChanged =
                _located != showPlayer
                || (
                    showPlayer
                    && (_playerPosition != playerPosition || _playerForward != playerForward)
                );
            _source = source;
            _booths = booths;
            _missions = missions;
            _floor = floor;
            _playerPosition = playerPosition;
            _playerForward = playerForward;
            _located = showPlayer;

            if (mapChanged)
            {
                _mapRevision = source.Revision;
                _mapRect = rectTransform.rect;
                FindBounds();
                SetVerticesDirty();
            }

            bool markersChanged = ReadMarkerChanges(out bool animatedBooth);
            if (mapChanged || markersChanged)
            {
                PlaceMarkers();
            }
            if (_symbols == null)
            {
                var overlay = new GameObject("MapSymbols", typeof(RectTransform));
                overlay.layer = gameObject.layer;
                var rect = (RectTransform)overlay.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.pivot = rectTransform.pivot;
                rect.SetAsFirstSibling();
                _symbols = overlay.AddComponent<PdaMapSymbols>();
                _symbols.Bind(this);
            }
            if (mapChanged || markersChanged || playerChanged || animatedBooth)
            {
                _symbols.SetVerticesDirty();
            }
            return mapChanged || markersChanged;
        }

        private bool ReadMarkerChanges(out bool animatedBooth)
        {
            int boothCount = _booths?.Count ?? 0;
            int missionCount = _missions?.Count ?? 0;
            bool changed = boothCount != _boothStates.Count || missionCount != _missionStates.Count;
            animatedBooth = false;
            for (int index = 0; index < boothCount; index++)
            {
                var booth = _booths[index];
                var state = (
                    booth.Floor,
                    booth.Position,
                    booth.RoomId,
                    booth.State,
                    booth.Mine,
                    booth.Missed,
                    booth.CalledMe
                );
                changed |= UpdateMarkerState(_boothStates, index, state);
                animatedBooth |=
                    Known(booth)
                    && (
                        booth.CalledMe
                        || booth.State == BoothState.Ringing
                        || (booth.Missed && !booth.Mine && booth.State == BoothState.Idle)
                    );
            }
            for (int index = 0; index < missionCount; index++)
            {
                var mission = _missions[index];
                var state = (
                    mission.Floor,
                    mission.Position,
                    mission.Number,
                    mission.Kind,
                    mission.Completed
                );
                changed |= UpdateMarkerState(_missionStates, index, state);
            }
            _boothStates.RemoveRange(boothCount, _boothStates.Count - boothCount);
            _missionStates.RemoveRange(missionCount, _missionStates.Count - missionCount);
            return changed;
        }

        private static bool UpdateMarkerState<T>(List<T> states, int index, T state)
            where T : System.IEquatable<T>
        {
            if (index == states.Count)
            {
                states.Add(state);
                return true;
            }
            if (states[index].Equals(state))
            {
                return false;
            }
            states[index] = state;
            return true;
        }

        public Vector2 Project(Vector2 position)
        {
            return rectTransform.rect.center + (position - _world.center) * _scale;
        }

        public Vector2 Project(Vector3 position)
        {
            return Project(new Vector2(position.x, position.z));
        }

        public PdaMapMarkerPlacement BoothPlacement(PdaBoothMarker booth)
        {
            for (int index = 0; _booths != null && index < _booths.Count; index++)
            {
                if (_booths[index] == booth)
                {
                    return _boothPlacements[index];
                }
            }
            return default;
        }

        public PdaMapMarkerPlacement MissionPlacement(PdaMissionMarker marker)
        {
            for (int index = 0; _missions != null && index < _missions.Count; index++)
            {
                var mission = _missions[index];
                if (
                    mission.Floor == marker.Floor
                    && mission.Number == marker.Number
                    && mission.Position == marker.Position
                )
                {
                    return _missionPlacements[index];
                }
            }
            return default;
        }

        private void PlaceMarkers()
        {
            _occupied.Clear();
            _boothPlacements.Clear();
            _missionPlacements.Clear();
            if (_booths != null)
            {
                foreach (var booth in _booths)
                {
                    _boothPlacements.Add(
                        Known(booth) ? PlaceMarker(booth.Position, _boothFootprint) : default
                    );
                }
            }
            if (_missions != null)
            {
                foreach (var mission in _missions)
                {
                    // Prefer the label layout that needs less room overflow.
                    _missionPlacements.Add(
                        mission.Floor == _floor
                            ? PlaceMarker(mission.Position, MissionFootprint(mission.Position))
                            : default
                    );
                }
            }
        }

        private Rect MissionFootprint(Vector3 position)
        {
            var room = _source.RoomAt(_floor, position);
            if (room == null)
            {
                return _missionFootprint;
            }
            Vector2 available = room.Area.size * _scale - Vector2.one * 8f;
            if (available.y >= _missionFootprint.height || room.Area.height > room.Area.width)
            {
                return _missionFootprint;
            }
            return Project(position).x > rectTransform.rect.center.x
                ? _missionNumberLeft
                : _missionNumberRight;
        }

        private PdaMapMarkerPlacement PlaceMarker(Vector3 position, Rect footprint)
        {
            Vector2 anchor = Project(position);
            var room = _source.RoomAt(_floor, position);
            Vector2 target = anchor;
            bool besidePhone = false;
            float nearestPhone = 6f * 6f;
            bool missionMarker = footprint != _boothFootprint;
            Vector2 numberOffset = Vector2.zero;
            if (missionMarker)
            {
                numberOffset =
                    footprint == _missionFootprint
                        ? Vector2.down * 51f
                        : Vector2.right * (Mathf.Sign(footprint.center.x) * 70f);
            }
            if (missionMarker && _booths != null)
            {
                for (int index = 0; index < _booths.Count; index++)
                {
                    var booth = _booths[index];
                    float distance = (booth.Position - position).sqrMagnitude;
                    if (
                        Known(booth)
                        && _source.RoomAt(_floor, booth.Position) == room
                        && distance < nearestPhone
                    )
                    {
                        target = _boothPlacements[index].Position;
                        nearestPhone = distance;
                        besidePhone = true;
                    }
                }
            }
            Rect area =
                room != null
                    ? Rect.MinMaxRect(
                        Project(room.Area.min).x,
                        Project(room.Area.min).y,
                        Project(room.Area.max).x,
                        Project(room.Area.max).y
                    )
                    : rectTransform.rect;
            const float WallPadding = 4f;
            float markerArea = 0f;
            Vector2 largest = footprint.size;
            if (_booths != null)
            {
                foreach (var booth in _booths)
                {
                    if (Known(booth) && _source.RoomAt(_floor, booth.Position) == room)
                    {
                        markerArea += _boothFootprint.width * _boothFootprint.height;
                        largest = Vector2.Max(largest, _boothFootprint.size);
                    }
                }
            }
            if (_missions != null)
            {
                foreach (var mission in _missions)
                {
                    if (mission.Floor == _floor && _source.RoomAt(_floor, mission.Position) == room)
                    {
                        Rect missionFootprint = MissionFootprint(mission.Position);
                        markerArea += missionFootprint.width * missionFootprint.height;
                        largest = Vector2.Max(largest, missionFootprint.size);
                    }
                }
            }
            Vector2 available = area.size - Vector2.one * (WallPadding * 2f);
            // Budget room for the whole group before placing the first icon.
            float scale = Mathf.Min(
                1f,
                available.x / largest.x,
                available.y / largest.y,
                Mathf.Sqrt(available.x * available.y / Mathf.Max(markerArea, 1f))
            );
            if (missionMarker)
            {
                // Narrow rooms may overflow; mission icons and numbers keep their normal size.
                scale = 1f;
            }
            Vector2 point = anchor;
            Rect occupied = default;
            for (
                int attempt = 0;
                attempt < (missionMarker ? 2 : 32);
                attempt++, scale *= missionMarker ? 1f : 0.85f
            )
            {
                var offsets = new Rect(footprint.position * scale, footprint.size * scale);
                Rect searchArea = missionMarker && attempt > 0 ? rectTransform.rect : area;
                var centers = Rect.MinMaxRect(
                    searchArea.xMin + WallPadding - offsets.xMin,
                    searchArea.yMin + WallPadding - offsets.yMin,
                    searchArea.xMax - WallPadding - offsets.xMax,
                    searchArea.yMax - WallPadding - offsets.yMax
                );
                if (missionMarker && attempt == 0)
                {
                    if (centers.width < 0f)
                    {
                        centers.xMin = area.xMin + WallPadding;
                        centers.xMax = area.xMax - WallPadding;
                    }
                    if (centers.height < 0f)
                    {
                        centers.yMin = area.yMin + WallPadding;
                        centers.yMax = area.yMax - WallPadding;
                    }
                }
                if (missionMarker)
                {
                    Rect canvas = rectTransform.rect;
                    centers = Rect.MinMaxRect(
                        Mathf.Max(centers.xMin, canvas.xMin + WallPadding - offsets.xMin),
                        Mathf.Max(centers.yMin, canvas.yMin + WallPadding - offsets.yMin),
                        Mathf.Min(centers.xMax, canvas.xMax - WallPadding - offsets.xMax),
                        Mathf.Min(centers.yMax, canvas.yMax - WallPadding - offsets.yMax)
                    );
                }
                if (centers.width < 0f || centers.height < 0f)
                {
                    continue;
                }
                Vector2 preferred = new Vector2(
                    Mathf.Clamp(target.x, centers.xMin, centers.xMax),
                    Mathf.Clamp(target.y, centers.yMin, centers.yMax)
                );
                _candidateX.Clear();
                _candidateY.Clear();
                _candidateX.Add(preferred.x);
                _candidateX.Add(centers.xMin);
                _candidateX.Add(centers.xMax);
                _candidateY.Add(preferred.y);
                _candidateY.Add(centers.yMin);
                _candidateY.Add(centers.yMax);
                float gap = 4f * scale;
                foreach (var other in _occupied)
                {
                    if (!searchArea.Overlaps(other))
                    {
                        continue;
                    }
                    _candidateX.Add(
                        Mathf.Clamp(other.xMin - gap - offsets.xMax, centers.xMin, centers.xMax)
                    );
                    _candidateX.Add(
                        Mathf.Clamp(other.xMax + gap - offsets.xMin, centers.xMin, centers.xMax)
                    );
                    _candidateY.Add(
                        Mathf.Clamp(other.yMin - gap - offsets.yMax, centers.yMin, centers.yMax)
                    );
                    _candidateY.Add(
                        Mathf.Clamp(other.yMax + gap - offsets.yMin, centers.yMin, centers.yMax)
                    );
                }
                float bestDistance = float.PositiveInfinity;
                foreach (float x in _candidateX)
                {
                    foreach (float y in _candidateY)
                    {
                        var candidate = new Vector2(x, y);
                        var bounds = new Rect(candidate + offsets.position, offsets.size);
                        var clearance = new Rect(
                            bounds.position - Vector2.one * gap,
                            bounds.size + Vector2.one * gap * 2f
                        );
                        bool overlaps = false;
                        foreach (var other in _occupied)
                        {
                            if (clearance.Overlaps(other))
                            {
                                overlaps = true;
                                break;
                            }
                        }
                        Vector2 delta = candidate - target;
                        float distance = delta.sqrMagnitude;
                        if (besidePhone)
                        {
                            distance += delta.y * delta.y * 8f;
                        }
                        if (!overlaps && distance < bestDistance)
                        {
                            bestDistance = distance;
                            point = candidate;
                            occupied = bounds;
                        }
                    }
                }
                if (!float.IsPositiveInfinity(bestDistance))
                {
                    _occupied.Add(occupied);
                    return new PdaMapMarkerPlacement(point, scale, occupied, numberOffset);
                }
            }
            return new PdaMapMarkerPlacement(anchor, 0f, default, numberOffset);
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
        }

        internal void PopulateSymbols(UnityEngine.UI.VertexHelper mesh)
        {
            if (_missions != null)
            {
                for (int index = 0; index < _missions.Count; index++)
                {
                    var mission = _missions[index];
                    var placement = _missionPlacements[index];
                    if (mission.Floor == _floor)
                    {
                        PdaMissionIcon.Draw(
                            mesh,
                            mission.Kind,
                            placement.Position,
                            20f * placement.Scale,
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

            for (int index = 0; index < _booths.Count; index++)
            {
                var booth = _booths[index];
                if (!Known(booth))
                {
                    continue;
                }

                var placement = _boothPlacements[index];
                Vector2 center = placement.Position;
                // 걸 수 있는 부스는 주황, 누가 쓰거나 통화 중이면 빨강, 내가 든 부스는 노랑.
                // 부재중 부스는 벨보다 느리게 깜빡이고, 내 부스로 걸었던 부스는 빨강·노랑으로 강조한다.
                Color tint = booth.State == BoothState.Idle ? _orange : _red;
                if (booth.Missed && booth.State == BoothState.Idle)
                {
                    tint = Color.Lerp(_orange, _red, Mathf.PingPong(Time.unscaledTime, 1f));
                }
                if (booth.Mine)
                {
                    tint = _amber;
                }
                if (booth.State == BoothState.Ringing)
                {
                    tint = Color.Lerp(_red, _amber, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
                }
                if (booth.CalledMe)
                {
                    tint = Color.Lerp(_red, _amber, Mathf.PingPong(Time.unscaledTime * 2f, 1f));
                }

                int firstVertex = mesh.currentVertCount;
                DrawTelephone(mesh, center, tint);
                for (
                    int vertexIndex = firstVertex;
                    vertexIndex < mesh.currentVertCount;
                    vertexIndex++
                )
                {
                    var vertex = new UIVertex();
                    mesh.PopulateUIVertex(ref vertex, vertexIndex);
                    vertex.position =
                        (Vector3)center + (vertex.position - (Vector3)center) * placement.Scale;
                    mesh.SetUIVertex(vertex, vertexIndex);
                }
            }
            if (_located)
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
            return booth.Floor == _floor && _source != null && _source.IsKnown(booth.RoomId);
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
