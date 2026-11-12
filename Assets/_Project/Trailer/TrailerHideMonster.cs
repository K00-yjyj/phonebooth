using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 컷이 켜지면 진짜 괴물(AI)을 치운다. 연출용 괴물(TrailerFigure)만 나오는 컷에 붙인다.
    // 진짜 괴물이 화면에 끼어들거나 내 캐릭터를 잡아 판이 끝나는 것을 막는다.
    public sealed class TrailerHideMonster : MonoBehaviour
    {
        private void OnEnable()
        {
            foreach (var monster in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                monster.gameObject.SetActive(false);
            }
        }
    }
}
