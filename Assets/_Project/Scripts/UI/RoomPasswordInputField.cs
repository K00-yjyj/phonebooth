using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FactoryEscape.UI
{
    public sealed class RoomPasswordInputField : TMP_InputField
    {
        [SerializeField]
        private bool _restrictCharacters;

        [SerializeField]
        private UnityEngine.UI.Image _visibilityIcon;

        [SerializeField]
        private Sprite _showPasswordIcon;

        [SerializeField]
        private Sprite _hidePasswordIcon;

        private bool _deselecting;

        protected override void OnEnable()
        {
            if (_restrictCharacters)
            {
                onValidateInput = ValidatePasswordCharacter;
            }

            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_visibilityIcon != null)
            {
                SetPasswordVisible(false);
            }
        }

        public bool HasValidCharacters()
        {
            foreach (char character in text)
            {
                if (!IsAllowedPasswordCharacter(character))
                {
                    return false;
                }
            }

            return true;
        }

        public void TogglePasswordVisibility()
        {
            SetPasswordVisible(inputType == InputType.Password);
        }

        private void SetPasswordVisible(bool visible)
        {
            inputType = visible ? InputType.Standard : InputType.Password;
            _visibilityIcon.sprite = visible ? _hidePasswordIcon : _showPasswordIcon;
            ForceLabelUpdate();
        }

        private static char ValidatePasswordCharacter(string text, int position, char character)
        {
            return IsAllowedPasswordCharacter(character) ? character : '\0';
        }

        private static bool IsAllowedPasswordCharacter(char character)
        {
            return character >= '!' && character <= '~';
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (isFocused && Input.imeCompositionMode != IMECompositionMode.Off)
            {
                Input.imeCompositionMode = IMECompositionMode.Off;
            }
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            _deselecting = true;
            try
            {
                base.OnDeselect(eventData);
            }
            finally
            {
                _deselecting = false;
            }
        }

        protected override void Append(string input)
        {
            // TMP appends any pending IME text on deselect. Passwords only use committed input.
            if (!_deselecting)
            {
                base.Append(input);
            }
        }
    }
}
