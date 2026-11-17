using System.Collections.Generic;
using FactoryEscape.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Image = UnityEngine.UI.Image;
using Outline = UnityEngine.UI.Outline;

namespace FactoryEscape.Telephone
{
    internal sealed class TelephoneBroadcastView
    {
        private enum Page
        {
            Broadcast,
            Map,
            Memo,
        }

        private static readonly Color _green = new Color32(145, 244, 187, 255);
        private static readonly Color _dim = new Color32(128, 178, 154, 255);
        private static readonly Color _amber = new Color32(255, 205, 117, 255);
        private static readonly Color _line = new Color32(44, 92, 67, 255);
        private static readonly Color _surface = new Color32(10, 25, 18, 255);
        private static readonly Color _selected = new Color32(25, 70, 46, 255);
        private static readonly Color _liveSurface = new Color32(48, 35, 16, 255);
        private static readonly Color _disabledSurface = new Color32(8, 20, 15, 255);
        private static readonly Color _disabledLine = new Color32(28, 45, 36, 255);
        private static readonly Color _disabledText = new Color32(102, 127, 115, 255);

        private readonly TelephoneBooth _booth;
        private readonly TelephoneMemoView _memo;
        private readonly TMP_FontAsset _font;
        private readonly Image _panel;
        private readonly Image[] _tabs = new Image[3];
        private readonly TMP_Text[] _tabLabels = new TMP_Text[3];
        private readonly Image[] _tabUnderlines = new Image[3];
        private readonly List<(
            int Floor,
            ulong Mask,
            Image Button,
            Outline Border,
            TMP_Text Number,
            TMP_Text Hint,
            bool IsBusy
        )> _floors = new List<(int, ulong, Image, Outline, TMP_Text, TMP_Text, bool)>();
        private readonly TMP_Text _targetLabel;
        private readonly TMP_Text _target;
        private readonly TMP_Text _copy;
        private readonly TMP_Text _floorLabel;
        private readonly TMP_Text _status;
        private readonly Image _statusBackground;
        private readonly Image _action;
        private readonly Outline _actionBorder;
        private readonly TMP_Text _actionLabel;
        private readonly TMP_Text _actionIcon;
        private readonly TMP_Text _footer;
        private readonly TMP_Text _hangUp;
        private readonly float _tabWidth;

        private Page _page;
        private ulong _selectedFloors;
        private ulong _listedFloors;
        private bool _shownLive;
        private ulong _shownFloors;
        private bool _canStart;
        private bool _memoAvailable;
        private BoothState _shownBoothState;
        private bool _dirty;
        private Locale _locale;
        private KeyCode _interactKey;

