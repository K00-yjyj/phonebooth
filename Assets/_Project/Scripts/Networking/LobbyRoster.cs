using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 로비 참가자 목록. 접속 목록은 서버만 알기 때문에 서버가 갱신해 모두에게 동기화한다.
    public class LobbyRoster : NetworkBehaviour
    {
        public NetworkList<ulong> ClientIds { get; private set; }

        private void Awake()
        {
            ClientIds = new NetworkList<ulong>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            foreach (var clientId in NetworkManager.ConnectedClientsIds)
            {
                ClientIds.Add(clientId);
            }

            NetworkManager.OnClientConnectedCallback += AddClient;
            NetworkManager.OnClientDisconnectCallback += RemoveClient;
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer)
            {
                return;
            }

            NetworkManager.OnClientConnectedCallback -= AddClient;
            NetworkManager.OnClientDisconnectCallback -= RemoveClient;
        }

        private void AddClient(ulong clientId)
        {
            if (!ClientIds.Contains(clientId))
            {
                ClientIds.Add(clientId);
            }
        }

        private void RemoveClient(ulong clientId)
        {
            ClientIds.Remove(clientId);
        }
    }
}
