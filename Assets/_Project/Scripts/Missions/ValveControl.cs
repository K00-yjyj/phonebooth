using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 밸브 미션의 조작부 하나(바퀴·배출 레버·확정 버튼). 자기 충돌체에 붙여 E 대상이 되고, 실제 처리는 ValveMission이 한다.
    public sealed class ValveControl : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private ValveMission _mission;

        [SerializeField]
        private ValveMission.Action _kind;

        public ValveMission Mission => _mission;
        public ValveMission.Action Kind => _kind;

        public InteractionInstruction Instruction =>
            _kind switch
            {
                ValveMission.Action.Raise => new(
                    "interactionValveRaise",
                    InteractionInputMode.Hold
                ),
                ValveMission.Action.Lower => new(
                    "interactionValveLower",
                    InteractionInputMode.Hold
                ),
                ValveMission.Action.Confirm => new("interactionValveConfirm"),
                _ => default,
            };

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return _mission.CanUse(player);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            _mission.Use(player, _kind);
        }
    }
}
