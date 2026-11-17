using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 외부 관전자(S15P31E107-617) 자리. 작업자 MaxPlayers명과 별도로 한 명이 로비에서 골라 들어온다.
    // 로비에서는 LobbyRoster 명단이, 게임 씬에서는 PlayerSpawner가 동기화한 값이 기준이다.
    // 사망한 작업자의 관전(FirstPersonPlayerController.IsSpectating)과는 다른 역할이다.
    public static class SpectatorSlot
    {
        public const int Capacity = 1;
        public const int NoSeat = -1;
        public const ulong None = ulong.MaxValue;

        public static ulong ClientId
        {
            get
            {
                if (PlayerSpawner.TryGetSpectator(out var clientId))
                {
                    return clientId;
                }

                var roster = LobbyRoster.Current;
                if (roster != null && roster.IsSpawned)
                {
                    foreach (var member in roster.Members)
                    {
                        if (member.Spectator)
                        {
                            return member.ClientId;
                        }
                    }

                    return None;
                }

                // 게임 씬의 PlayerSpawner가 아직 스폰되지 않은 동안 서버는 로비에서 받아 둔 역할을 쓴다.
                if (PlayerSpawner.TryGetRememberedSpectatorId(out clientId))
                {
                    return clientId;
                }

                return None;
            }
        }

        public static bool IsSpectator(ulong clientId)
        {
            return clientId != None && ClientId == clientId;
        }

        public static bool IsLocalSpectator
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network != null
                    && network.IsConnectedClient
                    && IsSpectator(network.LocalClientId);
            }
        }
    }
}
