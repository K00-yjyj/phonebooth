using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Escape
{
    // 시작 엘리베이터 안의 닫기·열기 버튼. 탈출 목표를 채워 문이 다시 열린 뒤에만 쓴다.
    // 닫기는 문을 닫고 출발을 기다리고, 열기는 출발 대기 중에만 닫힘을 취소한다. 판정은 서버(ElevatorSync)가 한다.
    public sealed class ElevatorEscapeButton : MonoBehaviour, IInteractable
    {
        public enum Kind
        {
            Close,
            Open,
        }

        [SerializeField]
        private ElevatorEntrySequence _entry;

        [SerializeField]
        private Kind _kind;

        public InteractionInstruction Instruction =>
            _kind == Kind.Close ? new("interactionElevatorDepart") : new("interactionElevatorOpen");

        public bool CanInteract(FirstPersonPlayerController player)
        {
            if (player == null || player.IsDead || ElevatorSync.Instance == null)
            {
                return false;
            }

            return _kind == Kind.Close ? _entry.CanDepart : _entry.IsDeparting;
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            if (_kind == Kind.Close)
            {
                ElevatorSync.Instance.RequestDeparture();
            }
            else
            {
                ElevatorSync.Instance.RequestCancelDeparture();
            }
        }
    }
}
