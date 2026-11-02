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

        internal static int CompletedRounds { get; private set; }

        internal static void Capture()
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

                var state = new PlayerState
                {
                    Hits = health.IsDead ? health.MaxHits - 1 : health.Hits,
                    FlashlightCharge = Flashlights.Instance.GetCharge(client.ClientId),
                };
                for (int slot = 0; slot < Inventories.SlotCount; slot++)
                {
                    if (
                        !health.IsDead
                        && Inventories.Instance.TryGetSlot(client.ClientId, slot, out var kind)
                    )
                    {
                        state.Items[slot] = kind;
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
        }
    }
}
