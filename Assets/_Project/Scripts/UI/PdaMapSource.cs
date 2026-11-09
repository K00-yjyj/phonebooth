using System;
using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Exploration;
using FactoryEscape.Items;
using UnityEngine;

namespace FactoryEscape.UI
{
    [Serializable]
    public sealed class PdaRoom
    {
        public string Id;
        public int Floor;
        public Rect Area;
        public string LabelKey;
        public bool Explored;
        public bool Shared;
        public bool EscapeElevator;
    }

    [Serializable]
    public struct PdaDoor
    {
        public int Floor;
        public Vector2 Position;
        public string FirstRoom;
        public string SecondRoom;
        public bool Vertical;
    }

    // Reads the current generator's placed floor tiles without changing its rooms or network code.
    public sealed class PdaMapSource : MonoBehaviour
    {
        private const float TileSize = 6f;
        private const float FloorHeight = 9f;
        private readonly List<PdaRoom> _rooms = new List<PdaRoom>();
        private readonly List<PdaDoor> _doors = new List<PdaDoor>();
        private DefibrillatorStation[] _defibrillators = Array.Empty<DefibrillatorStation>();
        private Transform _generatedMap;
        private float _nextSearch;

        public IReadOnlyList<PdaRoom> Rooms => _rooms;
        public IReadOnlyList<PdaDoor> Doors => _doors;
        public IReadOnlyList<DefibrillatorStation> Defibrillators => _defibrillators;
        public int Revision { get; private set; }
        public bool Preview { get; private set; }

        // 백룸 모드 맵은 PDA가 신호를 잃은 것처럼 지도를 보여 주지 않는다. 방 목록은 다른 기능을 위해 그대로 읽는다.
        public bool Unavailable { get; private set; }

        public void UsePreview(PdaRoom[] rooms, PdaDoor[] doors)
        {
            Preview = true;
            _rooms.Clear();
            _rooms.AddRange(rooms);
            _doors.Clear();
            _doors.AddRange(doors);
            _defibrillators = Array.Empty<DefibrillatorStation>();
            Revision++;
        }

        public void RefreshLayout()
        {
            if (Preview || Time.unscaledTime < _nextSearch)
            {
                return;
            }

            _nextSearch = Time.unscaledTime + 1f;
            _defibrillators = FindObjectsByType<DefibrillatorStation>(FindObjectsSortMode.None);
            if (_generatedMap == null)
            {
                var root = GameObject.Find("GeneratedMap");
                if (root != null)
                {
                    ReadMap(root.transform);
                }
            }
        }

        public void ApplyExploration(PlayerExploration exploration)
        {
            if (Preview)
            {
                return;
            }

            for (int index = 0; index < _rooms.Count; index++)
            {
                var room = _rooms[index];
                bool known = exploration != null && exploration.Knows(index);
                bool shared = known && !exploration.Visited(index);
                if (room.Explored != known || room.Shared != shared)
                {
                    room.Explored = known;
                    room.Shared = shared;
                    Revision++;
                }
            }
        }

        public PdaRoom RoomAt(int floor, Vector3 position)
        {
            var point = new Vector2(position.x, position.z);
            foreach (var room in _rooms)
            {
                if (room.Floor == floor && room.Area.Contains(point))
                {
                    return room;
                }
            }

            return null;
        }

        public bool IsKnown(string id)
        {
            foreach (var room in _rooms)
            {
                if (room.Id == id)
                {
                    return room.Explored;
                }
            }

            return false;
        }

        private void ReadMap(Transform root)
        {
            _generatedMap = root;
            Unavailable = root.GetComponent<MapGeneration.BackroomsMap>() != null;
            _rooms.Clear();
            _doors.Clear();
            var entrances = new List<(PdaRoom Room, Vector3 Position, Vector3 Facing)>();
            foreach (Transform placedRoom in root)
            {
                var structure = placedRoom.Find("Structure");
                var points = placedRoom.Find("Points");
                if (structure == null || points == null)
                {
                    continue;
                }

                float width = 0f;
                float depth = 0f;
                foreach (Transform tile in structure)
                {
                    if (
                        tile.name.StartsWith("Floor Tile")
                        && Mathf.Abs(tile.localPosition.y) < 0.01f
                    )
                    {
                        width = Mathf.Max(width, tile.localPosition.x + TileSize);
                        depth = Mathf.Max(depth, tile.localPosition.z + TileSize);
                    }
                }

                if (width <= 0f || depth <= 0f)
                {
                    continue;
                }

                int levels = 1;
                foreach (Transform point in points)
                {
                    levels = Mathf.Max(
                        levels,
                        Mathf.RoundToInt(point.localPosition.y / FloorHeight) + 1
                    );
                }

                Vector3 first = placedRoom.position;
                Vector3 opposite = placedRoom.TransformPoint(new Vector3(width, 0f, depth));
                var area = Rect.MinMaxRect(
                    Mathf.Min(first.x, opposite.x),
                    Mathf.Min(first.z, opposite.z),
                    Mathf.Max(first.x, opposite.x),
                    Mathf.Max(first.z, opposite.z)
                );
                int baseFloor = Mathf.RoundToInt(first.y / FloorHeight);
                for (int level = 0; level < levels; level++)
                {
                    var room = new PdaRoom
                    {
                        Id = placedRoom.GetSiblingIndex() + ":" + level,
                        Floor = baseFloor + level,
                        Area = area,
                        LabelKey = LabelFor(placedRoom.name),
                        EscapeElevator =
                            placedRoom.GetComponentInChildren<ElevatorEntrySequence>(true) != null,
                    };
                    _rooms.Add(room);
                    foreach (Transform point in points)
                    {
                        if (
                            point.name.StartsWith("DoorPoint")
                            && Mathf.RoundToInt(point.localPosition.y / FloorHeight) == level
                        )
                        {
                            entrances.Add((room, point.position, point.forward));
                        }
                    }
                }
            }

            for (int first = 0; first < entrances.Count; first++)
            {
                var a = entrances[first];
                for (int second = first + 1; second < entrances.Count; second++)
                {
                    var b = entrances[second];
                    if (
                        a.Room.Floor == b.Room.Floor
                        && a.Room.Id != b.Room.Id
                        && (a.Position - b.Position).sqrMagnitude < 0.01f
                        && Vector3.Dot(a.Facing, b.Facing) < -0.9f
                    )
                    {
                        _doors.Add(
                            new PdaDoor
                            {
                                Floor = a.Room.Floor,
                                Position = new Vector2(a.Position.x, a.Position.z),
                                FirstRoom = a.Room.Id,
                                SecondRoom = b.Room.Id,
                                Vertical = Mathf.Abs(a.Facing.x) > 0.5f,
                            }
                        );
                    }
                }
            }

            Revision++;
        }

        private static string LabelFor(string name)
        {
            if (name.Contains("ControlRoom"))
            {
                return "pdaControlRoom";
            }

            if (name.Contains("MachineRoom"))
            {
                return "pdaMachineRoom";
            }

            if (name.Contains("Warehouse"))
            {
                return "pdaWarehouse";
            }

            if (name.Contains("Stairwell"))
            {
                return "pdaStairs";
            }

            return name.Contains("Elevator") ? "pdaElevator" : "";
        }
    }
}
