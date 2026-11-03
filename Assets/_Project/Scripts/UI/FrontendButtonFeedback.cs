using UnityEngine;
using UnityEngine.EventSystems;

namespace FactoryEscape.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public sealed class FrontendButtonFeedback
        : MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler,
            IPointerDownHandler,
            IPointerUpHandler,
            ISubmitHandler,
            ISelectHandler,
            IDeselectHandler
    {
        [SerializeField]
        private UnityEngine.UI.Graphic _highlight;

        [SerializeField]
        private RectTransform _surface;

        [SerializeField]
        private CanvasGroup _surfaceGroup;

        [SerializeField]
        private UnityEngine.UI.Graphic _shadow;

        [SerializeField]
        private Animator _brushAnimator;

        [SerializeField]
        private bool _logoUnderline;

        [SerializeField]
        private bool _boxButton;

        [SerializeField, Range(0f, 1f)]
        private float _disabledOpacity = .45f;

        private UnityEngine.UI.Button _button;
        private Vector2 _restPosition;
        private Vector3 _restScale;
        private float _motion;
        private float _velocity;
        private float _submitUntil;
        private bool _hovered;
        private bool _selected;
        private bool _pointerDown;
        private bool _activeTab;
        private bool _prompt;
        private float _promptSince;
        private string _brushState;
        private float _underlineAmount;
        private UnityEngine.UI.Graphic _underlineTrack;

        public void ConfigureUnderline(
            RectTransform surface,
            CanvasGroup group,
            UnityEngine.UI.Image underline
        )
        {
            if (_highlight != null && _highlight != underline)
            {
                _highlight.gameObject.SetActive(false);
            }
            _brushAnimator = null;
            if (_shadow != null)
            {
                _shadow.gameObject.SetActive(false);
            }
            _surface = surface;
            _surfaceGroup = group;
            _highlight = underline;
            _logoUnderline = true;
            _boxButton = false;
            _underlineTrack = surface
                .Find("LogoUnderlineTrack")
                ?.GetComponent<UnityEngine.UI.Graphic>();
            _restPosition = surface.anchoredPosition;
            _restScale = surface.localScale;
        }

        public void ConfigureBox(
            RectTransform surface,
            CanvasGroup group,
            UnityEngine.UI.Image highlight
        )
        {
            ConfigureUnderline(surface, group, highlight);
            _boxButton = true;
            _underlineTrack = null;
            highlight.rectTransform.localScale = Vector3.one;
        }

        private void Awake()
        {
            _button = GetComponent<UnityEngine.UI.Button>();
            if (_logoUnderline)
            {
                var colors = _button.colors;
                colors.selectedColor = colors.normalColor;
                _button.colors = colors;
            }
            if (_brushAnimator != null)
            {
                _brushAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
            if (_surface != null)
            {
                _restPosition = _surface.anchoredPosition;
                _restScale = _surface.localScale;
                _underlineTrack = _boxButton
                    ? null
                    : _surface.Find("LogoUnderlineTrack")?.GetComponent<UnityEngine.UI.Graphic>();
            }
        }

        private void OnEnable()
        {
            _selected =
                EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == gameObject;
        }

        private void Update()
        {
            bool available = _button.IsActive() && _button.IsInteractable();
            if (!available)
            {
                _pointerDown = false;
                _submitUntil = 0f;
            }

            bool focused =
                available && (_hovered || (!_logoUnderline && (_selected || _activeTab)));
            bool pressed =
                available && ((_pointerDown && _hovered) || Time.unscaledTime < _submitUntil);
            bool prompting = available && _prompt;
            float target = focused && !_logoUnderline ? 1f : 0f;
            if (pressed)
            {
                target = -1f;
            }

            if (_brushAnimator != null)
            {
                string state = "Normal";
                if (!available)
                {
                    state = "Disabled";
                }
                else if (pressed)
                {
                    state = "Pressed";
                }
                else if (focused)
                {
                    state = "Highlighted";
                }

                if (_brushState != state)
                {
                    _brushAnimator.Play(state, 0, 0f);
                    _brushState = state;
                }
            }

            _motion = Mathf.SmoothDamp(
                _motion,
                target,
                ref _velocity,
                0.055f,
                Mathf.Infinity,
                Time.unscaledDeltaTime
            );
            if (_surface != null)
            {
                float depth = _motion < 0f ? 3f : 2f;
                _surface.anchoredPosition = _restPosition + Vector2.up * (_motion * depth);
                _surface.localScale = _logoUnderline
                    ? _restScale
                    : _restScale * (1f + _motion * 0.008f);
            }

            if (_underlineTrack != null)
            {
                var color = _underlineTrack.color;
                color.a = available && _activeTab ? .55f : .24f;
                _underlineTrack.color = color;
            }

            if (_highlight != null)
            {
                if (_logoUnderline && !_boxButton)
                {
                    _underlineAmount = Mathf.MoveTowards(
                        _underlineAmount,
                        focused || pressed || prompting ? 1f : 0f,
                        Time.unscaledDeltaTime / (focused || pressed || prompting ? .25f : .1f)
                    );
                    _highlight.rectTransform.localScale = new Vector3(
                        Mathf.SmoothStep(0f, 1f, _underlineAmount),
                        1f,
                        1f
                    );
                }
                var color = _highlight.color;
                float highlightOpacity = focused || pressed ? .9f : 0f;
                if (prompting)
                {
                    highlightOpacity = 1f;
                }
                color.a = Mathf.MoveTowards(color.a, highlightOpacity, Time.unscaledDeltaTime * 9f);
                _highlight.color = color;
            }

            if (_shadow != null)
            {
                var color = _shadow.color;
                color.a = Mathf.Lerp(0.24f, 0.72f, (_motion + 1f) * 0.5f);
                _shadow.color = color;
            }

            if (_surfaceGroup != null)
            {
                float opacity = available ? 1f : _disabledOpacity;
                if (prompting && !focused && !pressed)
                {
                    float phase =
                        (1f - Mathf.Cos((Time.unscaledTime - _promptSince) * Mathf.PI * 2f / 1.3f))
                        * .5f;
                    opacity = Mathf.Lerp(1f, .12f, Mathf.SmoothStep(0f, 1f, phase));
                }
                _surfaceGroup.alpha = Mathf.MoveTowards(
                    _surfaceGroup.alpha,
                    opacity,
                    Time.unscaledDeltaTime * 9f
                );
            }
        }

        private void OnDisable()
        {
            if (_button == null)
            {
                return;
            }

            _hovered = false;
            _selected = false;
            _pointerDown = false;
            _prompt = false;
            _submitUntil = 0f;
            _motion = 0f;
            _velocity = 0f;
            _brushState = null;
            _underlineAmount = 0f;
            if (_surface != null)
            {
                _surface.anchoredPosition = _restPosition;
                _surface.localScale = _restScale;
            }
            if (_highlight != null)
            {
                if (_logoUnderline && !_boxButton)
                {
                    _highlight.rectTransform.localScale = new Vector3(0f, 1f, 1f);
                }
                var color = _highlight.color;
                color.a = 0f;
                _highlight.color = color;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _hovered = false;
                _pointerDown = false;
                _submitUntil = 0f;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
        }

        public void SetActiveTab(bool active)
        {
            _activeTab = active;
        }

        public void SetPrompt(bool active)
        {
            if (_prompt == active)
            {
                return;
            }
            _prompt = active;
            _promptSince = Time.unscaledTime;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        public void OnSelect(BaseEventData eventData)
        {
            _selected = true;
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && _button.IsInteractable())
            {
                _pointerDown = true;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                _pointerDown = false;
            }
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (_button.IsInteractable())
            {
                _submitUntil = Time.unscaledTime + 0.12f;
            }
        }
    }
}
