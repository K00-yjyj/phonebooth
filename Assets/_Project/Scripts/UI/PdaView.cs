using System.Collections.Generic;
using FactoryEscape.Missions;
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
        private Sprite _aedIcon;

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

        [SerializeField]
        private PdaMissionPanel _missionPanel;

        [SerializeField]
        private TextMeshProUGUI _missionLabelTemplate;

        [SerializeField]
        private GameObject _missionPage;

        [SerializeField]
        private PdaFloorGraphic _missionTab;

        [SerializeField]
        private LocalizeStringEvent _title;

        [SerializeField]
        private GameObject[] _mapLegends;

        private readonly List<PdaFloorGraphic> _floors = new List<PdaFloorGraphic>();
        private readonly List<Mission> _missionOrder = new();
        private readonly List<PdaMissionMarker> _missions = new();
        private readonly List<PdaMissionEntry> _missionEntries = new();
        private readonly PdaMissionLinks _missionLinks = new();
        private readonly List<TextMeshProUGUI> _missionLabels = new();
        private readonly List<UnityEngine.UI.Image> _aedIcons = new();
        private TextMeshProUGUI _escapeElevatorLabel;
        private Material _escapeLabelMaterial;
        private readonly StringVariable _pdaKey = new();
        private int _floor;
        private int _floorCount = 1;
        private int _currentFloor = -1;
        private int _renderedFloor = -1;
        private float _syncUntil;

        public Canvas Canvas => _canvas;
        public int Floor => _floor;
        public PdaMapGraphic Map => _map;
        public bool IsMissionPage => _missionPage != null && _floor == _floorCount;

        private void Awake()
        {
            _hint.StringReference.Add("pdaKey", _pdaKey);
        }

        public void SelectFloor(int floor)
        {
            _floor = floor;
        }

        public void ScrollPage(int direction)
        {
            int count = _floorCount + (_missionPage != null ? 1 : 0);
            _floor = (_floor + direction % count + count) % count;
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

            bool missionPage = IsMissionPage;
            bool floorCountChanged = _floorCount != floorCount;
            _floorCount = floorCount;
            currentFloor = Mathf.Clamp(currentFloor, 0, floorCount - 1);
            bool currentFloorChanged = _currentFloor != currentFloor;
            if (currentFloorChanged)
            {
                _currentFloor = currentFloor;
                if (!missionPage)
                {
                    _floor = currentFloor;
                }
            }
            _floor = Mathf.Clamp(_floor, 0, floorCount - (_missionPage != null ? 0 : 1));
            missionPage = IsMissionPage;
            if (floorCountChanged || currentFloorChanged || _renderedFloor != _floor)
            {
                _renderedFloor = _floor;
                for (int floor = 0; floor < _floors.Count; floor++)
                {
                    var entry = _floors[floor];
                    entry.gameObject.SetActive(floor < floorCount);
                    if (floor < floorCount)
                    {
                        entry.transform.SetSiblingIndex(
                            _horizontalFloors ? floor : floorCount - floor
                        );
                        entry.Show(floor, floor == _floor, floor == currentFloor);
                    }
                }

                if (_missionPage != null)
                {
                    _missionPage.SetActive(missionPage);
                    _missionTab.ShowMissions(missionPage);
                    _missionTab.transform.SetAsLastSibling();
                    SetText(_title, missionPage ? "pdaMissionTab" : "pdaTitle");
                    foreach (var legend in _mapLegends)
                    {
                        legend.SetActive(!missionPage);
                    }
                }
            }

            var currentRoom = source.RoomAt(currentFloor, playerPosition);
            bool located = currentRoom != null && currentRoom.Explored;
            _pdaKey.Value = GameSettings.FormatKey(GameSettings.GetKey(GameKeyAction.PdaToggle));
            SetText(_hint, holding ? "pdaReceiverHint" : "pdaCloseHint");
            ReadMissions(source);
            bool showMap = !missionPage && !source.Unavailable;
            _map.gameObject.SetActive(showMap);
            if (showMap)
            {
                bool mapChanged = _map.Show(
                    source,
                    booths,
                    _floor,
                    playerPosition,
                    playerForward,
                    currentFloor,
                    located,
                    _missions
                );
                if (mapChanged)
                {
                    ShowMissionNumbers();
                    ShowEscapeElevator(source);
                }
                RefreshEscapeLabelOutline();
                ShowDefibrillators(source);
            }
            if (_missionPanel != null)
            {
                _missionPanel.Render(_missionEntries, missionPage ? -1 : _floor);
            }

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
            SetText(_emptyMap, source.Unavailable ? "pdaSignalLost" : "pdaEmptyMap");
            _emptyMap.gameObject.SetActive(!missionPage && (source.Unavailable || !hasRooms));
            _syncStatus.gameObject.SetActive(!missionPage && Time.unscaledTime < _syncUntil);
        }

        private void ShowDefibrillators(PdaMapSource source)
        {
            int count = 0;
            foreach (var station in source.Defibrillators)
            {
                if (_aedIcon == null || station == null || !station.IsSpawned)
                {
                    continue;
                }
                Vector3 position = station.transform.position;
                int floor = Mathf.FloorToInt((position.y + 0.5f) / 9f);
                var room = source.RoomAt(floor, position);
                if (floor != _floor || room == null || !room.Explored)
                {
                    continue;
                }
                if (count == _aedIcons.Count)
                {
                    var iconObject = new GameObject(
                        "AedMapIcon",
                        typeof(RectTransform),
                        typeof(CanvasRenderer),
                        typeof(UnityEngine.UI.Image)
                    );
                    iconObject.layer = _map.gameObject.layer;
                    iconObject.transform.SetParent(_map.transform, false);
                    var image = iconObject.GetComponent<UnityEngine.UI.Image>();
                    image.sprite = _aedIcon;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    image.rectTransform.sizeDelta = Vector2.one * 44f;
                    _aedIcons.Add(image);
                }
                var icon = _aedIcons[count++];
                icon.gameObject.SetActive(true);
                icon.rectTransform.anchoredPosition = _map.Project(
                    new Vector2(position.x, position.z)
                );
            }
            for (int index = count; index < _aedIcons.Count; index++)
            {
                _aedIcons[index].gameObject.SetActive(false);
            }
        }

        private void ReadMissions(PdaMapSource source)
        {
            _missionOrder.Clear();
            _missions.Clear();
            _missionEntries.Clear();
            _missionLinks.Refresh();
            foreach (var mission in Mission.All)
            {
                if (mission != null && mission.IsSpawned)
                {
                    _missionOrder.Add(mission);
                }
            }
            // Spawn IDs keep the same mission number on every peer and after map exchange.
            _missionOrder.Sort((a, b) => a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            for (int index = 0; index < _missionOrder.Count; index++)
            {
                var marker = new PdaMissionMarker(_missionOrder[index], index + 1);
                var pair = _missionLinks.Read(marker, source);
                if (pair.Paired)
                {
                    if (pair.Known)
                    {
                        _missionEntries.Add(new PdaMissionEntry(marker, pair));
                    }
                    if (pair.First.Known)
                    {
                        _missions.Add(
                            new PdaMissionMarker(marker.Mission, marker.Number, pair.First.Position)
                        );
                    }
                    if (pair.Second.Known)
                    {
                        _missions.Add(
                            new PdaMissionMarker(
                                marker.Mission,
                                marker.Number,
                                pair.Second.Position
                            )
                        );
                    }
                    continue;
                }
                var room = source.RoomAt(marker.Floor, marker.Position);
                if (room != null && room.Explored)
                {
                    _missions.Add(marker);
                    _missionEntries.Add(new PdaMissionEntry(marker, default));
                }
            }
        }

        private void ShowMissionNumbers()
        {
            if (_missionLabelTemplate == null)
            {
                return;
            }
            int count = 0;
            foreach (var marker in _missions)
            {
                if (marker.Floor != _floor)
                {
                    continue;
                }
                if (count == _missionLabels.Count)
                {
                    _missionLabels.Add(Instantiate(_missionLabelTemplate, _map.transform));
                }
                var label = _missionLabels[count++];
                label.gameObject.SetActive(true);
                label.text = marker.Number.ToString("00");
                var labelColor = new Color(0.33f, 1f, 0.63f);
                label.color = marker.Completed
                    ? PdaMissionMarker.CompletedColor(labelColor)
                    : labelColor;
                var placement = _map.MissionPlacement(marker);
                label.rectTransform.anchoredPosition =
                    placement.Position + placement.NumberOffset * placement.Scale;
                label.rectTransform.localScale = Vector3.one * placement.Scale;
            }
            for (int index = count; index < _missionLabels.Count; index++)
            {
                _missionLabels[index].gameObject.SetActive(false);
            }
        }

        private void ShowEscapeElevator(PdaMapSource source)
        {
            if (_escapeElevatorLabel != null)
            {
                _escapeElevatorLabel.gameObject.SetActive(false);
            }
            if (_missionLabelTemplate == null)
            {
                return;
            }
            foreach (var room in source.Rooms)
            {
                if (room.Floor != _floor || !room.EscapeElevator || !_map.IsElevatorKnown(room))
                {
                    continue;
                }
                if (_escapeElevatorLabel == null)
                {
                    _escapeElevatorLabel = Instantiate(_missionLabelTemplate, _map.transform);
                    _escapeElevatorLabel.name = "EscapeElevatorLabel";
                    _escapeElevatorLabel.rectTransform.sizeDelta = new Vector2(104f, 44f);
                    _escapeElevatorLabel.fontSize = 32f;
                    _escapeElevatorLabel.fontStyle = FontStyles.Bold;
                    _escapeElevatorLabel.alignment = TextAlignmentOptions.Center;
                    _escapeElevatorLabel.enableAutoSizing = false;
                }
                _escapeElevatorLabel.gameObject.SetActive(true);
                _escapeElevatorLabel.text = "EXIT";
                _escapeElevatorLabel.color = PdaMapGraphic.EscapeColor;
                _escapeElevatorLabel.rectTransform.anchoredPosition = _map.Project(
                    room.Area.center
                );
                break;
            }
        }

        private void RefreshEscapeLabelOutline()
        {
            if (
                _escapeElevatorLabel == null
                || !_escapeElevatorLabel.gameObject.activeSelf
                || _escapeElevatorLabel.fontSharedMaterial == _escapeLabelMaterial
            )
            {
                return;
            }

            // 언어 전환 후 비동기로 새 글꼴 재질이 적용될 수 있다.
            _escapeLabelMaterial = _escapeElevatorLabel.fontMaterial;
            _escapeLabelMaterial.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            _escapeLabelMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.15f);
            _escapeElevatorLabel.UpdateMeshPadding();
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
