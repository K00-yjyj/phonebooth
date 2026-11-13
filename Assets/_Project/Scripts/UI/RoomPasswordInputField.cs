using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FactoryEscape.UI
{
    public sealed class RoomPasswordInputField : TMP_InputField
    {
        private bool _deselecting;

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
