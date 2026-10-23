using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;

namespace FactoryEscape.UI
{
    public sealed class PdaView : MonoBehaviour
    {
        [SerializeField]
        private Canvas _canvas;

        [SerializeField]
        private PdaMapGraphic _map;

        [SerializeField]
        private LocalizeStringEvent _hint;

        [SerializeField]
        private LocalizeStringEvent _emptyMap;

        [SerializeField]
        private LocalizeStringEvent _syncStatus;

        [SerializeField]
        private Transform _floorBar;

        [SerializeField]
        private PdaFloorGraphic _floorTemplate;

        [SerializeField]
        private TextMeshProUGUI _playerLabel;

        [SerializeField]
        private bool _horizontalFloors;

        private readonly List<PdaFloorGraphic> _floors = new List<PdaFloorGraphic>();
        private int _floor;
        private int _currentFloor = -1;
        private float _syncUntil;

        public Canvas Canvas => _canvas;
        public int Floor => _floor;
        public PdaMapGraphic Map => _map;

        public void SelectFloor(int floor)
        {
            _floor = floor;
        }

        public void ShowMapSync(bool upload = false)
        {
            SetText(_syncStatus, "pdaSyncComplete");
            _syncUntil = Time.unscaledTime + 4f;
        }

        public void Render(
            PdaMapSource source,
            IReadOnlyList<PdaBoothMarker> booths,
            Vector3 playerPosition,
            Vector3 playerForward,
            int currentFloor,
            bool holding
        )
        {
            int floorCount = 1;
            foreach (var room in source.Rooms)
            {
                floorCount = Mathf.Max(floorCount, room.Floor + 1);
            }

            while (_floors.Count < floorCount)
            {
                int floor = _floors.Count;
                var entry = Instantiate(_floorTemplate, _floorBar);
                entry.name = "Floor" + (floor + 1);
                entry.gameObject.SetActive(true);
                _floors.Add(entry);
            }

            currentFloor = Mathf.Clamp(currentFloor, 0, floorCount - 1);
            if (_currentFloor != currentFloor)
            {
                _currentFloor = currentFloor;
                _floor = currentFloor;
            }
            _floor = Mathf.Clamp(_floor, 0, floorCount - 1);
            for (int floor = 0; floor < _floors.Count; floor++)
            {
                var entry = _floors[floor];
                entry.gameObject.SetActive(floor < floorCount);
                if (floor < floorCount)
                {
                    entry.transform.SetSiblingIndex(_horizontalFloors ? floor : floorCount - floor);
                    entry.Show(floor, floor == _floor, floor == currentFloor);
                }
            }

            var currentRoom = source.RoomAt(currentFloor, playerPosition);
            bool located = currentRoom != null && currentRoom.Explored;
            SetText(_hint, holding ? "pdaReceiverHint" : "pdaCloseHint");
            _map.Show(source, booths, _floor, playerPosition, playerForward, currentFloor, located);

            bool hasRooms = false;
            foreach (var room in source.Rooms)
            {
                if (room.Floor != _floor || !room.Explored)
                {
                    continue;
                }
                hasRooms = true;
                break;
            }

            _playerLabel.gameObject.SetActive(false);
            _emptyMap.gameObject.SetActive(!hasRooms);
            _syncStatus.gameObject.SetActive(Time.unscaledTime < _syncUntil);
        }

        private static void SetText(LocalizeStringEvent text, string key)
        {
            if (text.StringReference.TableEntryReference.Key != key)
            {
                text.StringReference.SetReference("Frontend", key);
            }
        }
    }
}
