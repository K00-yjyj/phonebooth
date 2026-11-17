using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Networking
{
    public struct LobbyMember : INetworkSerializable, IEquatable<LobbyMember>
    {
        public ulong ClientId;
        public bool Signed;
        public FixedString64Bytes Nickname;

        // 계약서 도장 칸 번호(0부터). 나간 사람 자리는 다음에 들어온 사람이 채운다.
        // 외부 관전자는 도장 칸이 없어 SpectatorSlot.NoSeat다.
        public int Seat;

        // 외부 관전자(S15P31E107-617). 캐릭터 없이 보기만 하며 작업자 인원·서명·시작 조건에서 빠진다.
        public bool Spectator;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Signed);
            serializer.SerializeValue(ref Seat);
            serializer.SerializeValue(ref Nickname);
            serializer.SerializeValue(ref Spectator);
        }

        public bool Equals(LobbyMember other)
        {
            return ClientId == other.ClientId
                && Signed == other.Signed
                && Seat == other.Seat
                && Nickname.Equals(other.Nickname)
                && Spectator == other.Spectator;
        }
    }

    // 로비 참가자와 계약서 서명 상태. 접속 목록은 서버만 알기 때문에 서버가 갱신해 모두에게 동기화한다.
    public class LobbyRoster : NetworkBehaviour
    {
        public const int MaxNicknameLength = 16;

        // 로비 계약서의 도장 자리 수. 이보다 큰 자리 번호는 자동 서명된다.
        [SerializeField, Min(0)]
        private int _stampSlotCount = 4;

        // 계약서에 적는 수리 목표. 스테이지별 값은 이 에셋에서 조정한다.
        [SerializeField]
        private FactoryEscape.Missions.MissionSettings _missionSettings;

        public NetworkList<LobbyMember> Members { get; private set; }

        // 모든 피어에서 발생한다. 스폰 직후와 참가자·서명이 바뀔 때 화면을 갱신하게 알린다.
        public event Action Changed;

        // 서버에서만 발생한다. 전원 서명한 상태에서 방장이 작업 시작을 누르면 알린다.
        public event Action WorkStartRequested;

        public int RepairTarget => _missionSettings.PlannedEscapeTarget;

        // 지금 열린 로비 명단. 관전 자리 조회(SpectatorSlot)가 쓴다.
        internal static LobbyRoster Current { get; private set; }

        // 관전자는 서명하지 않으므로 작업자만 본다. 관전자만 남은 방은 시작할 수 없다.
        public bool AllSigned
        {
            get
            {
                if (WorkerCount == 0)
                {
                    return false;
                }

                foreach (var member in Members)
                {
                    if (!member.Spectator && !member.Signed)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public int WorkerCount
        {
            get
            {
                var count = 0;
                foreach (var member in Members)
                {
                    if (!member.Spectator)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool HasSpectator
        {
            get
            {
                foreach (var member in Members)
                {
                    if (member.Spectator)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private void Awake()
        {
            Members = new NetworkList<LobbyMember>();
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            Members.OnListChanged += OnMembersChanged;
            Changed?.Invoke();
            if (!IsServer)
            {
                return;
            }

            foreach (var clientId in NetworkManager.ConnectedClientsIds)
            {
                AddClient(clientId);
            }

            NetworkManager.OnClientConnectedCallback += AddClient;
            NetworkManager.OnClientDisconnectCallback += RemoveClient;
            WorkStartRequested += LoadGameScene;
            // 게임에서 돌아온 로비는 다시 새 참가자를 받는다.
            NetworkSession.SetLocked(false);
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }

            Members.OnListChanged -= OnMembersChanged;
            if (!IsServer)
            {
                return;
            }

            NetworkManager.OnClientConnectedCallback -= AddClient;
            NetworkManager.OnClientDisconnectCallback -= RemoveClient;
            WorkStartRequested -= LoadGameScene;
        }

        public bool IsSigned(ulong clientId)
        {
            var index = IndexOf(clientId);
            return index >= 0 && Members[index].Signed;
        }

        public static bool IsValidNickname(string nickname)
        {
            if (string.IsNullOrWhiteSpace(nickname) || nickname.Length > MaxNicknameLength)
            {
                return false;
            }

            foreach (var character in nickname)
            {
                if (char.IsControl(character) || character == '<' || character == '>')
                {
                    return false;
                }
            }

            return true;
        }

        [Rpc(SendTo.Server)]
        public void SetNicknameRpc(FixedString64Bytes nickname, RpcParams rpcParams = default)
        {
            var value = nickname.ToString().Trim();
            var index = IndexOf(rpcParams.Receive.SenderClientId);
            if (index < 0 || !IsValidNickname(value))
            {
                return;
            }

            var member = Members[index];
            member.Nickname = new FixedString64Bytes(value);
            Members[index] = member;
        }

        [Rpc(SendTo.Server)]
        public void SetSignedRpc(bool signed, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            var index = IndexOf(clientId);
            if (index >= 0 && !Members[index].Spectator)
            {
                var member = Members[index];
                member.Signed = signed;
                Members[index] = member;
            }
        }

        // 로비에서만 역할을 바꾼다. 관전 자리는 하나, 작업자 자리는 MaxPlayers까지다.
        // 방장은 게임을 시작·진행하는 서버라서 관전자가 될 수 없다.
        [Rpc(SendTo.Server)]
        public void SetSpectatorRpc(bool spectator, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            var index = IndexOf(clientId);
            if (index < 0 || Members[index].Spectator == spectator)
            {
                return;
            }

            var member = Members[index];
            if (spectator)
            {
                if (clientId == NetworkManager.ServerClientId || HasSpectator)
                {
                    return;
                }

                member.Spectator = true;
                member.Seat = SpectatorSlot.NoSeat;
                member.Signed = false;
            }
            else
            {
                if (WorkerCount >= NetworkSession.MaxPlayers)
                {
                    return;
                }

                member.Spectator = false;
                member.Seat = FirstFreeSeat();
                member.Signed = member.Seat >= _stampSlotCount;
            }

            Members[index] = member;
        }

        [Rpc(SendTo.Server)]
        public void StartWorkRpc(RpcParams rpcParams = default)
        {
            // 버튼은 방장에게만 보이지만 요청은 누구나 보낼 수 있어서 서버가 다시 확인한다.
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || !AllSigned)
            {
                return;
            }

            WorkStartRequested?.Invoke();
        }

        // 엘리베이터 대기·문 열림 흐름(S15P31E107-109)이 생기기 전까지는 바로 게임 씬으로 넘어간다.
        private void LoadGameScene()
        {
            PlayerSpawner.RememberSeats(Members);
            // 게임 중에는 방 목록·참가 코드로 난입하지 못하게 세션을 잠근다.
            NetworkSession.SetLocked(true);
            NetworkManager.SceneManager.LoadScene(
                NetworkSession.GameSceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Single
            );
        }

        private void OnMembersChanged(NetworkListEvent<LobbyMember> change)
        {
            // 방 목록이 "관전자 n/1"을 보여 주도록 방장이 세션 속성으로 알린다.
            if (IsServer)
            {
                NetworkSession.SetSpectatorCount(HasSpectator ? 1 : 0);
            }

            Changed?.Invoke();
        }

        private int IndexOf(ulong clientId)
        {
            for (var i = 0; i < Members.Count; i++)
            {
                if (Members[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void AddClient(ulong clientId)
        {
            if (IndexOf(clientId) < 0)
            {
                // 계약서 도장 자리를 넘는 자리는 서명할 UI가 없어 자동으로 서명한 것으로 둔다.
                var seat = FirstFreeSeat();
                var nickname = default(FixedString64Bytes);
                var remembered = PlayerSpawner.TryGetRememberedMember(clientId, out var previous);
                if (remembered)
                {
                    nickname = previous.Nickname;
                    if (!IsSeatTaken(previous.Seat))
                    {
                        seat = previous.Seat;
                    }
                }

                // 새로 들어온 사람은 방 목록에서 고르고 서버가 승인한 역할(SpectatorAdmission)로, 게임에서 돌아온 사람은 원래 역할로 받는다.
                // 승인 단계에서 정원을 이미 확인했지만, 명단에 넣는 순간에도 넘치면 자동으로 다른 역할로 바꾸지 않고 내보낸다.
                var spectator = SpectatorAdmission.TryTake(clientId, out var requested)
                    ? requested == SpectatorAdmission.JoinRole.Spectator
                    : remembered && previous.Spectator;
                spectator &= clientId != NetworkManager.ServerClientId;
                bool full = spectator ? HasSpectator : WorkerCount >= NetworkSession.MaxPlayers;
                if (full)
                {
                    Debug.LogWarning(
                        $"[LobbyRoster] {(spectator ? "관전" : "작업자")} 자리가 차 {clientId}번 클라이언트를 내보냅니다."
                    );
                    NetworkManager.DisconnectClient(
                        clientId,
                        spectator
                            ? SpectatorAdmission.RejectSpectatorFull
                            : SpectatorAdmission.RejectPlayersFull
                    );
                    return;
                }

                if (spectator)
                {
                    seat = SpectatorSlot.NoSeat;
                }
                else if (seat == SpectatorSlot.NoSeat)
                {
                    seat = FirstFreeSeat();
                }

                // 방장 자신은 명단에 넣을 때 바로 닉네임을 넣는다. 1.0.7 빌드에서 방을 만들면 로비 화면이 보내는
                // SetNicknameRpc가 반영되지 않아 준비 버튼으로 명단이 바뀔 때까지 "플레이어 1"로 보였다(에디터에서는 재현 안 됨).
                // 화면이 열리는 순서·RPC 시점에 기대지 않으려는 것이다. 참가자는 기존처럼 로비 화면이 보낸다.
                if (
                    clientId == NetworkManager.LocalClientId
                    && IsValidNickname(PlayerAccount.Nickname)
                )
                {
                    nickname = new FixedString64Bytes(PlayerAccount.Nickname);
                }

                Members.Add(
                    new LobbyMember
                    {
                        ClientId = clientId,
                        Seat = seat,
                        Nickname = nickname,
                        Signed = !spectator && seat >= _stampSlotCount,
                        Spectator = spectator,
                    }
                );
            }
        }

        private int FirstFreeSeat()
        {
            var seat = 0;
            while (IsSeatTaken(seat))
            {
                seat++;
            }

            return seat;
        }

        private bool IsSeatTaken(int seat)
        {
            foreach (var member in Members)
            {
                if (member.Seat == seat)
                {
                    return true;
                }
            }

            return false;
        }

        private void RemoveClient(ulong clientId)
        {
            var index = IndexOf(clientId);
            if (index >= 0)
            {
                Members.RemoveAt(index);
            }
        }
    }
}
