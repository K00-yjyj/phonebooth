using UnityEngine;
using UnityEngine.EventSystems;

namespace FactoryEscape.UI
{
    public sealed class RoomPasswordLockButton : UnityEngine.UI.Button
    {
        private bool _locked;
        private bool _hovered;
        private bool _selectedByPointer;

        public void SetLocked(bool locked)
        {
            bool lockChanged = _locked != locked;
            if (lockChanged)
            {
                _locked = locked;
                _hovered = false;
            }

            DoStateTransition(currentSelectionState, lockChanged);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            base.OnPointerEnter(eventData);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            base.OnPointerExit(eventData);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            _selectedByPointer = eventData is PointerEventData;
            base.OnSelect(eventData);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (state != SelectionState.Pressed && state != SelectionState.Disabled)
            {
                if (_hovered)
                {
                    state = _locked ? SelectionState.Normal : SelectionState.Highlighted;
                }
                else if (_locked)
                {
                    state = SelectionState.Selected;
                }
                else if (state == SelectionState.Highlighted || _selectedByPointer)
                {
                    state = SelectionState.Normal;
                }
            }

            base.DoStateTransition(state, instant);
            if (targetGraphic != null)
            {
                float scale = state == SelectionState.Highlighted ? 1.12f : 1f;
                targetGraphic.rectTransform.localScale = Vector3.one * scale;
            }
        }

        protected override void InstantClearState()
        {
            _hovered = false;
            _selectedByPointer = false;
            base.InstantClearState();
            if (targetGraphic != null)
            {
                targetGraphic.rectTransform.localScale = Vector3.one;
            }
        }
    }
}
