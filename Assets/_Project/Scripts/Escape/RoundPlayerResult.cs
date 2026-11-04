using FactoryEscape.Networking;
using Unity.Netcode;

namespace FactoryEscape.Escape
{
    // 결과가 확정된 순간의 이름·자리·상태를 서버가 함께 보낸다.
    public struct RoundPlayerResult : INetworkSerializable
    {
        public LobbyMember Member;
        public EscapeResultScreen.Outcome Outcome;

        // 개인 기록(사이트 전적용, S15P31E107-439). 서버만 아는 값이라 결과와 함께 보낸다.
        // MissionsDone은 장치를 조작해 끝낸 미션 수, SurvivalSeconds는 살아 있던 시간(부활 뒤도 더함),
        // Distance는 걸은 m, CallSeconds는 전화 통화 시간이다(RoundStats).
        public int MissionsDone;
        public int Hits;
        public int SurvivalSeconds;
        public int Distance;
        public int CallSeconds;

        // 결과 칭호용(RoundTitles, S15P31E107-442). 괴물에게 흉내 당한 횟수·추격당한 횟수, 통화 중 사망 여부.
        public int Mimicked;
        public int Chased;
        public bool DiedInCall;

        // 사이트 전적용(S15P31E107-462). 재세동기로 살아난 횟수, 다른 사람을 살린 횟수, 죽은 횟수.
        public int Revived;
        public int Revives;
        public int Deaths;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref Member);
            serializer.SerializeValue(ref Outcome);
            serializer.SerializeValue(ref MissionsDone);
            serializer.SerializeValue(ref Hits);
            serializer.SerializeValue(ref SurvivalSeconds);
            serializer.SerializeValue(ref Distance);
            serializer.SerializeValue(ref CallSeconds);
            serializer.SerializeValue(ref Mimicked);
            serializer.SerializeValue(ref Chased);
            serializer.SerializeValue(ref DiedInCall);
            serializer.SerializeValue(ref Revived);
            serializer.SerializeValue(ref Revives);
            serializer.SerializeValue(ref Deaths);
        }
    }
}
