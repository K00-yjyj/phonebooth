using TMPro;
using UnityEngine;

namespace FactoryEscape.Escape
{
    // 문 위와 칸 안 버튼판의 층 표시등. 칸이 지나가는 층을 따라 숫자가 바뀌고, 가끔 깜빡인다.
    public sealed class ElevatorFloorIndicator : MonoBehaviour
    {
        [SerializeField]
        private ElevatorShaft _shaft;

        [SerializeField]
        private TMP_Text _text;

        [SerializeField]
        private float _flickerChancePerSecond = 0.15f;

        [SerializeField]
        private float _flickerSeconds = 0.12f;

        private int _shownFloor = -1;
        private float _flickerUntil;

        private void Update()
        {
            int floor = _shaft.DisplayedFloor;
            if (floor != _shownFloor)
            {
                _shownFloor = floor;
                _text.text = (floor + 1).ToString();
            }

            // 화면 연출만 하므로 피어마다 달라도 된다.
            if (Random.value < _flickerChancePerSecond * Time.deltaTime)
            {
                _flickerUntil = Time.time + _flickerSeconds;
            }

            _text.enabled = Time.time >= _flickerUntil;
        }
    }
}
