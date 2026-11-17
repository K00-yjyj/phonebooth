using System.Collections.Generic;
using Unity.Netcode;

namespace FactoryEscape.Networking
{
    // 방 목록의 JOIN GAME·SPECTATE로 고른 역할(S15P31E107-617)을 접속 승인 데이터로 서버에 보내고, 서버가 정원·게임 상태를 다시 확인한다.
    // UI 버튼 비활성은 안내일 뿐이고 실제 제한은 여기서 한다. 거부 이유는 Frontend 한영 키로 DisconnectReason에 담아 보낸다.
    public static class SpectatorAdmission
    {
        public enum JoinRole : byte
        {
            Player = 1,
            Spectator = 2,
        }

        public const string RejectInvalidRole = "joinRejectInvalidRole";
        public const string RejectPlayersFull = "joinRejectPlayersFull";
        public const string RejectSpectatorFull = "joinRejectSpectatorFull";
        public const string RejectGameStarted = "joinRejectGameStarted";

        // 다른 데이터와 섞이지 않게 앞 바이트로 형식을 표시한다.
        private const byte PayloadTag = 0x6A;

        // 승인됐지만 아직 로비 명단(LobbyRoster.AddClient)에 들어가지 않은 접속. 같은 순간에 들어온 둘이 한 자리를 함께 받지 않게 센다.
        private static readonly Dictionary<ulong, JoinRole> _approved =
            new Dictionary<ulong, JoinRole>();

        // Bootstrap이 NetworkManager마다 한 번 부른다. 방장(서버)은 모든 접속을 이 승인으로 받는다.
        public static void Configure(NetworkManager network)
        {
            if (network == null)
            {
                return;
            }

            network.NetworkConfig.ConnectionApproval = true;
            network.ConnectionApprovalCallback = Approve;
            network.OnClientDisconnectCallback -= Forget;
            network.OnClientDisconnectCallback += Forget;
            network.OnServerStarted -= ForgetAll;
            network.OnServerStarted += ForgetAll;
            Request(JoinRole.Player);
        }

        // 참가하기 전에 클라이언트가 부른다. 방 만들기·참가 코드는 작업자로 들어간다.
        public static void Request(JoinRole role)
        {
            var network = NetworkManager.Singleton;
            if (network != null)
            {
                network.NetworkConfig.ConnectionData = new[] { PayloadTag, (byte)role };
            }
        }

        public sealed class JoinRejectedException : System.Exception
        {
            public JoinRejectedException(string reasonEntry, System.Exception inner)
                : base(reasonEntry, inner)
            {
                ReasonEntry = reasonEntry;
            }

            // Frontend 한영 테이블 키.
            public string ReasonEntry { get; }
        }

        public static bool IsRejectReason(string reason)
        {
            return reason == RejectInvalidRole
                || reason == RejectPlayersFull
                || reason == RejectSpectatorFull
                || reason == RejectGameStarted;
        }

        // LobbyRoster가 새 참가자를 명단에 넣을 때 승인된 역할을 한 번 꺼낸다.
        internal static bool TryTake(ulong clientId, out JoinRole role)
        {
            if (_approved.Remove(clientId, out role))
            {
                return true;
            }

            role = JoinRole.Player;
            return false;
        }

        private static void Approve(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response
        )
        {
            var network = NetworkManager.Singleton;
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (network != null && request.ClientNetworkId == network.LocalClientId)
            {
                response.Approved = true;
                return;
            }

            string reason = Check(request.Payload, out var role);
            response.Approved = reason == null;
            response.Reason = reason;
            // 명단이 있는 로비에서만 기다리는 자리로 센다. 게임 중 들어온 작업자는 명단에 들어가지 않는다.
            if (reason == null && LobbyRoster.Current != null && LobbyRoster.Current.IsSpawned)
            {
                _approved[request.ClientNetworkId] = role;
            }
        }

        // 거부하면 이유 키, 받아들이면 null.
        private static string Check(byte[] payload, out JoinRole role)
        {
            role = JoinRole.Player;
            if (
                payload == null
                || payload.Length != 2
                || payload[0] != PayloadTag
                || (payload[1] != (byte)JoinRole.Player && payload[1] != (byte)JoinRole.Spectator)
            )
            {
                return RejectInvalidRole;
            }

            role = (JoinRole)payload[1];
            var roster = LobbyRoster.Current;
            if (roster == null || !roster.IsSpawned)
            {
                // 게임 중: 관전자는 로비에서만 들어온다. 작업자는 기존 늦은 참가 규칙(PlayerSpawner)을 따른다.
                return role == JoinRole.Spectator ? RejectGameStarted : null;
            }

            int pendingPlayers = 0;
            bool pendingSpectator = false;
            foreach (var approved in _approved)
            {
                if (approved.Value == JoinRole.Spectator)
                {
                    pendingSpectator = true;
                }
                else
                {
                    pendingPlayers++;
                }
            }

            if (role == JoinRole.Spectator)
            {
                return roster.HasSpectator || pendingSpectator ? RejectSpectatorFull : null;
            }

            return roster.WorkerCount + pendingPlayers >= NetworkSession.MaxPlayers
                ? RejectPlayersFull
                : null;
        }

        private static void Forget(ulong clientId)
        {
            _approved.Remove(clientId);
        }

        private static void ForgetAll()
        {
            _approved.Clear();
        }
    }
}
