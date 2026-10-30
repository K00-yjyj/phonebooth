using System.Text;
using FactoryEscape.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneMemoView : MonoBehaviour
    {
        public const float TabHeight = 96f;

        [SerializeField]
        private RectTransform _mapTab;

        [SerializeField]
        private RectTransform _memoTab;

        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private TMP_Text _text;
        private TelephoneBooth _phone;
        private Camera _camera;
        private RectTransform _map;
        private float _mapBottom;
        private float _mapTop;
        private bool _available;
        private TelephoneLineView _line;
        private bool _hasNote;
        private int _noteCode;
        private int _noteSide;
        private int _noteFloor;
        public bool IsOpen => _available && _content.activeSelf;

        private void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            ClearNote();
            _text.text = string.Empty;
        }

        private void OnLocaleChanged(Locale locale)
        {
            RefreshText();
        }

        public void BindMap(RectTransform map)
        {
            if (_map == map)
            {
                return;
            }
            _map = map;
            _mapBottom = _map
                .parent.InverseTransformPoint(
                    _map.TransformPoint(new Vector3(0f, _map.rect.yMin, 0f))
                )
                .y;
            _mapTop = _map
                .parent.InverseTransformPoint(
                    _map.TransformPoint(new Vector3(0f, _map.rect.yMax, 0f))
                )
                .y;
            RefreshAvailability(true);
        }

        public void OpenPhone(TelephoneBooth phone, Camera camera, TelephoneLineView line = null)
        {
            _phone = phone;
            _camera = camera;
            _line = line;
            ClearNote();
            _content.SetActive(false);
            _text.text = string.Empty;
            RefreshAvailability(true);
        }

        public void ClosePhone()
        {
            ClearNote();
            _text.text = string.Empty;
            _content.SetActive(false);
            _phone = null;
            _line = null;
            _available = false;
            gameObject.SetActive(false);
        }

        public void ShowMap()
        {
            _content.SetActive(false);
            _line?.ShowMap();
        }

        public void ShowMission()
        {
            if (!_available)
            {
                return;
            }
            if (_line != null && _line.IsAvailable)
            {
                _content.SetActive(false);
                _line.ShowRepair();
                return;
            }
            _content.SetActive(true);
            ClearNote();
            RefreshText();
            foreach (var note in SwitchboardNote.All)
            {
                if (note.Collected && note.BelongsTo(_phone))
                {
                    note.RequestRead();
                }
            }
        }

        public bool IsTabUnderCursor()
        {
            return _available
                && (
                    RectTransformUtility.RectangleContainsScreenPoint(
                        _mapTab,
                        Input.mousePosition,
                        _camera
                    )
                    || RectTransformUtility.RectangleContainsScreenPoint(
                        _memoTab,
                        Input.mousePosition,
                        _camera
                    )
                );
        }

        private void RefreshAvailability(bool force = false)
        {
            bool repair = _line != null && _line.IsAvailable;
            bool available = repair;
            foreach (var note in SwitchboardNote.All)
            {
                if (note != null && note.IsSpawned && note.BelongsTo(_phone))
                {
                    available = true;
                    break;
                }
            }
            if (!force && _available == available)
            {
                return;
            }
            _available = available;
            _memoTab
                .GetComponentInChildren<LocalizeStringEvent>(true)
                .StringReference.SetReference("Frontend", repair ? "lineTab" : "serviceMemoTab");
            if (!available)
            {
                ClearNote();
                _content.SetActive(false);
                _text.text = string.Empty;
            }
            gameObject.SetActive(available);
            if (_map == null)
            {
                return;
            }
            var parent = (RectTransform)_map.parent;
            float top = Mathf.Min(_mapTop, parent.rect.yMax - 32f);
            if (available)
            {
                var rect = (RectTransform)transform;
                float tabsBottom = parent
                    .InverseTransformPoint(
                        rect.TransformPoint(new Vector3(0f, rect.rect.yMax - TabHeight, 0f))
                    )
                    .y;
                top = Mathf.Min(top, tabsBottom - 16f);
            }
            float height = Mathf.Max(1f, top - _mapBottom);
            _map.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var position = _map.localPosition;
            position.y = _mapBottom + height * _map.pivot.y;
            _map.localPosition = position;
        }

        public bool HandleInput()
        {
            RefreshAvailability();
            if (!Input.GetMouseButtonDown(0) || !IsTabUnderCursor())
            {
                return IsOpen;
            }
            if (
                RectTransformUtility.RectangleContainsScreenPoint(
                    _mapTab,
                    Input.mousePosition,
                    _camera
                )
            )
            {
                ShowMap();
                return true;
            }
            if (
                RectTransformUtility.RectangleContainsScreenPoint(
                    _memoTab,
                    Input.mousePosition,
                    _camera
                )
            )
            {
                ShowMission();
                return true;
            }
            return IsOpen;
        }

        public void ShowNote(int code, int side, int floor)
        {
            if (!IsOpen)
            {
                return;
            }
            _hasNote = true;
            _noteCode = code;
            _noteSide = side;
            _noteFloor = floor;
            RefreshText();
        }

        private void ClearNote()
        {
            _hasNote = false;
            _noteCode = 0;
            _noteSide = 0;
            _noteFloor = 0;
        }

        private void RefreshText()
        {
            if (!IsOpen)
            {
                return;
            }
            if (!_hasNote)
            {
                _text.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteMissing"
                );
                return;
            }
            var text = new StringBuilder();
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteTitle"
                )
            );
            text.Append($"  {_noteFloor + 1}F / {(_noteSide == 0 ? "A" : "B")}\n\n");
            for (int wire = 0; wire < 4; wire++)
            {
                text.Append(
                    LocalizationSettings.StringDatabase.GetLocalizedString(
                        "Frontend",
                        "wireShape" + wire
                    )
                );
                text.Append($"     →     {(_noteCode >> (wire * 3)) & 7}\n");
            }
            text.Append("\n");
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteOnlyHere"
                )
            );
            _text.text = text.ToString();
        }
    }
}
