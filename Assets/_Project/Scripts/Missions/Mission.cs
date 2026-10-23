using System.Collections.Generic;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 구역 미션 하나. 완료는 서버가 정해 모두에게 동기화하고 MissionDirector가 집계한다.
    // 새 기믹은 이 클래스를 상속해 조작만 구현하고, 끝나면 Complete()를 부른다.
    public abstract class Mission : NetworkBehaviour
    {
        public const ulong NoClient = ulong.MaxValue;
        public const string SpawnMarkerName = "MissionSpawnPoint";

        private const float MarkerSearchRadius = 2f;

        private static readonly List<Mission> _all = new List<Mission>();

        private readonly NetworkVariable<bool> _completed = new NetworkVariable<bool>();

        public static IReadOnlyList<Mission> All => _all;

        public bool IsCompleted => _completed.Value;

        public int Floor => MissionDirector.Instance.FloorOf(transform.position);

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
            SpawnMarkers.Hide(SpawnMarkerName, transform.position, MarkerSearchRadius);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
        }

        // 서버에서만 부른다. 두 번 불러도 한 번만 집계된다.
        protected void Complete()
        {
            if (!IsServer || _completed.Value)
            {
                return;
            }

            _completed.Value = true;
            MissionDirector.Instance.ReportCompleted(this);
        }

        // 기획서 부스와 같은 기준: 수평 거리와 높이 차 안에 살아 있는 플레이어가 있어야 조작할 수 있다.
        protected bool IsPlayerInRange(ulong clientId, float distance, float height)
        {
            NetworkObject player;
            if (IsServer)
            {
                player = NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                    ? client.PlayerObject
                    : null;
            }
            else
            {
                player =
                    clientId == NetworkManager.LocalClientId
                        ? NetworkManager.LocalClient?.PlayerObject
                        : null;
            }

            if (player == null)
            {
                return false;
            }

            var target = player.GetComponent<Monster.MonsterTarget>();
            if (target != null && !target.IsAlive)
            {
                return false;
            }

            Vector3 offset = player.transform.position - transform.position;
            return new Vector2(offset.x, offset.z).sqrMagnitude <= distance * distance
                && Mathf.Abs(offset.y) <= height;
        }
    }
}
