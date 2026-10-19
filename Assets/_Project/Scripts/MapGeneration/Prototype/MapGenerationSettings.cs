using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    [CreateAssetMenu(
        fileName = "MapGenerationSettings",
        menuName = "Phone Booth/Map Generation Settings"
    )]
    public sealed class MapGenerationSettings : ScriptableObject
    {
        [SerializeField]
        [Min(1f)]
        private float _roomSize = 12f;

        [SerializeField]
        [Min(1f)]
        private float _corridorLength = 6f;

        [SerializeField]
        [Min(1)]
        private int _maxGenerationAttempts = 8;

        [SerializeField]
        private RoomDefinition _elevatorStartPrefab;

        [SerializeField]
        private RoomDefinition[] _roomPrefabs;

        [SerializeField]
        private GameObject _corridorPrefab;

        [SerializeField]
        private GameObject _telephonePrefab;

        public float RoomSize => _roomSize;

        public float CorridorLength => _corridorLength;

        public float CellSpacing => _roomSize + _corridorLength;

        public int MaxGenerationAttempts => _maxGenerationAttempts;

        public RoomDefinition ElevatorStartPrefab => _elevatorStartPrefab;

        public RoomDefinition[] RoomPrefabs => _roomPrefabs;

        public GameObject CorridorPrefab => _corridorPrefab;

        public GameObject TelephonePrefab => _telephonePrefab;
    }
}
