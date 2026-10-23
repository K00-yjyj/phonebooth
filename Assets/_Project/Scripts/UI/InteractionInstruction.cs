using UnityEngine;

namespace FactoryEscape.UI
{
    public enum InteractionInputMode
    {
        Press,
        Hold,
    }

    public readonly struct InteractionInstruction
    {
        public InteractionInstruction(
            string actionEntry,
            InteractionInputMode inputMode = InteractionInputMode.Press,
            int floor = 0
        )
        {
            ActionEntry = actionEntry;
            InputMode = inputMode;
            Floor = floor;
        }

        public string ActionEntry { get; }
        public InteractionInputMode InputMode { get; }
        public int Floor { get; }
        public bool IsValid =>
            !string.IsNullOrWhiteSpace(ActionEntry)
            && (InputMode == InteractionInputMode.Press || InputMode == InteractionInputMode.Hold);
        public string TemplateEntry =>
            InputMode == InteractionInputMode.Hold ? "hudInteractionHold" : "hudInteractionPress";

        public bool IsHeld =>
            InputMode == InteractionInputMode.Hold
            && Input.GetKey(GameSettings.GetKey(GameControlAction.Interact));
    }
}
