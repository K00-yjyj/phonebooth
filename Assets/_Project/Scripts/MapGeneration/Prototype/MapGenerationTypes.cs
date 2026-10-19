using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public enum RoomType
    {
        ElevatorStart,
        Warehouse,
        MachineRoom,
        ElectricalRoom,
        Office,
        ProductionRoom,
    }

    public enum DoorDirection
    {
        North,
        East,
        South,
        West,
    }

    public enum SpawnPointType
    {
        Player,
        Telephone,
        Item,
        Mission,
        Monster,
        MonsterVent,
    }

    public static class DoorDirectionExtensions
    {
        public static Vector2Int ToGridOffset(this DoorDirection direction)
        {
            switch (direction)
            {
                case DoorDirection.North:
                    return Vector2Int.up;
                case DoorDirection.East:
                    return Vector2Int.right;
                case DoorDirection.South:
                    return Vector2Int.down;
                case DoorDirection.West:
                    return Vector2Int.left;
                default:
                    return Vector2Int.zero;
            }
        }

        public static DoorDirection Opposite(this DoorDirection direction)
        {
            return (DoorDirection)(((int)direction + 2) % 4);
        }

        public static DoorDirection FromOffset(Vector2Int offset)
        {
            if (offset == Vector2Int.up)
            {
                return DoorDirection.North;
            }

            if (offset == Vector2Int.right)
            {
                return DoorDirection.East;
            }

            if (offset == Vector2Int.down)
            {
                return DoorDirection.South;
            }

            return DoorDirection.West;
        }
    }
}
