namespace FactoryEscape.Player
{
    public interface IInteractable
    {
        bool CanInteract(FirstPersonPlayerController player);

        void Interact(FirstPersonPlayerController player);
    }
}
