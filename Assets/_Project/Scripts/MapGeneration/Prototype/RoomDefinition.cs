using System.Collections.Generic;
using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public sealed class RoomDefinition : MonoBehaviour
    {
        [SerializeField]
        private RoomType _roomType;

        [SerializeField]
        private DoorPoint[] _doorPoints;

        [SerializeField]
        private SpawnPointMarker[] _spawnPoints;

        public string RoomId { get; private set; }

        public RoomType RoomType => _roomType;

        public int FloorIndex { get; private set; }

        public Vector2Int GridPosition { get; private set; }

        public IReadOnlyList<DoorPoint> DoorPoints => _doorPoints;

        public IReadOnlyList<SpawnPointMarker> SpawnPoints => _spawnPoints;

        public void ConfigurePrototype(RoomType roomType)
        {
            _roomType = roomType;
            RefreshMarkers();
        }

        public void Initialize(string roomId, int floorIndex, Vector2Int gridPosition)
        {
            RoomId = roomId;
            FloorIndex = floorIndex;
            GridPosition = gridPosition;
            gameObject.name = $"{roomId}_{_roomType}";

            foreach (DoorPoint doorPoint in _doorPoints)
            {
                doorPoint.ClearConnection();
            }
        }

        public DoorPoint GetDoorPoint(DoorDirection direction)
        {
            foreach (DoorPoint doorPoint in _doorPoints)
            {
                if (doorPoint.Direction == direction)
                {
                    return doorPoint;
                }
            }

            return null;
        }

        public SpawnPointMarker GetSpawnPoint(SpawnPointType type)
        {
            foreach (SpawnPointMarker spawnPoint in _spawnPoints)
            {
                if (spawnPoint.Type == type)
                {
                    return spawnPoint;
                }
            }

            return null;
        }

        private void Awake()
        {
            RefreshMarkers();
        }

        private void OnValidate()
        {
            RefreshMarkers();
        }

        private void RefreshMarkers()
        {
            _doorPoints = GetComponentsInChildren<DoorPoint>(true);
            _spawnPoints = GetComponentsInChildren<SpawnPointMarker>(true);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.5f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 1.5f, new Vector3(12f, 3f, 12f));

#if UNITY_EDITOR
            string label = string.IsNullOrEmpty(RoomId)
                ? _roomType.ToString()
                : $"{RoomId} / {_roomType}";
            UnityEditor.Handles.Label(transform.position + Vector3.up * 4f, label);
#endif
        }
    }
}
