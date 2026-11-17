using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Trailer
{
    // 드럼통 숨기 컷용. 이 자리에 게임 드럼통(HidingBarrel.prefab) 모습을 두고, 사람이 들어 있을 때처럼 뚜껑을 닫아 띄운다.
    // 컷이 켜진 동안 게임과 같은 엿보기 띠(화면 가운데 35%만 보이고 위아래는 어둡게 가림)를 덮는다.
    // 카메라는 통 테두리 높이(게임 눈 자리)에 둔다. 맵의 진짜 드럼통은 어두운 2·3층 구석에만 있어 밝은 복도에 따로 둔다.
    public sealed class TrailerBarrel : MonoBehaviour
    {
        // 게임 HidingBarrel과 같은 값이다.
        private const float ClosedLidGap = 0.24f;
        private const float PeekBand = 0.35f;
        private static readonly Color _bandColor = new Color(0.01f, 0.01f, 0.012f, 0.97f);

        [SerializeField]
        private GameObject _prefab;

        private GameObject _visual;
        private GameObject _overlay;

        private void Awake()
        {
            _visual = TrailerVisual.Copy(_prefab, transform, keepLights: false);
            var lid = _visual.transform.Find("Lid");
            if (lid != null)
            {
                lid.localPosition += Vector3.up * ClosedLidGap;
            }
        }

        private void OnEnable()
        {
            _overlay = new GameObject("TrailerBarrelPeek");
            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50;
            float edge = (1f - PeekBand) * 0.5f;
            AddBand(new Vector2(0f, 1f - edge), Vector2.one);
            AddBand(Vector2.zero, new Vector2(1f, edge));
        }

        private void OnDisable()
        {
            Destroy(_overlay);
        }

        private void AddBand(Vector2 min, Vector2 max)
        {
            var band = new GameObject("Band", typeof(RectTransform), typeof(Image));
            band.transform.SetParent(_overlay.transform, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = band.GetComponent<Image>();
            image.color = _bandColor;
            image.raycastTarget = false;
        }
    }
}
