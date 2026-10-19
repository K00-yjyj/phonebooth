using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public sealed class ProceduralFactoryGenerator : MonoBehaviour
    {
        private readonly struct RoomConnection
        {
            public RoomConnection(int firstIndex, int secondIndex)
            {
                FirstIndex = firstIndex;
                SecondIndex = secondIndex;
            }

            public int FirstIndex { get; }

            public int SecondIndex { get; }
        }

        [SerializeField]
        private MapGenerationSettings _settings;

        [SerializeField]
        private int _seed = 12345;

        [SerializeField]
        [Range(6, 8)]
        private int _roomCount = 7;

        [SerializeField]
        private bool _generateOnStart = true;

        [SerializeField]
        private Transform _generatedRoot;

        private readonly List<RoomDefinition> _generatedRooms = new List<RoomDefinition>();

        public int Seed => _seed;

        public int RoomCount => _roomCount;

        public GeneratedMapSnapshot CurrentSnapshot { get; private set; }

        public string LastResult { get; private set; } = "아직 생성하지 않았습니다.";

        private void Start()
        {
            if (_generateOnStart)
            {
                GenerateMap();
            }
        }

        [ContextMenu("Generate Map")]
        public void GenerateMap()
        {
            if (!CanGenerate())
            {
                return;
            }

            ClearGeneratedMap();

            int requestedRoomCount = Mathf.Clamp(_roomCount, 6, 8);
            for (int attempt = 0; attempt < _settings.MaxGenerationAttempts; attempt++)
            {
                int attemptSeed = unchecked(_seed + attempt * 7919);
                if (TryGenerate(attemptSeed, requestedRoomCount, out string message))
                {
                    LastResult = $"Seed {_seed}: {message}";
                    Debug.Log($"[ProceduralMap] {LastResult}", this);
                    return;
                }

                Debug.LogWarning(
                    $"[ProceduralMap] Seed {_seed}, 시도 {attempt + 1} 실패: {message}",
                    this
                );
                ClearGeneratedMap();
            }

            LastResult = $"Seed {_seed}: {_settings.MaxGenerationAttempts}회 시도 후 생성 실패";
            Debug.LogError($"[ProceduralMap] {LastResult}", this);
        }

        public void GenerateNextSeed()
        {
            _seed++;
            GenerateMap();
        }

        public void SetSeed(int seed)
        {
            _seed = seed;
        }

        public void SetRoomCount(int roomCount)
        {
            _roomCount = Mathf.Clamp(roomCount, 6, 8);
        }

        private bool CanGenerate()
        {
            if (_settings == null)
            {
                LastResult = "MapGenerationSettings가 연결되지 않았습니다.";
                Debug.LogError($"[ProceduralMap] {LastResult}", this);
                return false;
            }

            if (
                _settings.ElevatorStartPrefab == null
                || _settings.RoomPrefabs == null
                || _settings.RoomPrefabs.Length == 0
                || _settings.CorridorPrefab == null
                || _settings.TelephonePrefab == null
            )
            {
                LastResult = "필수 Prefab 참조가 비어 있습니다.";
                Debug.LogError($"[ProceduralMap] {LastResult}", this);
                return false;
            }

            return true;
        }

        private bool TryGenerate(int attemptSeed, int requestedRoomCount, out string message)
        {
            var random = new System.Random(attemptSeed);
            if (
                !TryBuildLayout(
                    random,
                    requestedRoomCount,
                    out List<Vector2Int> positions,
                    out List<RoomConnection> connections
                )
            )
            {
                message = "빈 격자를 찾지 못했습니다.";
                return false;
            }

            Transform root = GetOrCreateGeneratedRoot();
            var snapshot = new GeneratedMapSnapshot(_seed);

            for (int index = 0; index < positions.Count; index++)
            {
                RoomDefinition prefab =
                    index == 0
                        ? _settings.ElevatorStartPrefab
                        : _settings.RoomPrefabs[random.Next(_settings.RoomPrefabs.Length)];
                Vector2Int gridPosition = positions[index];
                Vector3 worldPosition = GridToWorld(gridPosition);
                RoomDefinition room = Instantiate(prefab, worldPosition, Quaternion.identity, root);
                string roomId = $"F0-R{index:00}";
                room.Initialize(roomId, 0, gridPosition);
                _generatedRooms.Add(room);

                var roomData = new GeneratedRoomData(roomId, room.RoomType, 0, gridPosition);
                foreach (SpawnPointMarker spawnPoint in room.SpawnPoints)
                {
                    if (spawnPoint.Type != SpawnPointType.Telephone)
                    {
                        roomData.SpawnPoints.Add(
                            new GeneratedSpawnPointData(
                                spawnPoint.Type,
                                spawnPoint.transform.position
                            )
                        );
                    }
                }

                snapshot.Rooms.Add(roomData);
            }

            foreach (RoomConnection connection in connections)
            {
                ConnectRooms(connection, root, snapshot);
            }

            PlaceTelephone(random, snapshot, root);
            CurrentSnapshot = snapshot;
            snapshot.IsValid = MapValidator.Validate(_generatedRooms, snapshot, out message);
            snapshot.ValidationMessage = message;
            return snapshot.IsValid;
        }

        private static bool TryBuildLayout(
            System.Random random,
            int requestedRoomCount,
            out List<Vector2Int> positions,
            out List<RoomConnection> connections
        )
        {
            positions = new List<Vector2Int> { Vector2Int.zero };
            connections = new List<RoomConnection>();
            var occupied = new HashSet<Vector2Int> { Vector2Int.zero };
            DoorDirection[] directions =
            {
                DoorDirection.North,
                DoorDirection.East,
                DoorDirection.South,
                DoorDirection.West,
            };

            while (positions.Count < requestedRoomCount)
            {
                bool placed = false;
                int startIndex = random.Next(positions.Count);

                for (int offset = 0; offset < positions.Count && !placed; offset++)
                {
                    int parentIndex = (startIndex + offset) % positions.Count;
                    ShuffleDirections(directions, random);

                    foreach (DoorDirection direction in directions)
                    {
                        Vector2Int candidate = positions[parentIndex] + direction.ToGridOffset();
                        if (!occupied.Add(candidate))
                        {
                            continue;
                        }

                        positions.Add(candidate);
                        connections.Add(new RoomConnection(parentIndex, positions.Count - 1));
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    return false;
                }
            }

            return true;
        }

        private static void ShuffleDirections(DoorDirection[] directions, System.Random random)
        {
            for (int index = directions.Length - 1; index > 0; index--)
            {
                int swapIndex = random.Next(index + 1);
                DoorDirection temporary = directions[index];
                directions[index] = directions[swapIndex];
                directions[swapIndex] = temporary;
            }
        }

        private void ConnectRooms(
            RoomConnection connection,
            Transform root,
            GeneratedMapSnapshot snapshot
        )
        {
            RoomDefinition first = _generatedRooms[connection.FirstIndex];
            RoomDefinition second = _generatedRooms[connection.SecondIndex];
            Vector2Int offset = second.GridPosition - first.GridPosition;
            DoorDirection firstDirection = DoorDirectionExtensions.FromOffset(offset);
            DoorDirection secondDirection = firstDirection.Opposite();

            DoorPoint firstDoor = first.GetDoorPoint(firstDirection);
            DoorPoint secondDoor = second.GetDoorPoint(secondDirection);
            firstDoor.ConnectTo(second.RoomId);
            secondDoor.ConnectTo(first.RoomId);

            snapshot.Rooms[connection.FirstIndex].ConnectedRoomIds.Add(second.RoomId);
            snapshot.Rooms[connection.SecondIndex].ConnectedRoomIds.Add(first.RoomId);

            Vector3 corridorPosition =
                (first.transform.position + second.transform.position) * 0.5f;
            Quaternion corridorRotation =
                offset.x == 0 ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            GameObject corridor = Instantiate(
                _settings.CorridorPrefab,
                corridorPosition,
                corridorRotation,
                root
            );
            corridor.name = $"Corridor_{first.RoomId}_{second.RoomId}";
        }

        private void PlaceTelephone(
            System.Random random,
            GeneratedMapSnapshot snapshot,
            Transform root
        )
        {
            int roomIndex = random.Next(1, _generatedRooms.Count);
            RoomDefinition room = _generatedRooms[roomIndex];
            SpawnPointMarker marker = room.GetSpawnPoint(SpawnPointType.Telephone);
            if (marker == null)
            {
                return;
            }

            GameObject telephone = Instantiate(
                _settings.TelephonePrefab,
                marker.transform.position,
                marker.transform.rotation,
                root
            );
            telephone.name = $"Telephone_{room.RoomId}";
            snapshot
                .Rooms[roomIndex]
                .SpawnPoints.Add(
                    new GeneratedSpawnPointData(SpawnPointType.Telephone, marker.transform.position)
                );
        }

        private Vector3 GridToWorld(Vector2Int gridPosition)
        {
            float spacing = _settings.CellSpacing;
            return transform.position
                + new Vector3(gridPosition.x * spacing, 0f, gridPosition.y * spacing);
        }

        private Transform GetOrCreateGeneratedRoot()
        {
            if (_generatedRoot != null)
            {
                return _generatedRoot;
            }

            var rootObject = new GameObject("GeneratedMap");
            rootObject.transform.SetParent(transform, false);
            _generatedRoot = rootObject.transform;
            return _generatedRoot;
        }

        private void ClearGeneratedMap()
        {
            _generatedRooms.Clear();
            CurrentSnapshot = null;

            if (_generatedRoot == null)
            {
                return;
            }

            for (int index = _generatedRoot.childCount - 1; index >= 0; index--)
            {
                GameObject child = _generatedRoot.GetChild(index).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }
    }
}
