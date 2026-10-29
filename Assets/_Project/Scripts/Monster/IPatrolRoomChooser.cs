using System;
using System.Collections.Generic;

namespace FactoryEscape.Monster
{
    // 다른 층으로 갈 때 환풍구를 쓸지. Rule은 지금 규칙(환풍구가 양쪽 층에 있으면 쓴다).
    public enum VentPreference
    {
        Rule,
        Walk,
        Vent,
    }

    // 순찰 결정 하나. 어느 방으로 갈지, 도착해서 얼마나 매복할지, 출발하며 목소리를 흉내 낼지, 환풍구를 쓸지.
    public struct PatrolChoice
    {
        public MonsterWaypoint Room;
        public float AmbushSeconds;
        public bool MimicVoice;
        public VentPreference Vent;
    }

    // 순찰할 다음 방을 규칙 대신 골라 주는 쪽(학습 에이전트). 괴물에 붙어 있을 때만 쓰인다.
    // 결정이 다음 프레임 이후에 올 수 있으므로 고른 결과는 콜백으로 돌려준다.
    public interface IPatrolRoomChooser
    {
        void Choose(IReadOnlyList<MonsterWaypoint> rooms, Action<PatrolChoice> chosen);
    }
}
