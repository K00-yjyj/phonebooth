using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class RestartControl : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private RestartDevice _device;

        [SerializeField]
        private int _step;
        public RestartDevice Device => _device;
        public InteractionInstruction Instruction
        {
            get
            {
                var mission = _device.Mission;
                bool needsCall = mission != null && !mission.IsCompleted && !_device.CallConnected;
                return new(
                    _step == 2 ? "interactionRestart" : "restartStep" + (_device.Side * 2 + _step),
                    unavailableEntry: needsCall ? "deviceCallRequired" : null
                );
            }
        }

        public bool CanInteract(FirstPersonPlayerController player) =>
            _device.CanUse(player, _step);

        public void Interact(FirstPersonPlayerController player) => _device.Use(player, _step);
    }
}
