using System.Collections.Generic;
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

        // 표시 상자는 바닥보다 떠 있으므로 아래로 쏴서 바닥을 찾는다.
        private const float GroundSearchDistance = 4f;

        // 부스 자리는 벽 앞이다. 이 거리 안의 가장 가까운 벽에 부스 뒤판(+Z)을 붙인다.
        private const float WallSearchDistance = 3f;
        private const float WallCheckHeight = 1f;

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

            var markers = GameObject.Find("SpawnMarkers");
            if (markers == null)
            {
                Debug.LogWarning(
                    "[TelephoneSpawner] 생성된 맵에 스폰 표시가 없어 전화부스를 만들지 않았습니다."
                );
                return;
            }

            foreach (Transform marker in markers.transform)
            {
                if (marker.name != SpawnMarkerName)
                {
                    continue;
                }

                Vector3 position = Physics.Raycast(
                    marker.position,
                    Vector3.down,
                    out var ground,
                    GroundSearchDistance,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
                    ? ground.point
                    : marker.position;
                Instantiate(_boothPrefab, position, FacingAwayFromWall(position))
                    .Spawn(destroyWithScene: true);
            }
        }

        // 앞쪽(-Z)으로 플레이어가 다가와 수화기를 들 수 있게 한다.
        private static Quaternion FacingAwayFromWall(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * WallCheckHeight;
            Vector3 wall = Vector3.forward;
            float nearest = float.MaxValue;
            foreach (
                var direction in new[]
                {
                    Vector3.forward,
                    Vector3.back,
                    Vector3.left,
                    Vector3.right,
                }
            )
            {
                if (
                    Physics.Raycast(
                        origin,
                        direction,
                        out var hit,
                        WallSearchDistance,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                    && hit.distance < nearest
                )
                {
                    nearest = hit.distance;
                    wall = direction;
                }
            }

            return Quaternion.LookRotation(wall);
        }
    }
}
