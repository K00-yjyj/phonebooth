using FactoryEscape.Player;
using UnityEngine;

namespace FactoryEscape.Escape
{
    // 엘리베이터 층 버튼과 호출 버튼. 플레이어가 바라보고 E키(Interact)를 누르면 눌린다.
    public sealed class ElevatorButton : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private ElevatorShaft _shaft;

        [SerializeField]
        private int _floor; // 0 = 1층. 호출 버튼은 버튼이 붙은 층

        public int Floor => _floor;

        public FactoryEscape.UI.InteractionInstruction Instruction =>
            new(
                name == "CallButton" ? "interactionElevatorCall" : "interactionElevatorFloor",
                floor: _floor + 1
            );

        // 이동 중에는 RequestFloor가 어차피 무시하므로 상호작용 대상으로 잡지 않는다.
        public bool CanInteract(FirstPersonPlayerController player) =>
            player != null && !player.IsDead && !_shaft.IsMoving;

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                Press();
            }
        }

        public void Press()
        {
            _shaft.RequestFloor(_floor);
        }
    }
}
