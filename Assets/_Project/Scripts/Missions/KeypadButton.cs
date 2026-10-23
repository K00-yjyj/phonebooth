using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 보안 코드 키패드의 버튼 하나(숫자·지우기·입력). 자기 충돌체에 붙여 E 대상이 되고, 실제 처리는 SecurityCodeMission이 한다.
    public sealed class KeypadButton : MonoBehaviour, IInteractable
    {
        public enum Key
        {
            Digit,
            Clear,
            Enter,
        }

        [SerializeField]
        private SecurityCodeMission _mission;

        [SerializeField]
        private Key _key;

        [SerializeField, Range(0, 9)]
        private int _digit;

        public SecurityCodeMission Mission => _mission;

        // 숫자는 공통 안내의 숫자 인자({floor})로 넘겨 "[E] 5 누르기"처럼 보이게 한다.
        public InteractionInstruction Instruction =>
            _key switch
            {
                Key.Digit => new("interactionKeypadDigit", floor: _digit),
                Key.Clear => new("interactionKeypadClear"),
                Key.Enter => new("interactionKeypadEnter"),
                _ => default,
            };

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return _mission.CanUse(player);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            _mission.Use(player, _key, _digit);
        }
    }
}
