using System.Collections.Generic;
using FactoryEscape.Items;
using FactoryEscape.Player;
using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 성공한 판의 서버 상태만 보관한다. 씬 오브젝트는 새로 만들어 시체·관전·맵 상태를 함께 초기화한다.
    internal static class RoundContinuation
    {
        private sealed class PlayerState
        {
            public int Hits;
            public readonly ItemKind?[] Items = new ItemKind?[Inventories.SlotCount];
            public float FlashlightCharge;
        }

        private static readonly Dictionary<ulong, PlayerState> _players = new();

        private static string _runId;

        internal static int CompletedRounds { get; private set; }

        // 성공해서 다음 단계로 이어지는 판들을 한 게임으로 묶는 ID. 사이트 전적이 단계들을 한 줄로 보여 준다.
        // 실패하거나 방을 나가 이어하기가 초기화되면 다음 판에서 새로 만든다.
        internal static string RunId => _runId ??= System.Guid.NewGuid().ToString("N");

        internal static void Capture(ulong[] escaped)
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            _players.Clear();
            PlayerSpawner.RememberCurrentSeats();
            foreach (var client in network.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || !player.TryGetComponent<PlayerHealth>(out var health))
                {
                    continue;
                }

                bool didEscape = System.Array.IndexOf(escaped, client.ClientId) >= 0;
                var state = new PlayerState
                {
                    Hits = didEscape ? health.Hits : health.MaxHits - 1,
                    FlashlightCharge = Flashlights.Instance.GetCharge(client.ClientId),
                };
                if (didEscape)
                {
                    for (int slot = 0; slot < Inventories.SlotCount; slot++)
                    {
                        if (Inventories.Instance.TryGetSlot(client.ClientId, slot, out var kind))
                        {
                            state.Items[slot] = kind;
                        }
                    }
                }

                _players.Add(client.ClientId, state);
            }

            CompletedRounds++;
        }

        internal static void InitializePlayer(ulong clientId, PlayerHealth health)
        {
            if (_players.TryGetValue(clientId, out var state))
            {
                health.InitializeForNextRound(state.Hits);
            }
        }

        internal static void RestoreInventory(Inventories inventories)
        {
            foreach (var pair in _players)
            {
                if (NetworkManager.Singleton.ConnectedClients.ContainsKey(pair.Key))
                {
                    inventories.RestoreSlots(pair.Key, pair.Value.Items);
                }
            }
        }

        internal static void RestoreFlashlights(Flashlights flashlights)
        {
            foreach (var pair in _players)
            {
                if (NetworkManager.Singleton.ConnectedClients.ContainsKey(pair.Key))
                {
                    flashlights.RestoreCharge(pair.Key, pair.Value.FlashlightCharge);
                }
            }
        }

        internal static void Clear()
        {
            _players.Clear();
            CompletedRounds = 0;
            _runId = null;
        }
    }
}
