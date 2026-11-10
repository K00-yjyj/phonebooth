using System.Collections.Generic;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Hiding
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 고른 캐비닛 자리에 캐비닛을 스폰한다.
    // 문 열림이 판마다 바뀌는 상태라 시드로 각자 만들지 않고 서버가 스폰해 동기화한다.
    public sealed class HidingCabinetSpawner : NetworkBehaviour
    {
        public const string SpawnMarkerName = "HidingCabinetSpawnPoint";

        [SerializeField]
        private NetworkObject _cabinetPrefab;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnCabinets;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnCabinets;
            }
        }

        private void SpawnCabinets(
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

            foreach (var marker in SpawnMarkers.Find(SpawnMarkerName))
            {
                Vector3 position = SpawnMarkers.Ground(marker.position);
                // 공용 배치는 +Z가 벽을 본다. 캐비닛 문은 +Z라 반대로 돌린다.
                Quaternion rotation =
                    SpawnMarkers.FacingAwayFromWall(position) * Quaternion.Euler(0f, 180f, 0f);
                Instantiate(_cabinetPrefab, position, rotation).Spawn(destroyWithScene: true);
            }
        }
    }
}
