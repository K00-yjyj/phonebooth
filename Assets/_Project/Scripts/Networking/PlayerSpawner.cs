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

        // 게임 씬에서도 모든 화면이 같은 자리와 닉네임을 쓰도록 서버가 참가자 정보를 나눠 준다.
        private NetworkList<LobbyMember> _seats;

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

        // 스폰된 플레이어의 자리 번호(0부터). ESC 메뉴처럼 게임 씬에서 이름을 보여 줄 때 쓴다.
        public static bool TryGetSeat(ulong clientId, out int seat)
        {
            var found = TryGetMember(clientId, out var member);
            seat = member.Seat;
            return found;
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
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnPlayers;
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
            }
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
                player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
                _lobbyMembers.TryGetValue(clientId, out var member);
                member.ClientId = clientId;
                member.Seat = seat;
                _seats.Add(member);
            }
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

            // 이미 캐릭터가 있는 사람은 다시 만들지 않는다.
            foreach (var clientId in clientIds)
            {
                if (NetworkManager.ConnectedClients[clientId].PlayerObject != null)
                {
                    seats.Remove(clientId);
                }
            }

            return seats;
        }
    }
}
