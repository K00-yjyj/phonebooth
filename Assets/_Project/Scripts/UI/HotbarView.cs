using FactoryEscape.Items;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // HUD 오른쪽 아래의 아이템 4칸(마인크래프트 핫바처럼 네모 칸). HUDCanvas 프리팹에 붙인다.
    // 기존 배터리 칸(BatterySlot)을 틀로 써서 같은 모양 칸을 4개 나란히 만들고, 칸 안의 글자는 칸 번호로 쓴다.
    // 내 칸 내용은 Inventories에서 읽고, 숫자 키(설정의 Slot1~4)로 고른 칸을 강조한다. 고른 칸은 SelectedSlot으로 아이템 사용 기능이 읽는다.
    // 아이콘은 모델 아이콘이 생기기 전까지 배터리 모델과 같은 색 도형으로 그린다.
    public sealed class HotbarView : MonoBehaviour
    {
        private const float SlotGap = 8f;
        private const float BorderWidth = 2f;
        private const float SelectedBorderWidth = 3f;
        private const float NumberSize = 20f;

        private static readonly Color _borderColor = new Color(1f, 1f, 1f, 0.25f);
        private static readonly Color _accentColor = new Color(0.89f, 0.6f, 0.23f, 1f);

        private static readonly GameControlAction[] _slotKeys =
        {
            GameControlAction.Slot1,
            GameControlAction.Slot2,
            GameControlAction.Slot3,
            GameControlAction.Slot4,
        };

        // 틀이 되는 칸. 4번 칸 자리에 그대로 쓰고, 왼쪽으로 복사본을 늘어놓는다.
        [SerializeField]
        private RectTransform _slotTemplate;

        private readonly Slot[] _slots = new Slot[Inventories.SlotCount];

        // 지금 고른 칸(0부터). 아이템 사용 기능이 이 칸을 쓴다.
        public static int SelectedSlot { get; private set; }

        private sealed class Slot
        {
            public Image[] Border;
            public GameObject Battery;
            public GameObject Recovery;
            public GameObject Part;
            public GameObject Defibrillator;
        }

        private void Awake()
        {
            // 판마다 HUD가 새로 만들어지므로 이전 판에서 고른 칸이 남지 않게 첫 칸으로 되돌린다.
            SelectedSlot = 0;
            float step = _slotTemplate.sizeDelta.x + SlotGap;
            Vector2 last = _slotTemplate.anchoredPosition;
            for (int i = 0; i < Inventories.SlotCount; i++)
            {
                var rect =
                    i == Inventories.SlotCount - 1
                        ? _slotTemplate
                        : Instantiate(_slotTemplate, _slotTemplate.parent);
                rect.name = $"Slot{i + 1}";
                rect.anchoredPosition =
                    last - new Vector2((Inventories.SlotCount - 1 - i) * step, 0f);
                _slots[i] = BuildSlot(rect, i);
            }
        }

        private void Update()
        {
            if (!FirstPersonPlayerController.InputBlocked)
            {
                for (int i = 0; i < _slotKeys.Length; i++)
                {
                    if (Input.GetKeyDown(GameSettings.GetKey(_slotKeys[i])))
                    {
                        SelectedSlot = i;
                    }
                }
            }

            // 네트워크가 없는 HUD 미리보기 씬에서는 빈 칸만 보여 준다.
            var network = NetworkManager.Singleton;
            var inventories = Inventories.Instance;
            for (int i = 0; i < _slots.Length; i++)
            {
                bool has = false;
                ItemKind kind = default;
                if (network != null && network.IsListening && inventories != null)
                {
                    has = inventories.TryGetSlot(network.LocalClientId, i, out kind);
                }

                _slots[i].Battery.SetActive(has && kind == ItemKind.Battery);
                _slots[i].Recovery.SetActive(has && kind == ItemKind.Recovery);
                _slots[i].Part.SetActive(has && kind == ItemKind.GeneratorPart);
                _slots[i].Defibrillator.SetActive(has && kind == ItemKind.Defibrillator);
                ApplySelection(_slots[i], i == SelectedSlot);
            }
        }

        private static void ApplySelection(Slot slot, bool selected)
        {
            float width = selected ? SelectedBorderWidth : BorderWidth;
            var color = selected ? _accentColor : _borderColor;
            for (int side = 0; side < slot.Border.Length; side++)
            {
                slot.Border[side].color = color;
                bool horizontal = side < 2;
                slot.Border[side].rectTransform.sizeDelta = horizontal
                    ? new Vector2(0f, width)
                    : new Vector2(width, 0f);
            }
        }

        private static Slot BuildSlot(RectTransform root, int index)
        {
            // 틀 칸의 글자(기존 "0 / 1")를 왼쪽 위의 칸 번호로 쓴다.
            var number = root.GetComponentInChildren<TMP_Text>(true);
            number.text = (index + 1).ToString();
            number.fontSize = NumberSize;
            number.alignment = TextAlignmentOptions.TopLeft;
            number.rectTransform.offsetMin = new Vector2(8f, 0f);
            number.rectTransform.offsetMax = new Vector2(0f, -4f);

            var slot = new Slot { Border = new Image[4] };

            // 위·아래·왼쪽·오른쪽 테두리. 두께는 선택 여부에 따라 ApplySelection이 정한다.
            var anchors = new[]
            {
                (new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f)),
                (new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f)),
                (new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f)),
                (new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f)),
            };
            for (int side = 0; side < 4; side++)
            {
                var edge = CreateRect("Border", root);
                edge.anchorMin = anchors[side].Item1;
                edge.anchorMax = anchors[side].Item2;
                edge.pivot = anchors[side].Item3;
                edge.anchoredPosition = Vector2.zero;
                slot.Border[side] = AddImage(edge.gameObject, _borderColor);
            }

            slot.Battery = CreateBatteryIcon(root);
            slot.Recovery = CreateRecoveryIcon(root);
            slot.Part = CreatePartIcon(root);
            slot.Defibrillator = CreateDefibrillatorIcon(root, number.font);
            return slot;
        }

        // 재세동기(AED). 붉은 가방에 검은 손잡이, 흰 "AED" 글자와 흰 하트.
        private static GameObject CreateDefibrillatorIcon(RectTransform parent, TMP_FontAsset font)
        {
            var icon = CreateRect("Defibrillator", parent);
            icon.sizeDelta = new Vector2(48f, 48f);
            icon.anchoredPosition = new Vector2(4f, -4f);
            var white = new Color(0.97f, 0.95f, 0.93f);
            AddBox(
                icon,
                "Handle",
                new Vector2(0f, 19f),
                new Vector2(22f, 5f),
                new Color(0.16f, 0.16f, 0.17f)
            );
            AddBox(
                icon,
                "Body",
                new Vector2(0f, -3f),
                new Vector2(44f, 38f),
                new Color(0.78f, 0.13f, 0.12f)
            );

            var label = CreateRect("Label", icon);
            label.anchoredPosition = new Vector2(0f, 6f);
            label.sizeDelta = new Vector2(44f, 16f);
            var text = label.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = "AED";
            text.fontSize = 14f;
            text.fontStyle = FontStyles.Bold;
            text.color = white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;

            // 2.5px 칸으로 찍은 하트(7×6).
            string[] heart = { ".XX.XX.", "XXXXXXX", "XXXXXXX", ".XXXXX.", "..XXX..", "...X..." };
            const float Cell = 2.5f;
            for (int row = 0; row < heart.Length; row++)
            {
                for (int column = 0; column < heart[row].Length; column++)
                {
                    if (heart[row][column] == 'X')
                    {
                        AddBox(
                            icon,
                            "Heart",
                            new Vector2((column - 3) * Cell, -8f - row * Cell),
                            new Vector2(Cell, Cell),
                            white
                        );
                    }
                }
            }

            return icon.gameObject;
        }

        // 배터리 모델처럼 회갈색 몸통에 주황 띠, 흰 충전 막대.
        private static GameObject CreateBatteryIcon(RectTransform parent)
        {
            var icon = CreateRect("Battery", parent);
            icon.sizeDelta = new Vector2(34f, 56f);
            icon.anchoredPosition = new Vector2(4f, -4f);
            AddBox(
                icon,
                "Body",
                new Vector2(0f, -3f),
                new Vector2(32f, 48f),
                new Color(0.42f, 0.39f, 0.33f)
            );
            AddBox(
                icon,
                "Cap",
                new Vector2(0f, 24f),
                new Vector2(14f, 7f),
                new Color(0.27f, 0.25f, 0.22f)
            );
            AddBox(icon, "Band", new Vector2(0f, 13f), new Vector2(32f, 7f), _accentColor);
            AddBox(
                icon,
                "Charge",
                new Vector2(0f, -9f),
                new Vector2(6f, 26f),
                new Color(0.93f, 0.93f, 0.88f)
            );
            return icon.gameObject;
        }

        // 은색 캔에 붉은 띠.
        private static GameObject CreateRecoveryIcon(RectTransform parent)
        {
            var icon = CreateRect("Recovery", parent);
            icon.sizeDelta = new Vector2(34f, 52f);
            icon.anchoredPosition = new Vector2(4f, -4f);
            AddBox(
                icon,
                "Body",
                new Vector2(0f, -2f),
                new Vector2(32f, 46f),
                new Color(0.7f, 0.71f, 0.72f)
            );
            AddBox(
                icon,
                "Rim",
                new Vector2(0f, 22f),
                new Vector2(32f, 5f),
                new Color(0.5f, 0.5f, 0.52f)
            );
            AddBox(
                icon,
                "Label",
                new Vector2(0f, -2f),
                new Vector2(32f, 18f),
                new Color(0.62f, 0.2f, 0.16f)
            );
            return icon.gameObject;
        }

        // 발전기 부품. 회색 톱니바퀴 판에 주황 축.
        private static GameObject CreatePartIcon(RectTransform parent)
        {
            var icon = CreateRect("GeneratorPart", parent);
            icon.sizeDelta = new Vector2(48f, 48f);
            icon.anchoredPosition = new Vector2(4f, -4f);
            var metal = new Color(0.55f, 0.56f, 0.58f);
            AddBox(icon, "Plate", Vector2.zero, new Vector2(34f, 34f), metal);
            AddBox(icon, "ToothTop", new Vector2(0f, 20f), new Vector2(12f, 8f), metal);
            AddBox(icon, "ToothBottom", new Vector2(0f, -20f), new Vector2(12f, 8f), metal);
            AddBox(icon, "ToothLeft", new Vector2(-20f, 0f), new Vector2(8f, 12f), metal);
            AddBox(icon, "ToothRight", new Vector2(20f, 0f), new Vector2(8f, 12f), metal);
            AddBox(icon, "Axle", Vector2.zero, new Vector2(12f, 12f), _accentColor);
            return icon.gameObject;
        }

        private static void AddBox(
            RectTransform parent,
            string name,
            Vector2 position,
            Vector2 size,
            Color color
        )
        {
            var box = CreateRect(name, parent);
            box.anchoredPosition = position;
            box.sizeDelta = size;
            AddImage(box.gameObject, color);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image AddImage(GameObject target, Color color)
        {
            var image = target.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
