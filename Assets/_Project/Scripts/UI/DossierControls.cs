using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    public sealed class DossierControls : MonoBehaviour
    {
        [SerializeField]
        private TMP_FontAsset _font;
        private readonly LocalizedTmpFont _labelFont = new()
        {
            TableReference = "FrontendFonts",
            TableEntryReference = "UI",
        };
        private readonly Dictionary<KeyCode, Rect> _caps = new();
        private readonly List<GameObject> _generated = new();
        private readonly List<Binding> _bindings = new();
        private static readonly KeyCode[] _keys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        private GameSettingsData _draft;
        private Binding _waiting;
        private int _captureFrame = -1;
        private DossierDrawing _drawing;
        private TMP_Text _hint;
        private string _message;
        private bool _building;
        private static readonly Color _movement = Hex("3c423b");
        private static readonly Color _items = Hex("5c2f16");
        private static readonly Color _light = Hex("374448");
        private static readonly Color _pda = Hex("522a30");
        private static readonly Color _emote = Hex("564135");

        private sealed class Binding
        {
            public GameControlAction? Legacy;
            public GameKeyAction Action;
            public string Ko,
                En;
            public Vector2 Position;
            public Color Color;
            public float Width;
        }

        // A captured arrow must not also turn the page later in the same frame.
        public bool IsCapturing => _waiting != null || _captureFrame == Time.frameCount;

        public bool HasChanges
        {
            get
            {
                if (_draft == null)
                {
                    return false;
                }
                var saved = GameSettings.GetSaved();
                if (
                    _draft.MouseSensitivity != saved.MouseSensitivity
                    || _draft.ToggleCrouch != saved.ToggleCrouch
                )
                {
                    return true;
                }
                foreach (var binding in _bindings)
                {
                    var savedKey = binding.Legacy.HasValue
                        ? saved.Keys[(int)binding.Legacy.Value]
                        : saved.GetKey(binding.Action);
                    if (Key(binding) != savedKey)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void OnEnable()
        {
            _draft = GameSettings.Current.Copy();
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
            BuildBindings();
            _labelFont.AssetChanged += OnLabelFont;
            Rebuild();
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            _labelFont.AssetChanged -= OnLabelFont;
            _waiting = null;
        }

        private void OnLabelFont(TMP_FontAsset font)
        {
            var operation = _labelFont.CurrentLoadingOperationHandle;
            if (
                !operation.IsValid()
                || !operation.IsDone
                || operation.Result != font
                || font == null
            )
            {
                return;
            }
            // Leaders and brackets must use the same font metrics as the visible labels.
            _font = font;
            Rebuild();
        }

        private void OnLocale(Locale locale)
        {
            _draft.Language = GameSettings.Current.Language;
            Rebuild();
        }

        private void BuildBindings()
        {
            _bindings.Clear();
            Add(GameControlAction.MoveLeft, null, "왼쪽", "Left", 991, 1032, _movement, 110);
            Add(GameControlAction.MoveForward, null, "앞", "Forward", 1102, 1032, _movement, 110);
            Add(GameControlAction.MoveBackward, null, "뒤", "Back", 1213, 1032, _movement, 110);
            Add(GameControlAction.MoveRight, null, "오른쪽", "Right", 1324, 1032, _movement, 110);
            Add(null, "player.shove", "팀원 밀기", "Push teammate", 1436, 1032, _movement, 202);
            Add(GameControlAction.Sprint, null, "달리기", "Sprint", 802, 825, _movement, 174);
            Add(GameControlAction.Crouch, null, "앉기", "Crouch", 802, 944, _movement, 174);
            Add(GameControlAction.Interact, null, "상호작용", "Interact", 1280, 487, _items, 215);
            Add(null, GameKeyAction.ItemUse, "아이템 사용", "Use item", 1280, 540, _items, 215);
            Add(
                null,
                GameKeyAction.FlashlightReload,
                "배터리 교체",
                "Replace battery",
                1520,
                487,
                _light,
                225
            );
            Add(
                null,
                GameKeyAction.FlashlightToggle,
                "손전등",
                "Flashlight",
                1652,
                1032,
                _light,
                164
            );
            Add(null, "item.drop", "아이템 버리기", "Drop item", 1830, 1032, _items, 210);
            Add(null, "emote.wheel", "감정 표현", "Emotes", 1760, 487, _emote, 215);
            Add(
                null,
                GameKeyAction.PdaToggle,
                "PDA\n(지도/미션현황)",
                "PDA\n(Map/Missions)",
                802,
                698,
                _pda,
                174
            );
        }

        private void Add(
            GameControlAction? legacy,
            string id,
            string ko,
            string en,
            float x,
            float y,
            Color color,
            float width
        )
        {
            var action = id == null ? null : GameKeyAction.Find(id);
            if (legacy == null && action == null)
            {
                return;
            }
            _bindings.Add(
                new Binding
                {
                    Legacy = legacy,
                    Action = action,
                    Ko = ko,
                    En = en,
                    Position = new Vector2(x + 32, y),
                    Color = color,
                    Width = width,
                }
            );
        }

        private KeyCode Key(Binding b) =>
            b.Legacy.HasValue ? _draft.Keys[(int)b.Legacy.Value] : _draft.GetKey(b.Action);

        private void Update()
        {
            if (_waiting == null)
            {
                return;
            }
            foreach (var key in _keys)
            {
                if (key == KeyCode.None || key >= KeyCode.Mouse0 || !Input.GetKeyDown(key))
                {
                    continue;
                }
                TryAssignKey(key);
                break;
            }
        }

        public void BeginRebind(string id)
        {
            _waiting = _bindings.Find(b => (b.Legacy?.ToString() ?? b.Action.Id) == id);
            _message = null;
            Rebuild();
        }

        public bool TryAssignKey(KeyCode key)
        {
            if (
                _waiting == null
                || key == KeyCode.None
                || key >= KeyCode.Mouse0
                || !Enum.IsDefined(typeof(KeyCode), key)
            )
            {
                return false;
            }
            if (key == KeyCode.Escape)
            {
                CancelCapture();
                return false;
            }
            _captureFrame = Time.frameCount;
            if (
                GameSettings.HasKeyConflict(
                    _draft,
                    key,
                    _waiting.Legacy.HasValue ? (int)_waiting.Legacy.Value : -1,
                    _waiting.Action
                )
            )
            {
                _message = DossierText.Korean
                    ? "이미 사용 중인 키입니다. 다른 키를 입력하세요."
                    : "This key is already assigned. Choose another key.";
                Rebuild();
                return false;
            }
            if (_waiting.Legacy.HasValue)
            {
                _draft.Keys[(int)_waiting.Legacy.Value] = key;
            }
            else
            {
                _draft.SetKey(_waiting.Action, key);
            }
            _waiting = null;
            _message = null;
            GameSettings.Preview(_draft);
            Rebuild();
            return true;
        }

        public void CancelCapture()
        {
            if (_waiting != null)
            {
                _captureFrame = Time.frameCount;
            }
            _waiting = null;
            _message = null;
            if (isActiveAndEnabled)
            {
                Rebuild();
            }
        }

        public void Apply()
        {
            _waiting = null;
            // Only controls are owned by this sheet; preserve audio/display changes made elsewhere.
            var merged = GameSettings.GetSaved();
            merged.Keys = (KeyCode[])_draft.Keys.Clone();
            merged.ActionKeys = (ActionKeyBinding[])_draft.ActionKeys.Clone();
            merged.MouseSensitivity = _draft.MouseSensitivity;
            merged.ToggleCrouch = _draft.ToggleCrouch;
            merged.Language = GameSettings.Current.Language;
            GameSettings.Save(merged);
            _draft = merged.Copy();
            Rebuild();
        }

        public void Discard()
        {
            _waiting = null;
            _draft = GameSettings.GetSaved();
            GameSettings.Preview(_draft);
            if (isActiveAndEnabled)
            {
                Rebuild();
            }
        }

        public void ResetControls()
        {
            var defaults = new GameSettingsData();
            _draft.Keys = defaults.Keys;
            _draft.ActionKeys = defaults.ActionKeys;
            _draft.MouseSensitivity = defaults.MouseSensitivity;
            _draft.ToggleCrouch = defaults.ToggleCrouch;
            _waiting = null;
            GameSettings.Preview(_draft);
            Rebuild();
        }

        private void Rebuild()
        {
            if (_building || _draft == null)
            {
                return;
            }
            _building = true;
            foreach (var obj in _generated)
            {
                obj.SetActive(false);
                Destroy(obj);
            }
            _generated.Clear();
            var root = DossierUi.Full(transform, "InteractiveKeyboard");
            _generated.Add(root.gameObject);
            _drawing = DossierUi
                .Full(root, "PencilStrokes")
                .gameObject.AddComponent<DossierDrawing>();
            _drawing.raycastTarget = false;
            DrawKeyboard(root);
            foreach (var binding in _bindings)
            {
                DrawBinding(root, binding);
            }
            DrawFixedInputs(root);
            DrawSettings(root);
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "LogoUnderline" || image.name == "LogoUnderlineTrack")
                {
                    image.gameObject.SetActive(false);
                }
            }
            string hint = DossierText.Korean
                ? "키 또는 동작 이름을 눌러 변경"
                : "Select a key or action to rebind";
            if (_waiting != null)
            {
                hint = DossierText.Korean
                    ? "새 키를 입력하세요. Esc로 취소할 수 있습니다."
                    : "Press a new key. Esc cancels.";
            }
            hint = _message ?? hint;
            _hint = DossierUi.Text(
                root,
                "BindingHint",
                hint,
                _font,
                1610,
                430,
                770,
                45,
                25,
                DossierUi.Ink
            );
            _hint.alignment = TextAlignmentOptions.TopRight;
            _building = false;
        }

        private void DrawKeyboard(Transform root)
        {
            _caps.Clear();
            _drawing.Box(new Rect(1005, 653, 1040, 334), new Color(.2f, .19f, .15f, .7f), 1.4f);
            string[][] rows =
            {
                new[]
                {
                    "BackQuote",
                    "Alpha1",
                    "Alpha2",
                    "Alpha3",
                    "Alpha4",
                    "Alpha5",
                    "Alpha6",
                    "Alpha7",
                    "Alpha8",
                    "Alpha9",
                    "Alpha0",
                    "Minus",
                    "Equals",
                    "Backspace",
                },
                new[]
                {
                    "Tab",
                    "Q",
                    "W",
                    "E",
                    "R",
                    "T",
                    "Y",
                    "U",
                    "I",
                    "O",
                    "P",
                    "LeftBracket",
                    "RightBracket",
                    "Backslash",
                },
                new[]
                {
                    "CapsLock",
                    "A",
                    "S",
                    "D",
                    "F",
                    "G",
                    "H",
                    "J",
                    "K",
                    "L",
                    "Semicolon",
                    "Quote",
                    "Return",
                },
                new[]
                {
                    "LeftShift",
                    "Z",
                    "X",
                    "C",
                    "V",
                    "B",
                    "N",
                    "M",
                    "Comma",
                    "Period",
                    "Slash",
                    "RightShift",
                },
                new[]
                {
                    "LeftControl",
                    "LeftWindows",
                    "LeftAlt",
                    "Space",
                    "RightAlt",
                    "RightWindows",
                    "Menu",
                    "RightControl",
                },
            };
            float[][] widths =
            {
                new[] { 1f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2 },
                new[] { 1.5f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5f },
                new[] { 1.75f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25f },
                new[] { 2.25f, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.75f },
                new[] { 1.25f, 1.25f, 1.25f, 6.25f, 1.25f, 1.25f, 1.25f, 1.25f },
            };
            for (int row = 0; row < rows.Length; row++)
            {
                float x = 1012;
                for (int column = 0; column < rows[row].Length; column++)
                {
                    var code = (KeyCode)Enum.Parse(typeof(KeyCode), rows[row][column]);
                    float width = widths[row][column] * (1024f / 15f);
                    var rect = new Rect(x, 660 + row * 64, width - 7, 56);
                    _caps.Add(code, rect);
                    var binding = _bindings.Find(b => Key(b) == code);
                    Color tint = binding == null ? new Color(.22f, .21f, .18f, .5f) : binding.Color;
                    _drawing.Box(rect, tint, binding == null ? 1.3f : 4f);
                    if (binding != null)
                    {
                        var fill = tint;
                        fill.a = .14f;
                        DossierUi.Fill(
                            root,
                            "PencilTint",
                            rect.x + 3,
                            rect.y + 3,
                            rect.width - 6,
                            rect.height - 6,
                            fill
                        );
                    }
                    // Fixed slot hints must stay readable without disabled-button fading.
                    if (
                        binding == null
                        && code
                            is KeyCode.Alpha1
                                or KeyCode.Alpha2
                                or KeyCode.Alpha3
                                or KeyCode.Alpha4
                    )
                    {
                        var slotLabel = DossierUi.Text(
                            root,
                            "Key_" + code,
                            KeyName(code),
                            _font,
                            rect.x,
                            rect.y,
                            rect.width,
                            rect.height,
                            30,
                            DossierUi.Ink,
                            true
                        );
                        slotLabel.textWrappingMode = TextWrappingModes.NoWrap;
                        x += width;
                        continue;
                    }
                    var button = DossierUi.Button(
                        root,
                        "Key_" + code,
                        KeyName(code),
                        _font,
                        rect.x,
                        rect.y,
                        rect.width,
                        rect.height,
                        widths[row][column] > 1 ? 22 : 30,
                        DossierUi.Ink
                    );
                    button.GetComponentInChildren<TMP_Text>().textWrappingMode =
                        TextWrappingModes.NoWrap;
                    if (binding == null)
                    {
                        button.interactable = false;
                    }
                    else
                    {
                        var matching = _bindings.FindAll(b => Key(b) == code);
                        button.onClick.AddListener(() =>
                        {
                            int index = matching.IndexOf(_waiting);
                            _waiting = matching[(index + 1) % matching.Count];
                            Rebuild();
                        });
                    }
                    x += width;
                }
            }
        }

        private void DrawBinding(Transform root, Binding binding)
        {
            Vector2 p = binding.Position;
            string key = KeyName(Key(binding));
            if (_waiting == binding)
            {
                key = DossierText.Korean ? "새 키 입력…" : "New key…";
            }
            string label = DossierText.Korean ? binding.Ko : binding.En;
            bool inline =
                binding.Legacy == GameControlAction.Interact
                || binding.Action?.Id == GameKeyAction.ItemUse;
            float height = inline ? 45 : 110;
            var hit = DossierUi.Button(
                root,
                "Binding_" + (binding.Legacy?.ToString() ?? binding.Action.Id),
                "",
                _font,
                p.x - 7,
                p.y - 6,
                binding.Width + 14,
                height,
                28,
                DossierUi.Ink,
                () =>
                {
                    _waiting = binding;
                    _message = null;
                    Rebuild();
                }
            );
            var keyRect = KeyLabel(
                root,
                "BindingKey",
                key,
                p,
                binding.Color,
                inline ? 90 : binding.Width - 14
            );
            bool pda = binding.Action?.Id == GameKeyAction.PdaToggle;
            bool movement =
                binding.Legacy.HasValue && binding.Legacy.Value <= GameControlAction.MoveRight;
            float actionSize = DossierText.Korean ? 25 : 22;
            var actionLabel = DossierUi.Text(
                root,
                "Action",
                pda ? "PDA" : label,
                _font,
                inline ? keyRect.xMax + 12 : p.x + 9,
                p.y + (inline ? 0 : 42),
                binding.Width,
                75,
                movement ? actionSize : 27,
                DossierUi.Ink
            );
            actionLabel.textWrappingMode = TextWrappingModes.NoWrap;
            if (pda)
            {
                var note = DossierUi.Text(
                    root,
                    "PdaNote",
                    DossierText.Korean ? "(지도/미션현황)" : "(Map/Missions)",
                    _font,
                    p.x + 9,
                    p.y + 75,
                    binding.Width,
                    30,
                    DossierText.Korean ? 20 : 19,
                    DossierUi.Ink
                );
                note.textWrappingMode = TextWrappingModes.NoWrap;
            }
            if (!_caps.TryGetValue(Key(binding), out var cap))
            {
                // Rebound keys outside the 60% keyboard remain explicit and clickable.
                return;
            }
            Vector2 from;
            Vector2 elbow;
            Vector2 to;
            if (p.y > 1000)
            {
                from = new Vector2(cap.center.x, cap.yMax - 7);
                to = new Vector2(keyRect.center.x, keyRect.yMin - 13);
                elbow = new Vector2(to.x, 998);
            }
            else if (p.x < 1000)
            {
                from = new Vector2(cap.x + 9, cap.center.y);
                to = new Vector2(p.x + binding.Width * 2 / 3, p.y + (pda ? 107 : 72) * .5f);
                elbow = new Vector2(998, to.y);
            }
            else
            {
                from = new Vector2(cap.center.x, cap.y + 7);
                to = inline ? new Vector2(1350, 600) : new Vector2(p.x + 38, p.y + 79);
                elbow = inline ? new Vector2(1336, 626) : new Vector2(to.x - 14, to.y + 27);
            }
            _drawing.Line(from, elbow, binding.Color, 3);
            _drawing.Line(elbow, to, binding.Color, 3);
        }

        private Rect KeyLabel(
            Transform root,
            string name,
            string key,
            Vector2 p,
            Color color,
            float maxWidth = 350
        )
        {
            const float Height = 36;
            var label = DossierUi.Text(
                root,
                name,
                key,
                _font,
                p.x,
                p.y,
                maxWidth - 18,
                45,
                28,
                DossierUi.Ink
            );
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = 28;
            label.ForceMeshUpdate();
            var bounds = label.textBounds;
            float width = Mathf.Max(16, bounds.size.x) + 18;
            label.rectTransform.anchoredPosition = new Vector2(
                p.x + (width - bounds.size.x) * .5f - bounds.min.x,
                -(p.y + (Height - bounds.size.y) * .5f + bounds.max.y)
            );
            Brackets(p, width, Height, color);
            return new Rect(p.x, p.y, width, Height);
        }

        private void Brackets(Vector2 p, float width, float height, Color color)
        {
            const float Arm = 7;
            foreach (float x in new[] { p.x, p.x + width })
            {
                float direction = x == p.x ? 1 : -1;
                _drawing.Line(new Vector2(x, p.y), new Vector2(x, p.y + height), color, 5);
                _drawing.Line(new Vector2(x, p.y), new Vector2(x + Arm * direction, p.y), color, 5);
                _drawing.Line(
                    new Vector2(x, p.y + height),
                    new Vector2(x + Arm * direction, p.y + height),
                    color,
                    5
                );
            }
        }

        private void DrawFixedInputs(Transform root)
        {
            bool ko = DossierText.Korean;
            DossierUi.Text(
                root,
                "Pause",
                ko ? "일시정지" : "Pause",
                _font,
                834,
                492,
                170,
                40,
                28,
                DossierUi.Ink
            );
            _drawing.Box(new Rect(850, 552, 86, 53), DossierUi.Ink, 2);
            DossierUi.Text(root, "Escape", "ESC", _font, 850, 552, 86, 53, 26, DossierUi.Ink, true);
            KeyLabel(root, "SlotKeys", "1 - 4", new Vector2(1065, 487), _items);
            DossierUi.Text(
                root,
                "Slots",
                ko ? "아이템 칸" : "Item slots",
                _font,
                1074,
                529,
                185,
                45,
                27,
                DossierUi.Ink
            );
            for (int i = 1; i <= 4; i++)
            {
                var r = _caps[(KeyCode)((int)KeyCode.Alpha0 + i)];
                _drawing.Box(r, _items, 4);
                _drawing.Line(
                    new Vector2(r.center.x, r.y),
                    new Vector2(r.center.x, 623),
                    _items,
                    2.5f
                );
                _drawing.Line(new Vector2(r.center.x, 623), new Vector2(1110, 623), _items, 2.5f);
            }
            _drawing.Line(new Vector2(1110, 623), new Vector2(1110, 578), _items, 2.5f);
            Vector2 mouseOrigin = new(2062, 655);
            void MousePath(string path, Color tint, float width, bool fill = false)
            {
                if (fill)
                {
                    tint.a = .14f;
                }
                _drawing.Path(path, mouseOrigin, tint, width, fill);
            }
            MousePath(
                "M72 46 C29 48 12 87 12 153 L72 153 L72 124 L65 124 L65 79 L72 79 Z",
                _items,
                0,
                true
            );
            MousePath(
                "M78 46 C121 49 138 89 138 153 L78 153 L78 124 L85 124 L85 79 L78 79 Z",
                _emote,
                0,
                true
            );
            MousePath("M68 82 L82 82 L82 121 L68 121 Z", _pda, 0, true);
            MousePath(
                "M13 164 L138 164 L137 220 C136 266 114 293 74 294 C35 292 16 264 14 220 Z",
                _movement,
                0,
                true
            );
            MousePath(
                "M75 40 C26 40 6 83 6 153 L8 221 C10 268 31 298 74 300 C118 299 143 268 143 221 L144 153 C143 86 125 42 75 40 Z M75 42 L75 158 M8 158 L142 158",
                DossierUi.Ink,
                2
            );
            MousePath("M67 49 C28 55 15 91 14 147 M18 151 L59 151", _items, 3);
            MousePath("M83 49 C124 54 135 92 136 147 M91 151 L134 151", _emote, 3);
            MousePath("M65 79 L85 80 L85 124 L65 124 Z", _pda, 3);
            MousePath("M16 213 C15 265 35 289 72 292 C107 293 132 264 135 217", _movement, 3);
            MouseLabel(
                root,
                "LMB",
                ko ? "전화 조작\n감정 선택" : "Phone controls\nSelect emote",
                new Vector2(2015, 535),
                _items,
                new Vector2(2100, 740)
            );
            MouseLabel(
                root,
                "WHEEL",
                ko ? "PDA 페이지\n전화 지도 층 변경" : "PDA page\nPhone map floor",
                new Vector2(2229, 547),
                _pda,
                new Vector2(2137, 756)
            );
            MouseLabel(
                root,
                "RMB",
                ko ? "감정 선택창 닫기" : "Close emote wheel",
                new Vector2(2229, 770),
                _emote,
                new Vector2(2175, 780)
            );
            DossierUi.Text(
                root,
                "MouseLook",
                ko ? "마우스 이동 → 둘러보기" : "Move mouse → Look around",
                _font,
                2072,
                1032,
                340,
                70,
                25,
                DossierUi.Ink
            );
            _drawing.Line(new Vector2(2148, 954), new Vector2(2182, 1030), _movement, 3);
        }

        private void MouseLabel(
            Transform root,
            string key,
            string description,
            Vector2 p,
            Color color,
            Vector2 target
        )
        {
            var keyRect = KeyLabel(root, key, key, p, color);
            var action = DossierUi.Text(
                root,
                key + "Action",
                description,
                _font,
                p.x + 9,
                p.y + 42,
                190,
                95,
                24,
                DossierUi.Ink
            );
            action.ForceMeshUpdate();
            float leaderTop = p.y + 42 + action.preferredHeight + 20;
            Vector2 end = new(keyRect.center.x, leaderTop);
            Vector2 elbow = new(target.x, 675);
            if (key == "LMB")
            {
                end.x = Mathf.Max(2065, end.x);
            }
            if (key == "RMB")
            {
                end = new Vector2(2204, 786);
                elbow = new Vector2(2189, 783);
            }
            if (key == "WHEEL")
            {
                end = new Vector2(keyRect.center.x, leaderTop);
                elbow = new Vector2(end.x, 700);
            }
            _drawing.Line(target, elbow, color, 3);
            _drawing.Line(elbow, end, color, 3);
        }

        private void DrawSettings(Transform root)
        {
            bool ko = DossierText.Korean;
            DossierUi.Text(
                root,
                "SensitivityLabel",
                ko ? "마우스 감도" : "Mouse sensitivity",
                _font,
                825,
                1157,
                400,
                45,
                27,
                DossierUi.Ink
            );
            var value = DossierUi.Text(
                root,
                "SensitivityValue",
                _draft.MouseSensitivity.ToString("0.0") + "×",
                _font,
                1295,
                1171,
                100,
                38,
                28,
                DossierUi.Ink
            );
            value.alignment = TextAlignmentOptions.TopRight;
            var slider = DossierUi.Slider(root, "MouseSensitivity", 825, 1195, 560, DossierUi.Red);
            slider.fillRect.GetComponent<Image>().color = Color.clear;
            slider.minValue = .1f;
            slider.maxValue = 2;
            slider.SetValueWithoutNotify(_draft.MouseSensitivity);
            slider.onValueChanged.AddListener(v =>
            {
                _draft.MouseSensitivity = v;
                value.text = v.ToString("0.0") + "×";
                GameSettings.Preview(_draft);
            });
            DossierUi.Text(
                root,
                "CrouchLabel",
                ko ? "앉기 방식" : "Crouch mode",
                _font,
                1435,
                1157,
                320,
                45,
                27,
                DossierUi.Ink
            );
            string mode = ko ? "홀드 (누르는 동안)" : "Hold";
            if (_draft.ToggleCrouch)
            {
                mode = ko ? "토글" : "Toggle";
            }
            var toggle = DossierUi.Button(
                root,
                "CrouchMode",
                mode,
                _font,
                1435,
                1200,
                340,
                52,
                26,
                DossierUi.Ink,
                () =>
                {
                    _draft.ToggleCrouch = !_draft.ToggleCrouch;
                    GameSettings.Preview(_draft);
                    Rebuild();
                }
            );
            toggle.GetComponentInChildren<TMP_Text>().margin = new Vector4(11, 0, 38, 0);
            _drawing.Line(new Vector2(1739, 1221), new Vector2(1748, 1230), DossierUi.Ink, 2.5f);
            _drawing.Line(new Vector2(1748, 1230), new Vector2(1757, 1221), DossierUi.Ink, 2.5f);
            DossierUi.Button(
                root,
                "ResetControls",
                ko ? "초기화" : "Reset",
                _font,
                1825,
                1200,
                230,
                52,
                27,
                DossierUi.Ink,
                ResetControls
            );
            DossierUi.Button(
                root,
                "ApplyControls",
                ko ? "적용" : "Apply",
                _font,
                2105,
                1200,
                245,
                52,
                27,
                DossierUi.Red,
                Apply
            );
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out var color);
            return color;
        }

        private static string KeyName(KeyCode code)
        {
            return code switch
            {
                KeyCode.LeftShift => "SHIFT",
                KeyCode.LeftControl => "CTRL",
                KeyCode.BackQuote => "`",
                KeyCode.Minus => "-",
                KeyCode.Equals => "=",
                KeyCode.LeftBracket => "[",
                KeyCode.RightBracket => "]",
                KeyCode.Backslash => "\\",
                KeyCode.Semicolon => ";",
                KeyCode.Quote => "'",
                KeyCode.Comma => ",",
                KeyCode.Period => ".",
                KeyCode.Slash => "/",
                KeyCode.Return => "ENTER",
                KeyCode.CapsLock => "CAPS",
                KeyCode.LeftWindows => "WIN",
                KeyCode.RightWindows => "WIN",
                _ => GameSettings.FormatKey(code),
            };
        }
    }
}
