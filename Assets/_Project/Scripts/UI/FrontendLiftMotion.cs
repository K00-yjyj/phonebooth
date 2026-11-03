using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class FrontendLiftMotion : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _left;

        [SerializeField]
        private RectTransform _right;

        [SerializeField]
        private RectTransform _light;
        private float _age;

        private void OnEnable()
        {
            _age = 0f;
        }

        private void Update()
        {
            _age += Time.unscaledDeltaTime;
            float opening = 1f - Mathf.SmoothStep(0f, 1f, _age / .65f);
            _left.anchoredPosition = new Vector2(-opening * 380f, 0f);
            _right.anchoredPosition = new Vector2(opening * 380f, 0f);
            _light.anchoredPosition = new Vector2(0f, Mathf.Repeat(_age * 340f, 1300f) - 650f);
        }
    }
}
