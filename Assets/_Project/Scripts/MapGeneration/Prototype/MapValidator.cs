using System.Collections.Generic;
using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public static class MapValidator
    {
        public static bool Validate(
            IReadOnlyList<RoomDefinition> rooms,
            GeneratedMapSnapshot snapshot,
            out string message
        )
        {
            if (rooms.Count == 0)
            {
                message = "생성된 방이 없습니다.";
                return false;
            }

            var occupied = new HashSet<Vector2Int>();
            foreach (RoomDefinition room in rooms)
            {
                if (!occupied.Add(room.GridPosition))
                {
                    message = $"방 겹침: {room.GridPosition}";
                    return false;
                }

                foreach (DoorPoint doorPoint in room.DoorPoints)
                {
                    if (doorPoint.IsConnected && string.IsNullOrEmpty(doorPoint.ConnectedRoomId))
                    {
                        message =
                            $"연결 정보가 비어 있는 출입구: {room.RoomId}/{doorPoint.Direction}";
                        return false;
                    }
                }
            }

            if (!AllRoomsReachable(snapshot))
            {
                message = "엘리베이터 시작 구역에서 접근할 수 없는 방이 있습니다.";
                return false;
            }

            bool hasTelephone = false;
            foreach (GeneratedRoomData room in snapshot.Rooms)
            {
                foreach (GeneratedSpawnPointData spawnPoint in room.SpawnPoints)
                {
                    if (spawnPoint.Type == SpawnPointType.Telephone)
                    {
                        hasTelephone = true;
                        break;
                    }
                }
            }

            if (!hasTelephone)
            {
                message = "전화부스가 배치되지 않았습니다.";
                return false;
            }

            message = $"{rooms.Count}개 방 연결 및 필수 시설 검증 통과";
            return true;
        }

        private static bool AllRoomsReachable(GeneratedMapSnapshot snapshot)
        {
            var byId = new Dictionary<string, GeneratedRoomData>();
            foreach (GeneratedRoomData room in snapshot.Rooms)
            {
                byId[room.RoomId] = room;
            }

            var visited = new HashSet<string>();
            var queue = new Queue<string>();
            queue.Enqueue(snapshot.Rooms[0].RoomId);

            while (queue.Count > 0)
            {
                string roomId = queue.Dequeue();
                if (!visited.Add(roomId))
                {
                    continue;
                }

                foreach (string connectedRoomId in byId[roomId].ConnectedRoomIds)
                {
                    if (!visited.Contains(connectedRoomId))
                    {
                        queue.Enqueue(connectedRoomId);
                    }
                }
            }

            return visited.Count == snapshot.Rooms.Count;
        }
    }
}
