using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneBoothDoor : NetworkBehaviour, IInteractable
    {
        [SerializeField]
        private Transform _openPose;

        [SerializeField]
        private Collider _collider;

        [SerializeField]
        private float _degreesPerSecond = 110f;

        private readonly NetworkVariable<bool> _open = new NetworkVariable<bool>();
        private Quaternion _closedRotation;
        private Quaternion _openedRotation;

        public bool IsOpen => _open.Value;
        public InteractionInstruction Instruction =>
            new(IsOpen ? "interactionBoothDoorClose" : "interactionBoothDoorOpen");

        private void Awake()
        {
            _closedRotation = transform.localRotation;
            _openedRotation = Quaternion.Inverse(transform.parent.rotation) * _openPose.rotation;
        }

        public override void OnNetworkSpawn()
        {
            transform.localRotation = IsOpen ? _openedRotation : _closedRotation;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation,
                IsOpen ? _openedRotation : _closedRotation,
                _degreesPerSecond * Time.deltaTime
            );
        }

        public bool CanInteract(FirstPersonPlayerController player) =>
            IsSpawned && player != null && !player.IsDead;

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                ToggleRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void ToggleRpc(RpcParams rpcParams = default)
        {
            if (
                !NetworkManager.ConnectedClients.TryGetValue(
                    rpcParams.Receive.SenderClientId,
                    out var client
                )
                || client.PlayerObject == null
                || !client.PlayerObject.TryGetComponent(out FirstPersonPlayerController player)
                || !CanInteract(player)
            )
            {
                return;
            }

            // Client targeting handles aim/occlusion; the server still checks the real sender's reach.
            Vector3 origin = player.transform.position + Vector3.up;
            if (
                Vector3.Distance(origin, _collider.ClosestPoint(origin))
                > player.InteractionDistance
            )
            {
                return;
            }

            _open.Value = !_open.Value;
        }
    }
}
