using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FactoryEscape.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Selectable))]
    public sealed class FrontendControlFeedback
        : MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler,
            IPointerDownHandler,
            IPointerUpHandler
    {
        [SerializeField]
        private UnityEngine.UI.Image _focus;

        [SerializeField]
        private RectTransform _handle;

        private UnityEngine.UI.Selectable _control;
        private TMP_InputField _input;
        private TMP_Dropdown _dropdown;
        private Vector3 _handleScale;
        private bool _hovered;
        private bool _dragging;
        private float _amount;

        private void Awake()
        {
            _control = GetComponent<UnityEngine.UI.Selectable>();
            _input = GetComponent<TMP_InputField>();
            _dropdown = GetComponent<TMP_Dropdown>();
            if (_handle != null)
            {
                _handleScale = _handle.localScale;
            }
        }

        private void Update()
        {
            bool available = _control.IsInteractable();
            if (!available)
            {
                _dragging = false;
            }
            bool focused =
                _hovered
                || _dragging
                || (_input != null && _input.isFocused)
                || (_dropdown != null && _dropdown.IsExpanded);
            float target = available && focused && _control is not UnityEngine.UI.Slider ? 1f : 0f;
            _amount = Mathf.MoveTowards(_amount, target, Time.unscaledDeltaTime * 5f);
            if (_focus != null)
            {
                _focus.fillAmount = Mathf.SmoothStep(0f, 1f, _amount);
                var color = _focus.color;
                color.a = _amount;
                _focus.color = color;
            }
        }

        private void OnDisable()
        {
            _hovered = false;
            _dragging = false;
            _amount = 0f;
            if (_focus != null)
            {
                _focus.fillAmount = 0f;
                var color = _focus.color;
                color.a = 0f;
                _focus.color = color;
            }

            if (_handle != null && _control != null)
            {
                _handle.localScale = _handleScale;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (
                eventData.button == PointerEventData.InputButton.Left
                && _control is UnityEngine.UI.Slider
                && _control.IsInteractable()
            )
            {
                _dragging = true;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                _dragging = false;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _hovered = false;
                _dragging = false;
            }
        }
    }
}
