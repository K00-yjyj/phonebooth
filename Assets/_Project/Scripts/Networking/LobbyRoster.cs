using System;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Networking
{
    public struct LobbyMember : INetworkSerializable, IEquatable<LobbyMember>
    {
        public ulong ClientId;
        public bool Signed;

        // 계약서 도장 칸 번호(0부터). 나간 사람 자리는 다음에 들어온 사람이 채운다.
        public int Seat;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Signed);
            serializer.SerializeValue(ref Seat);
        }

        public bool Equals(LobbyMember other)
        {
            return ClientId == other.ClientId && Signed == other.Signed && Seat == other.Seat;
        }
    }

    // 로비 참가자와 계약서 서명 상태. 접속 목록은 서버만 알기 때문에 서버가 갱신해 모두에게 동기화한다.
    public class LobbyRoster : NetworkBehaviour
    {
        // 로비 계약서의 도장 자리 수. 이보다 큰 자리 번호는 자동 서명된다.
        [SerializeField, Min(0)]
        private int _stampSlotCount = 4;

        // 기획서의 보통 난이도 수리 목표. 인덱스가 인원 수다.
        private static readonly int[] _repairTargets = { 0, 3, 4, 4, 5 };

        public NetworkList<LobbyMember> Members { get; private set; }

        // 모든 피어에서 발생한다. 스폰 직후와 참가자·서명이 바뀔 때 화면을 갱신하게 알린다.
        public event Action Changed;

        // 서버에서만 발생한다. 전원 서명한 상태에서 방장이 작업 시작을 누르면 알린다.
        public event Action WorkStartRequested;

        public int RepairTarget =>
            _repairTargets[Mathf.Clamp(Members.Count, 0, _repairTargets.Length - 1)];

        public bool AllSigned
        {
            get
            {
                if (Members.Count == 0)
                {
                    return false;
                }

                foreach (var member in Members)
                {
                    if (!member.Signed)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private void Awake()
        {
            Members = new NetworkList<LobbyMember>();
        }

        public override void OnNetworkSpawn()
        {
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
        }

        public override void OnNetworkDespawn()
        {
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

        [Rpc(SendTo.Server)]
        public void SetSignedRpc(bool signed, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            var index = IndexOf(clientId);
            if (index >= 0)
            {
                var member = Members[index];
                member.Signed = signed;
                Members[index] = member;
            }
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
            NetworkManager.SceneManager.LoadScene(
                NetworkSession.GameSceneName,
                UnityEngine.SceneManagement.LoadSceneMode.Single
            );
        }

        private void OnMembersChanged(NetworkListEvent<LobbyMember> change)
        {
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
                Members.Add(
                    new LobbyMember
                    {
                        ClientId = clientId,
                        Seat = seat,
                        Signed = seat >= _stampSlotCount,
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
