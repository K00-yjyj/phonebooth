using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Escape
{
    // 엘리베이터 미닫이 문. 문짝 두 개를 좌우로 밀어 열고 닫는다.
    // 프리팹은 열린 상태로 저장한다. 닫힌 위치는 열린 위치에서 _slideDistance만큼 가운데로 모인 곳이다.
    public sealed class ElevatorDoor : MonoBehaviour
    {
        [SerializeField]
        private Transform _leftPanel;

        [SerializeField]
        private Transform _rightPanel;

        [SerializeField]
        private float _slideDistance = 1.05f;

        [SerializeField]
        private float _speed = 1f;

        [SerializeField]
        private ElevatorAudio _audio;

        private Vector3 _leftOpenPosition;
        private Vector3 _rightOpenPosition;
        private float _openAmount = 1f; // 1 = 완전히 열림, 0 = 완전히 닫힘
        private float _targetAmount = 1f;

        public bool IsOpen => _openAmount >= 1f;
        public bool IsClosed => _openAmount <= 0f;

        // 칸의 운행 소리도 문과 같은 자리에서 낸다. 없으면 null.
        public ElevatorAudio Audio => _audio;

        private void Awake()
        {
            _leftOpenPosition = _leftPanel.localPosition;
            _rightOpenPosition = _rightPanel.localPosition;
        }

        private void Update()
        {
            if (_openAmount == _targetAmount)
            {
                return;
            }

            _openAmount = Mathf.MoveTowards(
                _openAmount,
                _targetAmount,
                _speed / _slideDistance * Time.deltaTime
            );
            float shift = (1f - _openAmount) * _slideDistance;
            _leftPanel.localPosition = _leftOpenPosition + Vector3.right * shift;
            _rightPanel.localPosition = _rightOpenPosition + Vector3.left * shift;
        }

        // 닫히는 도중에 부르면 그 자리에서 다시 열린다.
        [ContextMenu("Open")]
        public void Open()
        {
            if (_targetAmount != 1f && _audio != null)
            {
                _audio.PlayDoorOpen();
            }

            _targetAmount = 1f;
        }

        [ContextMenu("Close")]
        public void Close()
        {
            if (_targetAmount != 0f && _audio != null)
            {
                _audio.PlayDoorClose();
            }

            _targetAmount = 0f;
        }

        // 칸이 없는 층의 문처럼 처음부터 닫혀 있어야 할 때 쓴다.
        public void CloseImmediately()
        {
            _targetAmount = 0f;
            _openAmount = 0f;
            _leftPanel.localPosition = _leftOpenPosition + Vector3.right * _slideDistance;
            _rightPanel.localPosition = _rightOpenPosition + Vector3.left * _slideDistance;
        }
    }
}
