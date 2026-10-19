using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    [Serializable]
    public sealed class GeneratedSpawnPointData
    {
        public GeneratedSpawnPointData(SpawnPointType type, Vector3 position)
        {
            Type = type;
            Position = position;
        }

        public SpawnPointType Type { get; }

        public Vector3 Position { get; }
    }

    [Serializable]
    public sealed class GeneratedRoomData
    {
        public GeneratedRoomData(
            string roomId,
            RoomType roomType,
            int floorIndex,
            Vector2Int gridPosition
        )
        {
            RoomId = roomId;
            RoomType = roomType;
            FloorIndex = floorIndex;
            GridPosition = gridPosition;
        }

        public string RoomId { get; }

        public RoomType RoomType { get; }

        public int FloorIndex { get; }

        public Vector2Int GridPosition { get; }

        public List<string> ConnectedRoomIds { get; } = new List<string>();

        public List<GeneratedSpawnPointData> SpawnPoints { get; } =
            new List<GeneratedSpawnPointData>();
    }

    [Serializable]
    public sealed class GeneratedMapSnapshot
    {
        public GeneratedMapSnapshot(int seed)
        {
            Seed = seed;
        }

        public int Seed { get; }

        public List<GeneratedRoomData> Rooms { get; } = new List<GeneratedRoomData>();

        public bool IsValid { get; internal set; }

        public string ValidationMessage { get; internal set; } = string.Empty;

        public string BuildSignature()
        {
            var parts = new List<string>();
            foreach (GeneratedRoomData room in Rooms)
            {
                parts.Add($"{room.RoomType}@{room.GridPosition.x},{room.GridPosition.y}");
            }

            return string.Join("|", parts);
        }
    }
}
