using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Items
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 놓은 아이템 모델 자리마다 ItemPickup을 스폰한다.
    // 아이템은 주우면 사라지는 오브젝트라 시드로 각자 만든 모델만으로는 동기화되지 않는다. 줍기 판정은 이 네트워크 오브젝트가 맡는다.
    public class ItemSpawner : NetworkBehaviour
    {
        [SerializeField]
        private ItemPickup _pickupPrefab;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnItems;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnItems;
            }
        }

        private void SpawnItems(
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

            var markers = GameObject.Find("SpawnMarkers");
            if (markers == null)
            {
                Debug.LogWarning(
                    "[ItemSpawner] 생성된 맵에 스폰 표시가 없어 아이템을 연결하지 않았습니다."
                );
                return;
            }

            foreach (Transform marker in markers.transform)
            {
                if (!ItemPickup.IsItemMarker(marker.name))
                {
                    continue;
                }

                var pickup = Instantiate(_pickupPrefab, marker.position, Quaternion.identity);
                pickup.NetworkObject.Spawn(destroyWithScene: true);
            }
        }
    }
}
