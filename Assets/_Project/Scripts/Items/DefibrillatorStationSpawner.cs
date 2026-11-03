using System.Collections.Generic;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Items
{
    // 게임 씬에 하나 둔다. 맵 생성기가 층마다 고른 자리에 서버가 재세동기 스테이션을 스폰하고,
    // 재세동기를 든 플레이어가 죽으면 시체 옆 바닥에 떨어뜨려 다른 사람이 주워 쓰게 한다.
    public sealed class DefibrillatorStationSpawner : NetworkBehaviour
    {
        public const string SpawnMarkerName = "DefibrillatorStationSpawnPoint";

        private const float FloorSearch = 2f;

        [SerializeField]
        private DefibrillatorStation _stationPrefab;

        [SerializeField]
        private ItemPickup _pickupPrefab;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnStations;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnStations;
            }
        }

        private void SpawnStations(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut
        )
        {
            if (sceneName != gameObject.scene.name)
            {
                return;
            }

            int count = 0;
            foreach (var marker in SpawnMarkers.Find(SpawnMarkerName))
            {
                Vector3 position = SpawnMarkers.Ground(marker.position);
                // 카트 뒤쪽(-Z)이 벽에 붙고 앞쪽이 통로를 보게 한다.
                Quaternion rotation =
                    SpawnMarkers.FacingAwayFromWall(position) * Quaternion.Euler(0f, 180f, 0f);
                Instantiate(_stationPrefab, position, rotation)
                    .NetworkObject.Spawn(destroyWithScene: true);
                count++;
            }

            if (count == 0)
            {
                Debug.LogWarning(
                    "[DefibrillatorStationSpawner] 생성된 맵에 스폰 표시가 없어 재세동기 스테이션을 만들지 않았습니다."
                );
            }
        }

        private void Update()
        {
            if (IsServer)
            {
                DropFromDeadCarriers();
            }
        }

        private void DropFromDeadCarriers()
        {
            var inventories = Inventories.Instance;
            if (inventories == null || !inventories.IsSpawned)
            {
                return;
            }

            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (
                    player == null
                    || !player.TryGetComponent<PlayerHealth>(out var health)
                    || !health.IsDead
                )
                {
                    continue;
                }

                for (int slot = 0; slot < Inventories.SlotCount; slot++)
                {
                    if (
                        inventories.TryGetSlot(client.ClientId, slot, out var kind)
                        && kind == ItemKind.Defibrillator
                        && inventories.TryTake(client.ClientId, slot, out _)
                    )
                    {
                        Drop(health.CorpsePosition);
                    }
                }
            }
        }

        private void Drop(Vector3 near)
        {
            Vector3 floor = NavMesh.SamplePosition(near, out var hit, FloorSearch, NavMesh.AllAreas)
                ? hit.position
                : near;
            var pickup = Instantiate(_pickupPrefab, floor, Quaternion.identity);
            pickup.SetDropped(ItemKind.Defibrillator);
            pickup.NetworkObject.Spawn(destroyWithScene: true);
        }
    }
}