        internal TelephoneBroadcastView(
            RectTransform parent,
            TMP_FontAsset font,
            TelephoneBooth booth,
            TelephoneMemoView memo
        )
        {
            _booth = booth;
            _memo = memo;
            _font = font;
            _tabWidth = parent.rect.width - 40f;
            _panel = Box(
                parent,
                "Floor broadcast",
                new Rect(20, 112, _tabWidth, parent.rect.height - 128),
                new Color32(6, 18, 11, 255)
            );
            RectTransform body = _panel.rectTransform;
            _targetLabel = Label(body, "Target label", new Rect(42, 38, 320, 52), 32, _dim);
            _target = Label(body, "Target floor", new Rect(42, 95, 585, 160), 75, _green);
            _target.enableAutoSizing = true;
            _target.fontSizeMin = 34;
            _target.fontSizeMax = 75;
            _copy = Label(body, "Broadcast instruction", new Rect(42, 268, 900, 64), 32, _green);
            _statusBackground = Box(body, "Broadcast state", new Rect(725, 43, 220, 49), _surface);
            _status = Label(
                _statusBackground.rectTransform,
                "Status",
                new Rect(0, 0, 220, 49),
                28,
                _green,
                TextAlignmentOptions.MidlineGeoAligned
            );
            Box(body, "Floor divider", new Rect(995, 42, 2, 570), _line);
            _floorLabel = Label(body, "Floor heading", new Rect(1023, 38, 284, 52), 32, _dim);
            _action = Box(body, "Start or end broadcast", new Rect(42, 353, 332, 94), _selected);
            _actionBorder = Border(_action);
            _actionLabel = Label(
                _action.rectTransform,
                "Action label",
                new Rect(19, 0, 244, 94),
                36,
                _green,
                TextAlignmentOptions.MidlineGeoAligned
            );
            _actionIcon = Label(
                _action.rectTransform,
                "Action symbol",
                new Rect(263, 0, 50, 94),
                23,
                _green,
                TextAlignmentOptions.MidlineGeoAligned
            );
            float footerY = body.rect.height - 78f;
            Box(body, "Footer divider", new Rect(42, footerY, _tabWidth - 84, 2), _line);
            _footer = Label(body, "Broadcast scope", new Rect(42, footerY + 2, 610, 61), 28, _dim);
            _hangUp = Label(
                body,
                "Hang up",
                new Rect(_tabWidth - 456, footerY + 2, 414, 61),
                28,
                _dim,
                TextAlignmentOptions.MidlineRight
            );

            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i] = Box(parent, (Page)i + " tab", new Rect(20, 16, 1, 96), _surface);
                RectTransform tab = _tabs[i].rectTransform;
                _tabLabels[i] = Label(
                    tab,
                    "Tab label",
                    new Rect(0, 0, 1, 96),
                    34,
                    _green,
                    TextAlignmentOptions.MidlineGeoAligned
                );
                _tabUnderlines[i] = Box(tab, "Tab underline", new Rect(0, 94, 1, 2), _line);
            }
        }

        internal void Open()
        {
            foreach (var floor in _floors)
            {
                Object.Destroy(floor.Button.gameObject);
            }
            _floors.Clear();

            var floors = new SortedSet<int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));
            foreach (var booth in TelephoneBooth.All)
            {
                floors.Add(booth.Floor);
            }
            _listedFloors = 0;
            AddDestination(-1, TelephoneBooth.AllBroadcastFloors);
            foreach (int floor in floors)
            {
                ulong mask = TelephoneBooth.BroadcastFloorMask(floor);
                if (mask != 0)
                {
                    _listedFloors |= mask;
                    AddDestination(floor, mask);
                }
            }

            _selectedFloors = 0;
            Show(Page.Broadcast);
            Refresh();
        }

        private void AddDestination(int floor, ulong mask)
        {
            bool all = mask == TelephoneBooth.AllBroadcastFloors;
            var button = Box(
                _panel.rectTransform,
                all ? "Broadcast all floors" : $"Broadcast floor {floor + 1}",
                new Rect(1023, 107 + 95 * _floors.Count, 292, 79),
                _surface
            );
            var number = Label(
                button.rectTransform,
                "Floor",
                new Rect(14, 0, 264, 79),
                all ? 33 : 44,
                _green,
                TextAlignmentOptions.MidlineGeoAligned
            );
            if (all)
            {
                number.enableAutoSizing = true;
                number.fontSizeMin = 22;
                number.fontSizeMax = 33;
            }
            var hint = Label(
                button.rectTransform,
                "Floor status",
                new Rect(all ? 164 : 126, 0, all ? 111 : 149, 79),
                25,
                _dim,
                TextAlignmentOptions.MidlineRight
            );
            _floors.Add((floor, mask, button, Border(button), number, hint, false));
        }

        internal bool HandleInput(Camera camera)
        {
            _memo?.RefreshAvailability();
            if (_page == Page.Memo && _memo?.IsAvailable != true)
            {
                Show(Page.Map);
            }

            Refresh();
            return (Input.GetMouseButtonDown(0) && Click(Input.mousePosition, camera))
                || _page != Page.Map;
        }

        private bool Click(Vector2 point, Camera camera)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (Hit(_tabs[i], point, camera))
                {
                    Show((Page)i);
                    Refresh();
                    return true;
                }
            }

            if (_page != Page.Broadcast)
            {
                return false;
            }

            if (Hit(_action, point, camera))
            {
                if (_booth.IsBroadcasting)
                {
                    _booth.RequestStopBroadcast();
                }
                else if (_canStart)
                {
                    _booth.RequestBroadcast(_selectedFloors);
                }
            }
            else if (!_booth.IsBroadcasting)
            {
                foreach (var floor in _floors)
                {
                    if (
                        Hit(floor.Button, point, camera)
                        && (!floor.IsBusy || IncludesDestination(_selectedFloors, floor.Mask))
                    )
                    {
                        ToggleDestination(floor.Mask);
                        break;
                    }
                }
            }

            Refresh();
            return true;
        }

        private static bool IncludesDestination(ulong selection, ulong destination) =>
            (selection & destination) == destination;

        private void ToggleDestination(ulong mask)
        {
            if (mask == TelephoneBooth.AllBroadcastFloors)
            {
                _selectedFloors = _selectedFloors == mask ? 0 : mask;
            }
            else
            {
                if (_selectedFloors == TelephoneBooth.AllBroadcastFloors)
                {
                    _selectedFloors = _listedFloors;
                }
                _selectedFloors ^= mask;
            }
            _dirty = true;
        }

        private void Show(Page page)
        {
            _page = page;
            if (page == Page.Memo)
            {
                _memo.ShowMission();
            }
            else
            {
                _memo?.ShowMap();
            }
            _panel.gameObject.SetActive(page == Page.Broadcast);
            _dirty = true;
        }

        private void Refresh()
        {
            ulong busyFloors = _booth.BusyBroadcastFloors;
            for (int i = 0; i < _floors.Count; i++)
            {
                var floor = _floors[i];
                bool busy = (floor.Mask & busyFloors) != 0;
                if (floor.IsBusy != busy)
                {
                    floor.IsBusy = busy;
                    _floors[i] = floor;
                    _dirty = true;
                }
            }

            bool live = _booth.IsBroadcasting;
            ulong target = live ? _booth.BroadcastFloors : _selectedFloors;
            bool targetBusy = (target & busyFloors) != 0;
            bool available = _memo?.IsAvailable == true;
            BoothState boothState = _booth.State;
            bool canStart = target != 0 && boothState == BoothState.OffHook && !targetBusy;
            var locale = LocalizationSettings.SelectedLocale;
            var interactKey = GameSettings.GetKey(GameControlAction.Interact);
            if (
                !_dirty
                && live == _shownLive
                && target == _shownFloors
                && _memoAvailable == available
                && _shownBoothState == boothState
                && _canStart == canStart
                && _locale == locale
                && _interactKey == interactKey
            )
            {
                return;
            }
            _dirty = false;
            _shownLive = live;
            _shownFloors = target;
            _memoAvailable = available;
            _canStart = canStart;
            _shownBoothState = boothState;
            _locale = locale;
            _interactKey = interactKey;

            float width = _tabWidth / (available ? 3f : 2f);
            _tabs[(int)Page.Memo].gameObject.SetActive(available);
            for (int i = 0; i < _tabs.Length; i++)
            {
                var tab = _tabs[i].rectTransform;
                tab.anchoredPosition = new Vector2(20 + i * width, -16);
                tab.sizeDelta = new Vector2(width - 1f, 96);
                _tabLabels[i].rectTransform.sizeDelta = new Vector2(width - 1f, 96);
                _tabUnderlines[i].rectTransform.sizeDelta = new Vector2(width - 1f, 2);
                bool selected = i == (int)_page;
                bool liveTab = live && i == (int)Page.Broadcast;
                _tabs[i].color = selected ? _selected : _surface;
                _tabLabels[i].color = selected ? _green : _dim;
                _tabUnderlines[i].color = selected ? _green : _line;
                if (liveTab)
                {
                    _tabs[i].color = _liveSurface;
                    _tabLabels[i].color = _tabUnderlines[i].color = _amber;
                }
            }

            _tabLabels[(int)Page.Map].text = Text("serviceMapTab");
            _tabLabels[(int)Page.Memo].text = Text("serviceMemoTab");
            _tabLabels[(int)Page.Broadcast].text =
                live && _page != Page.Broadcast ? $"■ {Text("phonePaLive")}" : Text("phonePaTab");
            _targetLabel.text = Text("phonePaTarget");
            _floorLabel.text = Text("pdaFloorSelect");
            _target.text = FormatTargets(target);
            _status.text = $"■ {Text(live ? "phonePaLive" : "phonePaReady")}";
            _status.color = live ? _amber : _green;
            _statusBackground.color = live ? _liveSurface : _surface;
            if (live)
            {
                _copy.text = Text("phonePaSpeak");
            }
            else if (boothState != BoothState.OffHook)
            {
                _copy.text = Text("phonePaCallBusy");
            }
            else if (targetBusy)
            {
                _copy.text = Text("phonePaTargetBusy");
            }
            else
            {
                _copy.text = target switch
                {
                    0 => Text("phonePaPickFloor"),
                    TelephoneBooth.AllBroadcastFloors => Text("phonePaAudienceAll"),
                    _ => Text("phonePaAudience"),
                };
            }
            _action.color = canStart ? _selected : _surface;
            _actionBorder.effectColor = canStart ? _green : _line;
            _actionLabel.color = _actionIcon.color = canStart ? _green : _dim;
            if (live)
            {
                _action.color = _liveSurface;
                _actionBorder.effectColor = _amber;
                _actionLabel.color = _actionIcon.color = _amber;
            }
            _actionLabel.text = Text(live ? "phonePaStop" : "phonePaStart");
            _actionIcon.text = live ? "■" : "▶";
            _footer.text = string.Empty;
            if (live)
            {
                _footer.text =
                    target == TelephoneBooth.AllBroadcastFloors
                        ? Text("phonePaSendingAll")
                        : string.Format(Text("phonePaSendingTo"), _target.text);
            }
            _hangUp.text =
                $"[{GameSettings.FormatKey(interactKey)}] {Text("interactionBoothHangUp")}";

            foreach (var floor in _floors)
            {
                bool selected = IncludesDestination(target, floor.Mask) && !floor.IsBusy;
                floor.Button.color = selected ? _selected : _surface;
                floor.Border.effectColor = selected ? _green : _line;
                floor.Number.color = !live || selected ? _green : _dim;
                floor.Hint.color = _dim;
                if (floor.IsBusy)
                {
                    floor.Button.color = _disabledSurface;
                    floor.Border.effectColor = _disabledLine;
                    floor.Number.color = floor.Hint.color = _disabledText;
                }
                bool all = floor.Mask == TelephoneBooth.AllBroadcastFloors;
                floor.Number.text = all
                    ? Text("phonePaAllFloors")
                    : Format("phonePaFloor", floor.Floor + 1);
                floor.Hint.text = string.Empty;
                if (floor.IsBusy)
                {
                    floor.Hint.text = Text("phonePaLive");
                }
                else if (floor.Floor == _booth.Floor)
                {
                    floor.Hint.text = Text("pdaCurrentFloor");
                }
                else if (!all && selected)
                {
                    floor.Hint.text = Text("phonePaSelected");
                }

                float labelWidth = 264f;
                if (!string.IsNullOrEmpty(floor.Hint.text))
                {
                    labelWidth = all ? 145f : 112f;
                }

                floor.Number.rectTransform.SetSizeWithCurrentAnchors(
                    RectTransform.Axis.Horizontal,
                    labelWidth
                );
            }
        }

        private string FormatTargets(ulong target)
        {
            if (target == 0)
            {
                return "—";
            }
            if (target == TelephoneBooth.AllBroadcastFloors)
            {
                return Text("phonePaAllFloors");
            }

            var labels = new List<string>();
            for (int i = _floors.Count - 1; i >= 0; i--)
            {
                var floor = _floors[i];
                if (IncludesDestination(target, floor.Mask))
                {
                    labels.Add(Format("phonePaFloor", floor.Floor + 1));
                }
            }
            return string.Join(", ", labels);
        }

        private static bool Hit(Image box, Vector2 point, Camera camera) =>
            box.gameObject.activeInHierarchy
            && RectTransformUtility.RectangleContainsScreenPoint(box.rectTransform, point, camera);

        private static string Text(string key) =>
            LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);

        private static string Format(string key, int value) => string.Format(Text(key), value);

        private static Outline Border(Image image)
        {
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.5f, 1.5f);
            outline.effectColor = _line;
            return outline;
        }

        private static Image Box(Transform parent, string name, Rect area, Color color)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image));
            Place((RectTransform)box.transform, parent, area);
            var image = box.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Label(
            Transform parent,
            string name,
            Rect area,
            float size,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft
        )
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Place((RectTransform)label.transform, parent, area);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static void Place(RectTransform rect, Transform parent, Rect area)
        {
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(area.x, -area.y);
            rect.sizeDelta = area.size;
        }
    }
}
