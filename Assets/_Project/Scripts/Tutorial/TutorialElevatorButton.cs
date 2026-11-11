using FactoryEscape.Escape;
using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Tutorial
{
    // 튜토리얼 탈출 엘리베이터의 닫기 버튼. 게임의 ElevatorEscapeButton은 ElevatorSync(서버 출발 판정)가 필요해
    // 혼자 하는 튜토리얼에서는 눌렸는지만 TutorialDirector에 알린다.
    public sealed class TutorialElevatorButton : MonoBehaviour, IInteractable
    {
        [SerializeField]
        private ElevatorButtonLamp _lamp;

        // 엘리베이터 안에 들어온 동안만 TutorialDirector가 켠다. 밖에서 눌러 혼자 갇히지 않게 한다.
        public bool Available { get; set; }

        public bool Pressed { get; private set; }

        public InteractionInstruction Instruction => new("interactionElevatorDepart");

        public bool CanInteract(FirstPersonPlayerController player) =>
            player != null && !player.IsDead && Available && !Pressed;

        public void Interact(FirstPersonPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            Pressed = true;
            if (_lamp != null)
            {
                _lamp.SetLit(true);
            }
        }
    }
}
