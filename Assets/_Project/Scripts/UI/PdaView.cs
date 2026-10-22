using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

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
        private RectTransform _roomLabels;

        [SerializeField]
        private TextMeshProUGUI _labelTemplate;

        [SerializeField]
        private TextMeshProUGUI _playerLabel;

        private readonly List<PdaFloorGraphic> _floors = new List<PdaFloorGraphic>();
        private readonly List<TextMeshProUGUI> _boothLabels = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _unknownLabels = new List<TextMeshProUGUI>();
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
                    entry.transform.SetSiblingIndex(floorCount - floor);
                    entry.Show(floor, floor == _floor, floor == currentFloor);
                }
            }

            var currentRoom = source.RoomAt(currentFloor, playerPosition);
            bool located = currentRoom != null && currentRoom.Explored;
            SetText(_hint, holding ? "pdaReceiverHint" : "pdaCloseHint");
            Vector2 mapSize = new Vector2(1040f, 610f);
            Vector2 mapPosition = new Vector2(-100f, 0f);
            if (
                _map.rectTransform.sizeDelta != mapSize
                || _map.rectTransform.anchoredPosition != mapPosition
            )
            {
                _map.rectTransform.sizeDelta = mapSize;
                _map.rectTransform.anchoredPosition = mapPosition;
                _roomLabels.sizeDelta = mapSize;
            }
            _map.Show(source, booths, _floor, playerPosition, playerForward, currentFloor, located);

            int unknownCount = 0;
            bool hasRooms = false;
            foreach (var room in source.Rooms)
            {
                if (room.Floor != _floor)
                {
                    continue;
                }
                hasRooms = true;
                if (room.Explored)
                {
                    continue;
                }
                var unknown = GetLabel(_unknownLabels, unknownCount++);
                unknown.GetComponent<LocalizeStringEvent>().enabled = false;
                unknown.text = "?";
                unknown.alignment = TextAlignmentOptions.Center;
                unknown.color = new Color(0.4f, 0.62f, 0.47f);
                unknown.rectTransform.anchoredPosition = _map.Project(room.Area.center);
                Vector2 roomSize = _map.Project(room.Area.max) - _map.Project(room.Area.min);
                unknown.rectTransform.sizeDelta = new Vector2(
                    Mathf.Max(18f, roomSize.x - 8f),
                    Mathf.Max(22f, roomSize.y - 6f)
                );
                unknown.fontSizeMin = 22f;
                unknown.fontSizeMax = 38f;
            }
            HideAfter(_unknownLabels, unknownCount);

            int boothCount = 0;
            foreach (var booth in booths)
            {
                if (booth.Floor != _floor || !source.IsKnown(booth.RoomId))
                {
                    continue;
                }
                var label = GetLabel(_boothLabels, boothCount++);
                label.rectTransform.anchoredPosition =
                    _map.Project(new Vector2(booth.Position.x, booth.Position.z))
                    + new Vector2(-28f, -42f);
                label.rectTransform.sizeDelta = new Vector2(78f, 42f);
                label.color = new Color(1f, 0.88f, 0.5f);
                var text = label.GetComponent<LocalizeStringEvent>();
                if (!text.StringReference.TryGetValue("floor", out var variable))
                {
                    variable = new IntVariable();
                    text.StringReference.Add("floor", variable);
                }
                ((IntVariable)variable).Value = booth.Floor + 1;
                SetText(text, "pdaBoothNumber");
            }
            HideAfter(_boothLabels, boothCount);

            _playerLabel.gameObject.SetActive(false);
            _emptyMap.gameObject.SetActive(!hasRooms);
            _syncStatus.gameObject.SetActive(Time.unscaledTime < _syncUntil);
        }

        private TextMeshProUGUI GetLabel(List<TextMeshProUGUI> labels, int index)
        {
            if (index == labels.Count)
            {
                var label = Instantiate(_labelTemplate, _roomLabels);
                label.enableAutoSizing = true;
                label.fontSizeMin = 24f;
                label.fontSizeMax = 38f;
                labels.Add(label);
            }
            labels[index].gameObject.SetActive(true);
            return labels[index];
        }

        private static void HideAfter(List<TextMeshProUGUI> labels, int count)
        {
            for (int index = count; index < labels.Count; index++)
            {
                labels[index].gameObject.SetActive(false);
            }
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
