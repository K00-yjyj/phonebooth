using System;
using System.Collections.Generic;
using FactoryEscape.Networking;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    public enum LobbyChatKind : byte
    {
        Message,
        Joined,
        Left,
    }

    public struct LobbyChatMessage : INetworkSerializable, IEquatable<LobbyChatMessage>
    {
        public LobbyMember Member;
        public FixedString512Bytes Text;
        public LobbyChatKind Kind;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref Member);
            serializer.SerializeValue(ref Text);
            serializer.SerializeValue(ref Kind);
        }

        public bool Equals(LobbyChatMessage other)
        {
            return Member.Equals(other.Member) && Text.Equals(other.Text) && Kind == other.Kind;
        }
    }

    // 명단과 게임 시작 판정은 LobbyRoster가 유지하고, 채팅 이력만 서버에서 동기화한다.
    [RequireComponent(typeof(LobbyRoster))]
    public sealed class LobbyChat : NetworkBehaviour
    {
        public const int CharacterLimit = 120;
        public const int HistoryLimit = 50;
        private const double SendInterval = .5;

        private readonly Dictionary<ulong, double> _lastSent = new();
        private NetworkList<LobbyChatMessage> _messages;
        private LobbyRoster _roster;
        private double _nextSendTime;

        public NetworkList<LobbyChatMessage> Messages => _messages;
        public event Action Changed;

        private void Awake()
        {
            _messages = new NetworkList<LobbyChatMessage>();
            _roster = GetComponent<LobbyRoster>();
        }

        public override void OnNetworkSpawn()
        {
            _messages.OnListChanged += OnMessagesChanged;
            if (IsServer)
            {
                foreach (var member in _roster.Members)
                {
                    Append(member, LobbyChatKind.Joined);
                }
                _roster.Members.OnListChanged += OnMembersChanged;
            }
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _messages.OnListChanged -= OnMessagesChanged;
            if (IsServer)
            {
                _roster.Members.OnListChanged -= OnMembersChanged;
            }
            _lastSent.Clear();
            Changed?.Invoke();
        }

        public static bool IsValidMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || message.Length > CharacterLimit)
            {
                return false;
            }
            foreach (var character in message)
            {
                if (char.IsControl(character))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Send(string message)
        {
            var value = message.Trim();
            if (!IsSpawned || Time.unscaledTimeAsDouble < _nextSendTime || !IsValidMessage(value))
            {
                return false;
            }
            _nextSendTime = Time.unscaledTimeAsDouble + SendInterval;
            SendMessageRpc(new FixedString512Bytes(value));
            return true;
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SendMessageRpc(FixedString512Bytes message, RpcParams rpcParams = default)
        {
            var value = message.ToString().Trim();
            var sender = rpcParams.Receive.SenderClientId;
            if (
                !IsValidMessage(value)
                || (
                    _lastSent.TryGetValue(sender, out var last)
                    && Time.unscaledTimeAsDouble - last < SendInterval
                )
            )
            {
                return;
            }
            foreach (var member in _roster.Members)
            {
                if (member.ClientId != sender)
                {
                    continue;
                }
                _lastSent[sender] = Time.unscaledTimeAsDouble;
                Append(member, LobbyChatKind.Message, new FixedString512Bytes(value));
                return;
            }
        }

        private void OnMembersChanged(NetworkListEvent<LobbyMember> change)
        {
            if (change.Type == NetworkListEvent<LobbyMember>.EventType.Add)
            {
                Append(change.Value, LobbyChatKind.Joined);
            }
            else if (change.Type == NetworkListEvent<LobbyMember>.EventType.RemoveAt)
            {
                _lastSent.Remove(change.Value.ClientId);
                Append(change.Value, LobbyChatKind.Left);
            }
            else if (
                change.Type == NetworkListEvent<LobbyMember>.EventType.Value
                && !change.Value.Nickname.Equals(change.PreviousValue.Nickname)
            )
            {
                // 입장 직후 도착한 계정 이름과 게스트 이름 변경을 기존 이력에도 반영한다.
                for (var i = 0; i < _messages.Count; i++)
                {
                    var message = _messages[i];
                    if (message.Member.ClientId != change.Value.ClientId)
                    {
                        continue;
                    }
                    message.Member.Nickname = change.Value.Nickname;
                    _messages[i] = message;
                }
            }
        }

        private void Append(
            LobbyMember member,
            LobbyChatKind kind,
            FixedString512Bytes text = default
        )
        {
            if (_messages.Count == HistoryLimit)
            {
                _messages.RemoveAt(0);
            }
            _messages.Add(
                new LobbyChatMessage
                {
                    Member = member,
                    Kind = kind,
                    Text = text,
                }
            );
        }

        private void OnMessagesChanged(NetworkListEvent<LobbyChatMessage> change)
        {
            Changed?.Invoke();
        }
    }
}
