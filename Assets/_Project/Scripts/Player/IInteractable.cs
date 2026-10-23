namespace FactoryEscape.Player
{
    public interface IInteractable
    {
        FactoryEscape.UI.InteractionInstruction Instruction { get; }

        bool CanInteract(FirstPersonPlayerController player);

        void Interact(FirstPersonPlayerController player);
    }
}
