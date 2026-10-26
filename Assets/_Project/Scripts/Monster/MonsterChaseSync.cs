using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 지금 쫓는 플레이어를 클라이언트에 알린다. 추격 음악을 쫓기는 사람에게만 틀기 위해 쓴다.
    // 추격 판단은 서버의 MonsterBrain이 맡고, 여기서는 그 결과만 보낸다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterChaseSync : NetworkBehaviour
    {
        private const ulong NoTarget = ulong.MaxValue;

        private static readonly List<MonsterChaseSync> _spawned = new List<MonsterChaseSync>();

        private readonly NetworkVariable<ulong> _chasedClientId = new NetworkVariable<ulong>(
            NoTarget
        );

        private MonsterBrain _brain;

        public static bool IsChasing(ulong clientId)
        {
            foreach (var sync in _spawned)
            {
                if (sync._chasedClientId.Value == clientId)
                {
                    return true;
                }
            }

            return false;
        }

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
        }

        public override void OnNetworkSpawn()
        {
            _spawned.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            _spawned.Remove(this);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            ulong chased = NoTarget;
            if (_brain.State == MonsterState.Chase && _brain.Chased != null)
            {
                var player = _brain.Chased.GetComponent<NetworkObject>();
                if (player != null)
                {
                    chased = player.OwnerClientId;
                }
            }

            if (_chasedClientId.Value != chased)
            {
                _chasedClientId.Value = chased;
            }
        }
    }
}
