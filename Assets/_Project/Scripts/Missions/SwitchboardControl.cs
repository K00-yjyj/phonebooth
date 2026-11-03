using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class SwitchboardControl : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private SwitchboardPanel _panel;

        [SerializeField]
        private bool _wire;

        [SerializeField]
        private int _index;

        public bool IsSocketFor(SwitchboardPanel panel) => !_wire && _panel == panel;

        public InteractionInstruction Instruction
        {
            get
            {
                if (_wire)
                {
                    return new(
                        _panel.HeldWire == _index
                            ? "interactionWireReturn"
                            : "interactionWire" + _index
                    );
                }
                return new("interactionWireSocket", floor: _index + 1);
            }
        }

        public bool CanInteract(FirstPersonPlayerController player) =>
            _panel.CanUse(player, _wire, _index);

        public void Interact(FirstPersonPlayerController player) =>
            _panel.Use(player, _wire, _index);
    }
}
