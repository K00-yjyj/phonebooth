using System;
using System.Collections.Generic;

namespace FactoryEscape.Monster
{
    // 순찰할 다음 방을 규칙 대신 골라 주는 쪽(학습 에이전트). 괴물에 붙어 있을 때만 쓰인다.
    // 결정이 다음 프레임 이후에 올 수 있으므로 고른 방은 콜백으로 돌려준다.
    public interface IPatrolRoomChooser
    {
        void Choose(IReadOnlyList<MonsterWaypoint> rooms, Action<MonsterWaypoint> chosen);
    }
}
