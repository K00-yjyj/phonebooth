using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물 프리팹 루트(MonsterBrain과 같은 곳)에 붙여 그 괴물이 죽인 플레이어에게 보일 점프스케어를 고른다.
    // 없으면 PlayerDeathJumpscare의 0번(작업자 괴물)을 쓴다. 프로필은 플레이어 프리팹의 목록에도 들어 있어야 한다.
    public sealed class MonsterJumpscareSource : MonoBehaviour
    {
        [SerializeField]
        private MonsterJumpscareProfile _profile;

        public MonsterJumpscareProfile Profile => _profile;
    }
}
