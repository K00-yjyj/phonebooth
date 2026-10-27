using FactoryEscape.Networking;
using Unity.Netcode;

namespace FactoryEscape.Escape
{
    // 결과가 확정된 순간의 이름·자리·상태를 서버가 함께 보낸다.
    public struct RoundPlayerResult : INetworkSerializable
    {
        public LobbyMember Member;
        public EscapeResultScreen.Outcome Outcome;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref Member);
            serializer.SerializeValue(ref Outcome);
        }
    }
}
