using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Items
{
    // 입력과 안내는 KeyInteraction이 맡고, 캔 소비·체력 회복은 서버가 함께 처리한다.
    [RequireComponent(typeof(PlayerHealth), typeof(KeyInteraction))]
    public sealed class RecoveryItemUse : NetworkBehaviour
    {
        private PlayerHealth _health;
        private KeyInteraction _interaction;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _interaction = GetComponent<KeyInteraction>();
            _interaction.SetAvailable(false);
        }

        private void Update()
        {
            _interaction.SetAvailable(IsSpawned && IsOwner && CanUse(HotbarView.SelectedSlot));
        }

        public override void OnNetworkDespawn()
        {
            _interaction.SetAvailable(false);
        }

        public void UseSelected()
        {
            if (
                !IsSpawned
                || !IsOwner
                || FirstPersonPlayerController.InputBlocked
                || !CanUse(HotbarView.SelectedSlot)
            )
            {
                return;
            }

            UseRpc(HotbarView.SelectedSlot);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void UseRpc(int slot)
        {
            if (!CanUse(slot) || !Inventories.Instance.TryTake(OwnerClientId, slot, out _))
            {
                return;
            }

            _health.TryRecover();
        }

        private bool CanUse(int slot)
        {
            var inventories = Inventories.Instance;
            return _health.IsWounded
                && inventories != null
                && inventories.IsSpawned
                && inventories.TryGetSlot(OwnerClientId, slot, out var kind)
                && kind == ItemKind.Recovery;
        }
    }
}
