using System.Collections.Generic;
using System.Globalization;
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
        public const float TabTopInset = 16f;

        [SerializeField]
        private RectTransform _mapTab;

        [SerializeField]
        private RectTransform _memoTab;

        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private GameObject _missionBackground;

        [SerializeField]
        private TMP_Text _text;
        private TelephoneBooth _phone;
        private Camera _camera;
        private RectTransform _map;
        private CanvasGroup _mapVisibility;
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
            SetMapVisible(true);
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
            var parent = map.parent;
            var mapChildren = new List<Transform>();
            foreach (Transform child in parent)
            {
                if (child != transform && child.GetComponent<TelephoneLineView>() == null)
                {
                    mapChildren.Add(child);
                }
            }
            var layer = new GameObject(
                "Telephone map content",
                typeof(RectTransform),
                typeof(CanvasGroup)
            );
            var rect = (RectTransform)layer.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetAsFirstSibling();
            foreach (var child in mapChildren)
            {
                child.SetParent(rect, false);
            }
            _mapVisibility = layer.GetComponent<CanvasGroup>();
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
            SetMapVisible(_line == null || !_line.IsOpen);
        }

        public void ClosePhone()
        {
            ClearNote();
            _text.text = string.Empty;
            _content.SetActive(false);
            _phone = null;
            _line = null;
            _available = false;
            SetMapVisible(true);
            gameObject.SetActive(false);
        }

        public void ShowMap()
        {
            _content.SetActive(false);
            _line?.ShowMap();
            SetMapVisible(true);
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
                SetMapVisible(false);
                return;
            }
            _content.SetActive(true);
            SetMapVisible(false);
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

        private void SetMapVisible(bool visible)
        {
            if (_missionBackground != null)
            {
                _missionBackground.SetActive(!visible);
            }
            if (_mapVisibility == null)
            {
                return;
            }
            _mapVisibility.alpha = visible ? 1f : 0f;
            _mapVisibility.interactable = visible;
            _mapVisibility.blocksRaycasts = visible;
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
                SetMapVisible(true);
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
                        rect.TransformPoint(
                            new Vector3(0f, rect.rect.yMax - TabTopInset - TabHeight, 0f)
                        )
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
            text.Append("<line-height=1.35em>");
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteTitle"
                )
            );
            text.Append($"  {_noteFloor + 1}F / {(_noteSide == 0 ? "A" : "B")}\n\n");
            var wireLabels = new string[4];
            float labelWidth = 0f;
            for (int wire = 0; wire < 4; wire++)
            {
                wireLabels[wire] = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "wireShape" + wire
                );
                labelWidth = Mathf.Max(labelWidth, _text.GetPreferredValues(wireLabels[wire]).x);
            }
            float gap = _text.fontSize * 0.35f;
            float arrowWidth = _text.GetPreferredValues("→").x;
            string columns = string.Format(
                CultureInfo.InvariantCulture,
                "<pos={0:0.##}>→<pos={1:0.##}>",
                labelWidth + gap,
                labelWidth + gap * 2f + arrowWidth
            );
            for (int wire = 0; wire < wireLabels.Length; wire++)
            {
                text.Append(wireLabels[wire]);
                text.Append(columns);
                text.Append((_noteCode >> (wire * 3)) & 7);
                text.Append('\n');
            }
            text.Append("\n<size=90%>");
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteOnlyHere"
                )
            );
            text.Append("</size></line-height>");
            _text.text = text.ToString();
        }
    }
}
