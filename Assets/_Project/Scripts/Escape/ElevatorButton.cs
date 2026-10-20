using UnityEngine;

namespace FactoryEscape.Escape
{
    // 엘리베이터 층 버튼과 호출 버튼. 상호작용 시스템이 Press()를 부른다.
    public sealed class ElevatorButton : MonoBehaviour
    {
        [SerializeField]
        private ElevatorShaft _shaft;

        [SerializeField]
        private int _floor; // 0 = 1층. 호출 버튼은 버튼이 붙은 층

        public void Press()
        {
            _shaft.RequestFloor(_floor);
        }
    }
}
