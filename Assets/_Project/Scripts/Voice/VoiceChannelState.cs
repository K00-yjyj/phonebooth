using System;
using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using Unity.Netcode;

namespace FactoryEscape.Voice
{
    // 연결된 통화 한 건. 두 사람은 서로 거리와 상관없이 전화 음질로 듣는다.
    public struct VoiceCall : INetworkSerializable, IEquatable<VoiceCall>
    {
        public ulong A;
        public ulong B;

        public bool Has(ulong clientId)
        {
            return A == clientId || B == clientId;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref A);
            serializer.SerializeValue(ref B);
        }

        public bool Equals(VoiceCall other)
        {
            return A == other.A && B == other.B;
        }
    }

    // 게임 씬에 하나 둔다. 누가 사망자 채널에 있는지, 누가 누구와 통화 중인지 서버가 정해 모든 피어에 알린다.
    // 사망 기준은 MonsterTarget.IsAlive(사망 처리 쪽이 false로 바꾼다)다.
    // 실제로 소리를 막는 건 서버(ProximityVoice)이고, 피어는 이 목록으로 재생 방식만 고른다.
    public class VoiceChannelState : NetworkBehaviour
    {
        private NetworkList<ulong> _deadClients;
        private NetworkList<VoiceCall> _calls;
        private const ulong NoSpectatorTarget = ulong.MaxValue;
        private readonly Dictionary<ulong, ulong> _spectatorTargets =
            new Dictionary<ulong, ulong>();
        private ulong _reportedTarget = NoSpectatorTarget;

        public static VoiceChannelState Instance { get; private set; }

        private void Awake()
        {
            _deadClients = new NetworkList<ulong>();
            _calls = new NetworkList<VoiceCall>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                NetworkManager.OnClientDisconnectCallback += RemoveSpectatorTarget;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.OnClientDisconnectCallback -= RemoveSpectatorTarget;
            }
            _spectatorTargets.Clear();
            _reportedTarget = NoSpectatorTarget;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        internal NetworkObject BroadcastListener(NetworkObject viewer)
        {
            if (viewer == null || !viewer.TryGetComponent(out MonsterTarget health))
            {
                return null;
            }
            if (health.IsAlive)
            {
                return viewer;
            }
            if (
                viewer.IsOwner && viewer.TryGetComponent(out FirstPersonPlayerController controller)
            )
            {
                return controller.SpectatedPlayer?.NetworkObject;
            }
            return IsServer && _spectatorTargets.TryGetValue(viewer.OwnerClientId, out ulong id)
                ? FindLivingPlayer(id)
                : null;
        }

        private NetworkObject FindLivingPlayer(ulong id)
        {
            return
                NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out var player)
                && player.IsPlayerObject
                && player.TryGetComponent(out MonsterTarget target)
                && target.IsAlive
                ? player
                : null;
        }

        private void ReportLocalSpectatorTarget()
        {
            var local = NetworkManager.LocalClient?.PlayerObject;
            ulong next = NoSpectatorTarget;
            if (local != null && local.TryGetComponent(out FirstPersonPlayerController controller))
            {
                next = controller.SpectatedPlayer?.NetworkObjectId ?? NoSpectatorTarget;
            }
            if (next != _reportedTarget)
            {
                _reportedTarget = next;
                SetSpectatorTargetRpc(next);
            }
        }

        [Rpc(SendTo.Server)]
        private void SetSpectatorTargetRpc(ulong targetId, RpcParams rpcParams = default)
        {
            ulong viewer = rpcParams.Receive.SenderClientId;
            if (IsDead(viewer) && FindLivingPlayer(targetId) != null)
            {
                _spectatorTargets[viewer] = targetId;
            }
            else
            {
                RemoveSpectatorTarget(viewer);
            }
        }

        private void RemoveSpectatorTarget(ulong clientId)
        {
            _spectatorTargets.Remove(clientId);
        }

        public bool IsDead(ulong clientId)
        {
            if (_deadClients.Contains(clientId))
            {
                return true;
            }

            // 목록 동기화보다 체력 동기화가 먼저 도착해도 사망 즉시 음성을 차단한다.
            foreach (var spawned in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsPlayerObject && spawned.OwnerClientId == clientId)
                {
                    var target = spawned.GetComponent<MonsterTarget>();
                    return target != null && !target.IsAlive;
                }
            }

            return false;
        }

        public bool AreInCall(ulong first, ulong second)
        {
            foreach (var call in _calls)
            {
                if (call.Has(first) && call.Has(second) && first != second)
                {
                    return true;
                }
            }

            return false;
        }

        // 전화부스가 서버에서 부른다. 두 사람 모두 수화기를 들었을 때 연결한다.
        // 이미 다른 통화 중인 사람은 그 통화를 먼저 끊는다.
        public void StartCall(ulong caller, ulong receiver)
        {
            if (!IsServer || caller == receiver || IsDead(caller) || IsDead(receiver))
            {
                return;
            }

            EndCall(caller);
            EndCall(receiver);
            _calls.Add(new VoiceCall { A = caller, B = receiver });
        }

        // 어느 쪽이든 수화기를 내려놓으면 서버에서 부른다.
        public void EndCall(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            for (int i = _calls.Count - 1; i >= 0; i--)
            {
                if (_calls[i].Has(clientId))
                {
                    _calls.RemoveAt(i);
                }
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (IsClient)
            {
                ReportLocalSpectatorTarget();
            }
            if (!IsServer)
            {
                return;
            }

            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var target =
                    client.PlayerObject != null
                        ? client.PlayerObject.GetComponent<MonsterTarget>()
                        : null;
                bool dead = target != null && !target.IsAlive;
                if (dead && !_deadClients.Contains(client.ClientId))
                {
                    _deadClients.Add(client.ClientId);
                    EndCall(client.ClientId);
                }
                // 재세동기로 부활하면 산 사람 채널로 돌려보낸다(S15P31E107-432).
                else if (target != null && !dead && _deadClients.Contains(client.ClientId))
                {
                    _deadClients.Remove(client.ClientId);
                    RemoveSpectatorTarget(client.ClientId);
                }
            }
        }
    }
}
