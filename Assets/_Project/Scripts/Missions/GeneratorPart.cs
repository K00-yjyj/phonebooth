using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 바닥에 떨어진 발전기 부품 하나. GeneratorMission이 서버에서 스폰하고, E로 주우면 인벤토리 한 칸에 들어간다.
    // 부품을 든 사람이 죽거나 나가면 GeneratorMission이 그 자리에 다시 떨어뜨린다.
    public sealed class GeneratorPart : NetworkBehaviour, IInteractable, IElevatorCargo
    {
        // 플레이어의 상호작용 거리에 네트워크 지연·카메라 높이만큼 여유를 둔 서버 확인 거리(ItemPickup과 같다).
        private const float MaxPickupDistance = 4f;

        // 떨어질 때 포물선으로 날아가는 시간과 높이.
        private const float DropSeconds = 0.45f;
        private const float DropArc = 0.6f;

        private bool _taken;
        private Vector3 _dropFrom;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _dropStartedAt;
        private bool _dropping;

        public InteractionInstruction Instruction => new("interactionPickupPart");

        // 서버가 스폰 직후 부른다. 모든 화면에서 from에서 지금 자리로 툭 튀어 떨어지는 모습만 보여 준다.
        [Rpc(SendTo.Everyone)]
        public void PlayDropFromRpc(Vector3 from)
        {
            _dropFrom = from;
            _restPosition = transform.position;
            _restRotation = transform.rotation;
            _dropStartedAt = Time.time;
            _dropping = true;
        }

        private void Update()
        {
            if (!_dropping)
            {
                return;
            }

            float t = (Time.time - _dropStartedAt) / DropSeconds;
            if (t >= 1f)
            {
                _dropping = false;
                transform.SetPositionAndRotation(_restPosition, _restRotation);
                return;
            }

            Vector3 position = Vector3.Lerp(_dropFrom, _restPosition, t);
            position.y += DropArc * 4f * t * (1f - t);
            transform.SetPositionAndRotation(
                position,
                _restRotation * Quaternion.Euler(0f, (1f - t) * 540f, (1f - t) * 180f)
            );
        }

        // 칸이 다 차 있으면 E 안내도 띄우지 않는다.
        public bool CanInteract(FirstPersonPlayerController player)
        {
            var inventories = Inventories.Instance;
            return IsSpawned
                && player != null
                && !player.IsDead
                && !_taken
                && inventories != null
                && inventories.HasFreeSlot(NetworkManager.LocalClientId);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (player == null || player.IsDead)
            {
                return;
            }

            // 응답이 오기 전 같은 부품을 또 누르지 않게 내 화면에서 먼저 막는다. 실제 판정은 서버가 한다.
            _taken = true;
            PickUpRpc();
        }

        [Rpc(SendTo.Server)]
        private void PickUpRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var player = NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                ? client.PlayerObject
                : null;
            if (
                !IsSpawned
                || player == null
                || (
                    player.TryGetComponent<FirstPersonPlayerController>(out var controller)
                    && controller.IsDead
                )
                || Vector3.Distance(player.transform.position, transform.position)
                    > MaxPickupDistance
                || Inventories.Instance == null
                || !Inventories.Instance.TryAdd(sender, ItemKind.GeneratorPart)
            )
            {
                RejectRpc(RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }

            NetworkObject.Despawn();
        }

        // 서버가 줍기를 거절하면 그 사람 화면에서 다시 주울 수 있게 푼다.
        [Rpc(SendTo.SpecifiedInParams)]
        private void RejectRpc(RpcParams rpcParams)
        {
            _taken = false;
        }

        // 떨어지는 중이면 날아가는 도중이 아니라 내려앉을 자리로 본다.
        public Vector3 Position => _dropping ? _restPosition : transform.position;

        public void MoveBy(Vector3 offset)
        {
            if (IsServer && IsSpawned)
            {
                MoveToRpc(Position + offset);
            }
        }

        // 도착 자리를 보내 같은 이동을 두 번 받아도 한 번만 옮겨진다. 떨어지는 연출도 새 자리 기준으로 이어 간다.
        [Rpc(SendTo.Everyone)]
        private void MoveToRpc(Vector3 position)
        {
            Vector3 offset = position - Position;
            _dropFrom += offset;
            _restPosition += offset;
            transform.position += offset;
        }
    }
}
