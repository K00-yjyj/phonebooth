using FactoryEscape.Escape;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Items
{
    // 고른 칸의 아이템을 발 앞 바닥에 버린다. 입력과 안내는 같은 오브젝트의 KeyInteraction(item.drop)이 맡는다.
    // 플레이어에는 이미 item.use용 KeyInteraction이 있어 플레이어 프리팹의 자식 오브젝트에 붙인다.
    // 배터리·캔은 맵 아이템과 같은 ItemPickup으로, 발전기 부품은 발전기 미션이 놓아 수리 완료 뒤 정리에 함께 잡힌다.
    [RequireComponent(typeof(KeyInteraction))]
    public sealed class ItemDrop : NetworkBehaviour
    {
        private const float ForwardDistance = 0.8f;
        private const float FloorSearch = 1f;
        private const float HandHeight = 1f;

        [SerializeField]
        private ItemPickup _pickupPrefab;

        private KeyInteraction _interaction;

        private void Awake()
        {
            _interaction = GetComponent<KeyInteraction>();
            _interaction.SetAvailable(false);
        }

        private void Update()
        {
            _interaction.SetAvailable(IsSpawned && IsOwner && HasItem(HotbarView.SelectedSlot));
        }

        public override void OnNetworkDespawn()
        {
            _interaction.SetAvailable(false);
        }

        public void DropSelected()
        {
            if (
                !IsSpawned
                || !IsOwner
                || FirstPersonPlayerController.InputBlocked
                || !HasItem(HotbarView.SelectedSlot)
            )
            {
                return;
            }

            DropRpc(HotbarView.SelectedSlot);
        }

        // 사망한 순간 서버에서 비운다. 발전기 부품은 미션의 기존 사망·접속 종료 드롭이 처리한다.
        internal void DropOnDeath()
        {
            var inventories = Inventories.Instance;
            if (!IsSpawned || !IsServer || inventories == null || !inventories.IsSpawned)
            {
                return;
            }

            Vector3 floor = FindFloor(NetworkObject.transform);
            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    inventories.TryGetSlot(OwnerClientId, slot, out var kind)
                    && kind != ItemKind.GeneratorPart
                    && inventories.TryTake(OwnerClientId, slot, out _)
                )
                {
                    SpawnPickup(kind, floor);
                }
            }
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void DropRpc(int slot)
        {
            var player = NetworkObject.transform;
            if (
                !HasItem(slot)
                || (player.TryGetComponent<PlayerHealth>(out var health) && health.IsDead)
                || !Inventories.Instance.TryGetSlot(OwnerClientId, slot, out var kind)
            )
            {
                return;
            }

            if (!Inventories.Instance.TryTake(OwnerClientId, slot, out _))
            {
                return;
            }

            Vector3 floor = FindFloor(player);
            if (kind == ItemKind.GeneratorPart)
            {
                // 지난 판에서 들고 온 부품은 이번 판에 발전기가 없으면 쓸 데가 없으니 칸만 비운다.
                var generator = FindGenerator();
                if (generator != null)
                {
                    generator.DropPart(
                        floor,
                        ElevatorShaft.FollowCar(player.position) + Vector3.up * HandHeight
                    );
                }

                return;
            }

            SpawnPickup(kind, floor);
        }

        private void SpawnPickup(ItemKind kind, Vector3 floor)
        {
            var pickup = Instantiate(_pickupPrefab, floor, Quaternion.identity);
            pickup.SetDropped(kind);
            pickup.NetworkObject.Spawn(destroyWithScene: true);
        }

        // 발 앞까지 바닥으로 걸어갈 수 있으면 그곳, 벽 등에 막히면 발밑에 놓는다.
        // 물리 검사 대신 NavMesh로 보아 앞서 버린 아이템 충돌체에 걸리지 않는다.
        // 엘리베이터 도착 직후 서버에 아직 떠난 칸에 있는 것으로 보이면 지금 칸이 있는 층에 놓는다.
        private static Vector3 FindFloor(Transform player)
        {
            if (
                !NavMesh.SamplePosition(
                    player.position,
                    out var feet,
                    FloorSearch,
                    NavMesh.AllAreas
                )
            )
            {
                return ElevatorShaft.FollowCar(player.position);
            }

            Vector3 front = feet.position + player.forward * ForwardDistance;
            return ElevatorShaft.FollowCar(
                NavMesh.Raycast(feet.position, front, out var blocked, NavMesh.AllAreas)
                    ? feet.position
                    : blocked.position
            );
        }

        // 수리를 끝낸 발전기도 찾는다. 완료 뒤 남은 여유분 부품도 바닥에 다시 놓을 수 있어야 한다.
        private static GeneratorMission FindGenerator()
        {
            foreach (var mission in Mission.All)
            {
                if (mission is GeneratorMission generator)
                {
                    return generator;
                }
            }

            return null;
        }

        private bool HasItem(int slot)
        {
            var inventories = Inventories.Instance;
            return inventories != null
                && inventories.IsSpawned
                && inventories.TryGetSlot(OwnerClientId, slot, out _);
        }
    }
}
