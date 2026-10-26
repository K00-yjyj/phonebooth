using System.Collections.Generic;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Telephone
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 맵 생성기가 고른 전화부스 자리(파란 상자)에 부스를 스폰한다.
    // 부스는 벨·통화 상태가 바뀌는 오브젝트라 시드로 각자 만들지 않고 서버가 스폰해 동기화한다.
    public class TelephoneSpawner : NetworkBehaviour
    {
        private const string SpawnMarkerName = "TelephoneSpawnPoint";

        [SerializeField]
        private NetworkObject _boothPrefab;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnBooths;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnBooths;
            }
        }

        private void SpawnBooths(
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
                // The shared placement faces +Z into the wall; this booth's door is on +Z.
                Quaternion rotation =
                    SpawnMarkers.FacingAwayFromWall(position) * Quaternion.Euler(0f, 180f, 0f);
                Instantiate(_boothPrefab, position, rotation).Spawn(destroyWithScene: true);
                count++;
            }

            if (count == 0)
            {
                Debug.LogWarning(
                    "[TelephoneSpawner] 생성된 맵에 스폰 표시가 없어 전화부스를 만들지 않았습니다."
                );
            }
        }
    }
}
