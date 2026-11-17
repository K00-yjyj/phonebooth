using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Networking
{
    // 게임 씬에 하나 둔다. 모든 피어가 씬을 열고 맵을 만든 뒤에 서버가 플레이어를 스폰해야
    // 아직 맵이 없는 클라이언트에서 캐릭터가 바닥 아래로 떨어지지 않는다.
    // 자리는 로비 계약서 자리 번호(Seat)대로 PlayerStart의 Spot_1~Spot_4를 쓴다.
    public class PlayerSpawner : NetworkBehaviour
    {
        private const string PlayerStartName = "PlayerStart";

        // 로비 씬이 닫히면 LobbyRoster도 사라지므로, 서버가 자리와 닉네임을 함께 받아 둔다.
        private static readonly Dictionary<ulong, LobbyMember> _lobbyMembers =
            new Dictionary<ulong, LobbyMember>();

        [SerializeField]
        private NetworkObject _playerPrefab;

        private static PlayerSpawner _current;

        // 첫 스폰(전원 로드 완료)이 끝났는지. 그 뒤 들어온 사람은 늦은 참가자로 처리한다.
        private bool _roundStarted;

        // 게임 씬에서도 모든 화면이 같은 자리와 닉네임을 쓰도록 서버가 참가자 정보를 나눠 준다.
        private NetworkList<LobbyMember> _seats;

        // 로비에서 관전자를 고른 클라이언트. 캐릭터를 만들지 않고 각 화면이 관전 카메라를 켤지 정한다.
        private readonly NetworkVariable<ulong> _spectatorClientId = new(SpectatorSlot.None);

        // 서버가 플레이어를 직접 배치하는 씬인지. 플레이어 컨트롤러가 스스로 시작 위치를 찾지 않게 한다.
        public static bool PlacesPlayers { get; private set; }

        public static void RememberSeats(NetworkList<LobbyMember> members)
        {
            _lobbyMembers.Clear();
            foreach (var member in members)
            {
                _lobbyMembers[member.ClientId] = member;
            }
        }

        internal static bool TryGetRememberedMember(ulong clientId, out LobbyMember member)
        {
            return _lobbyMembers.TryGetValue(clientId, out member);
        }

        internal static void ClearRememberedMembers()
        {
            _lobbyMembers.Clear();
            RoundContinuation.Clear();
        }

        internal static void RememberCurrentSeats()
        {
            if (_current != null)
            {
                // 작업자 자리만 동기화하므로 다음 판·로비로 넘길 관전자는 따로 붙인다.
                var hasSpectator = TryGetRememberedSpectator(out var spectator);
                RememberSeats(_current._seats);
                if (hasSpectator && _current._spectatorClientId.Value == spectator.ClientId)
                {
                    _lobbyMembers[spectator.ClientId] = spectator;
                }
            }
        }

        internal static bool TryGetSpectator(out ulong clientId)
        {
            clientId = SpectatorSlot.None;
            if (_current == null || !_current.IsSpawned)
            {
                return false;
            }

            clientId = _current._spectatorClientId.Value;
            return clientId != SpectatorSlot.None;
        }

        internal static bool TryGetRememberedSpectatorId(out ulong clientId)
        {
            var found = TryGetRememberedSpectator(out var spectator);
            clientId = found ? spectator.ClientId : SpectatorSlot.None;
            return found;
        }

        private static bool TryGetRememberedSpectator(out LobbyMember spectator)
        {
            foreach (var member in _lobbyMembers.Values)
            {
                if (member.Spectator)
                {
                    spectator = member;
                    return true;
                }
            }

            spectator = default;
            return false;
        }

        // 스폰된 플레이어의 자리 번호(0부터). ESC 메뉴처럼 게임 씬에서 이름을 보여 줄 때 쓴다.
        public static bool TryGetSeat(ulong clientId, out int seat)
        {
            var found = TryGetMember(clientId, out var member);
            seat = member.Seat;
            return found;
        }

        // 외부 관전자의 1~4번 선택용. 나간 작업자도 자리 기록은 남아 있어 "연결 끊김"을 구분할 수 있다.
        public static bool TryGetMemberAtSeat(int seat, out LobbyMember member)
        {
            if (_current != null && _current.IsSpawned)
            {
                foreach (var candidate in _current._seats)
                {
                    if (candidate.Seat == seat)
                    {
                        member = candidate;
                        return true;
                    }
                }
            }

            member = default;
            return false;
        }

        public static bool TryGetMember(ulong clientId, out LobbyMember member)
        {
            if (_current != null && _current.IsSpawned)
            {
                foreach (var candidate in _current._seats)
                {
                    if (candidate.ClientId == clientId)
                    {
                        member = candidate;
                        return true;
                    }
                }
            }

            member = default;
            return false;
        }

        private void Awake()
        {
            _seats = new NetworkList<LobbyMember>();
        }

        public override void OnNetworkSpawn()
        {
            _current = this;
            PlacesPlayers = true;
            if (IsServer)
            {
                if (
                    TryGetRememberedSpectator(out var spectator)
                    && NetworkManager.ConnectedClients.ContainsKey(spectator.ClientId)
                )
                {
                    _spectatorClientId.Value = spectator.ClientId;
                }

                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnPlayers;
                NetworkManager.SceneManager.OnSynchronizeComplete += SpawnLateJoiner;
                NetworkManager.OnClientDisconnectCallback += ForgetSpectator;
            }

            // 관전자 화면에는 캐릭터 대신 관전 카메라를 둔다. 이 씬 오브젝트라 씬이 닫히면 함께 사라진다.
            if (SpectatorSlot.IsLocalSpectator)
            {
                FactoryEscape.Player.SpectatorObserver.Create(gameObject.scene);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_current == this)
            {
                _current = null;
            }

            PlacesPlayers = false;
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnPlayers;
                NetworkManager.SceneManager.OnSynchronizeComplete -= SpawnLateJoiner;
                NetworkManager.OnClientDisconnectCallback -= ForgetSpectator;
            }
        }

        // 관전자가 나가면 자리를 비운다. 게임은 그대로 진행되고 작업자 수는 바뀌지 않는다.
        private void ForgetSpectator(ulong clientId)
        {
            if (_spectatorClientId.Value != clientId)
            {
                return;
            }

            _spectatorClientId.Value = SpectatorSlot.None;
            _lobbyMembers.Remove(clientId);
        }

        private void SpawnPlayers(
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

            foreach (var clientId in clientsTimedOut)
            {
                Debug.LogWarning(
                    $"[PlayerSpawner] {clientId}번 클라이언트가 게임 씬을 제때 열지 못해 스폰하지 않았습니다."
                );
            }

            var playerStart = GameObject.Find(PlayerStartName);
            if (playerStart == null)
            {
                Debug.LogError(
                    "[PlayerSpawner] 생성된 맵에 PlayerStart가 없어 플레이어를 스폰하지 못했습니다."
                );
                return;
            }

            foreach (var (clientId, seat) in AssignSeats(clientsCompleted))
            {
                var player = Instantiate(
                    _playerPrefab,
                    SpawnPosition(playerStart.transform, seat),
                    playerStart.transform.rotation
                );
                RoundContinuation.InitializePlayer(
                    clientId,
                    player.GetComponent<FactoryEscape.Player.PlayerHealth>()
                );
                player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
                _lobbyMembers.TryGetValue(clientId, out var member);
                member.ClientId = clientId;
                member.Seat = seat;
                _seats.Add(member);
            }

            _roundStarted = true;
        }

        // 게임이 시작된 뒤 들어온 사람(재접속 포함)은 맵을 받은 뒤 시작 엘리베이터에 시체로 스폰해 관전자로 만든다.
        // 스폰하지 않으면 조작할 캐릭터도 관전 화면도 없이 갇힌다.
        private void SpawnLateJoiner(ulong clientId)
        {
            if (
                !_roundStarted
                || !NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                || client.PlayerObject != null
                || clientId == _spectatorClientId.Value
            )
            {
                return;
            }

            // 관전 자리는 로비에서만 정해진다. 세션 잠금이 실패해 접속 중인 작업자가 이미 정원인 판에 들어온 사람은
            // 다섯 번째 작업자나 새 관전자로 넣지 않고 내보낸다. 끊겼다 다시 온 작업자는 빈자리가 있어 기존처럼 들어온다.
            if (ConnectedWorkerCount() >= NetworkSession.MaxPlayers)
            {
                Debug.LogWarning(
                    $"[PlayerSpawner] 작업자 정원이 찬 게임에 {clientId}번 클라이언트가 들어와 내보냅니다."
                );
                NetworkManager.DisconnectClient(clientId);
                return;
            }

            var playerStart = GameObject.Find(PlayerStartName);
            if (playerStart == null)
            {
                return;
            }

            int seat = NextFreeSeat();
            var player = Instantiate(
                _playerPrefab,
                SpawnPosition(playerStart.transform, seat),
                playerStart.transform.rotation
            );
            player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
            _seats.Add(new LobbyMember { ClientId = clientId, Seat = seat });
            player.GetComponent<FactoryEscape.Player.PlayerHealth>().KillOnLateJoin();
            Debug.Log(
                $"[PlayerSpawner] {clientId}번 클라이언트가 게임 중에 들어와 관전자로 넣었습니다."
            );
        }

        private int ConnectedWorkerCount()
        {
            int count = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (client.PlayerObject != null)
                {
                    count++;
                }
            }

            return count;
        }

        private int NextFreeSeat()
        {
            int seat = 0;
            foreach (var member in _seats)
            {
                seat = Mathf.Max(seat, member.Seat + 1);
            }

            return seat;
        }

        // 맵의 스폰 자리(Spot_1~4)는 엘리베이터 안 2x2다. 그보다 많은 인원은 두 열 사이(x 0)에 앞뒤로 세워
        // 엘리베이터 밖으로 나가지 않게 한다. 스폰 자리 수는 PlayerStart의 자식 수다.
        private static Vector3 SpawnPosition(Transform playerStart, int seat)
        {
            var spot = playerStart.Find($"Spot_{seat + 1}");
            if (spot != null)
            {
                return spot.position;
            }

            int extra = seat - playerStart.childCount;
            return playerStart.TransformPoint(new Vector3(0f, 0f, 1f - extra % 3));
        }

        // 로비 자리를 먼저 그대로 주고, 로비 자리가 없는 사람에게 남은 앞자리를 준다.
        private Dictionary<ulong, int> AssignSeats(List<ulong> clientIds)
        {
            var seats = new Dictionary<ulong, int>();
            var taken = new HashSet<int>();
            foreach (var clientId in clientIds)
            {
                if (
                    _lobbyMembers.TryGetValue(clientId, out var member)
                    && member.Seat < NetworkSession.MaxPlayers
                    && taken.Add(member.Seat)
                )
                {
                    seats[clientId] = member.Seat;
                }
            }

            int nextSeat = 0;
            foreach (var clientId in clientIds)
            {
                if (seats.ContainsKey(clientId))
                {
                    continue;
                }

                while (taken.Contains(nextSeat))
                {
                    nextSeat++;
                }

                taken.Add(nextSeat);
                seats[clientId] = nextSeat;
            }

            // 이미 캐릭터가 있는 사람과 관전자는 만들지 않는다.
            foreach (var clientId in clientIds)
            {
                if (
                    NetworkManager.ConnectedClients[clientId].PlayerObject != null
                    || clientId == _spectatorClientId.Value
                )
                {
                    seats.Remove(clientId);
                }
            }

            return seats;
        }
    }
}
