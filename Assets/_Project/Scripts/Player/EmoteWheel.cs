using FactoryEscape.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.Player
{
    // 감정 표현 선택 휠. 칸을 화면 가운데 둘레에 두고, 마우스가 가운데에서 어느 방향에 있는지로 칸을 고른다.
    // EventSystem 없이 동작하도록 클릭 판정은 PlayerEmotes가 한다.
    public sealed class EmoteWheel : MonoBehaviour
    {
        private const string TitleEntry = "keyEmoteWheel";

        // HUD 위에 그린다.
        private const int SortingOrder = 50;
        private const float Radius = 340f;

        // 가운데 원 안은 아무 칸도 고르지 않는다(닫기).
        private const float DeadZone = 90f;
        private const float TitleFontSize = 34f;
        private const float LabelFontSize = 28f;

        private static readonly Vector2 _slotSize = new Vector2(220f, 70f);
        private static readonly Color _dimColor = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color _slotColor = new Color(0.08f, 0.09f, 0.1f, 0.8f);
        private static readonly Color _hoverColor = new Color(0.85f, 0.55f, 0.15f, 0.92f);
        private static readonly Color _textColor = new Color(0.835f, 0.851f, 0.859f, 1f);

        private Canvas _canvas;
        private PlayerEmotes.Emote[] _emotes;
        private Image[] _slots;
        private TMP_Text[] _labels;
        private TMP_Text _title;

        internal static EmoteWheel Active { get; private set; }
        internal static float RightEdgeFromCenter => Radius + _slotSize.x * 0.5f;

        public bool IsOpen => _canvas.gameObject.activeSelf;

        public int HoveredSlot { get; private set; } = -1;

        public static EmoteWheel Create(Transform parent, PlayerEmotes.Emote[] emotes)
        {
            var root = new GameObject("EmoteWheel", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(parent, false);
            var wheel = root.AddComponent<EmoteWheel>();
            wheel.Build(emotes);
            return wheel;
        }

        private void Build(PlayerEmotes.Emote[] emotes)
        {
            _emotes = emotes;
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = CreateImage("Dim", transform, _dimColor);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.sizeDelta = Vector2.zero;
            _title = CreateLabel("Title", transform, TitleFontSize);

            _slots = new Image[emotes.Length];
            _labels = new TMP_Text[emotes.Length];
            for (int i = 0; i < emotes.Length; i++)
            {
                _slots[i] = CreateImage($"Slot{i}", transform, _slotColor);
                _slots[i].rectTransform.sizeDelta = _slotSize;
                _slots[i].rectTransform.anchoredPosition = SlotDirection(i) * Radius;
                _labels[i] = CreateLabel("Label", _slots[i].transform, LabelFontSize);
            }

            _canvas.gameObject.SetActive(false);
        }

        public void Open()
        {
            _canvas.gameObject.SetActive(true);
            for (int i = 0; i < _labels.Length; i++)
            {
                _labels[i].text = Translate(_emotes[i].LabelEntry);
            }

            HoveredSlot = -1;
            Highlight(-1);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close(bool lockCursor)
        {
            _canvas.gameObject.SetActive(false);
            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnEnable()
        {
            if (_canvas != null)
            {
                Active = this;
            }
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        public void UpdateHover()
        {
            Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector2 offset = ((Vector2)Input.mousePosition - center) / _canvas.scaleFactor;
            int slot = -1;
            if (offset.magnitude >= DeadZone)
            {
                // 칸 0은 위, 이후 시계 방향이다.
                float step = 360f / _slots.Length;
                float clockwise = 90f - Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                slot = Mathf.RoundToInt(Mathf.Repeat(clockwise, 360f) / step) % _slots.Length;
            }

            if (slot != HoveredSlot)
            {
                HoveredSlot = slot;
                Highlight(slot);
            }
        }

        private void Highlight(int slot)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].color = i == slot ? _hoverColor : _slotColor;
            }

            _title.text = slot >= 0 ? _labels[slot].text : Translate(TitleEntry);
        }

        private Vector2 SlotDirection(int slot)
        {
            float angle = (90f - slot * 360f / _emotes.Length) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateLabel(string name, Transform parent, float fontSize)
        {
            var labelObject = new GameObject(name, typeof(RectTransform));
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.color = _textColor;
            label.richText = false;
            label.alignment = TextAlignmentOptions.MidlineGeoAligned;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = _slotSize;
            labelObject.AddComponent<LocalizedFontBinding>();
            return label;
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
