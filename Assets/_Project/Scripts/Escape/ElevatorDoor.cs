using FactoryEscape.Audio;
using UnityEngine;
using UnityEngine.AI;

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

        // NavMesh는 맵 생성 때 문이 열린 프리팹 상태로 구워진다. 괴물은 문짝 충돌체가 아니라 NavMesh만 따라가므로
        // 문이 완전히 열려 있지 않으면 문간을 NavMesh에서 잘라 낸다.
        private NavMeshObstacle _doorwayBlock;

        public bool IsOpen => _openAmount >= 1f;
        public bool IsClosed => _openAmount <= 0f;

        // 칸의 운행 소리도 문과 같은 자리에서 낸다. 없으면 null.
        public ElevatorAudio Audio => _audio;

        private void Awake()
        {
            _leftOpenPosition = _leftPanel.localPosition;
            _rightOpenPosition = _rightPanel.localPosition;

            // 문짝은 이 오브젝트의 자식이다. 닫힌 두 문짝을 합친 자리를 막는다.
            var leftClosed = _leftOpenPosition + Vector3.right * _slideDistance;
            var rightClosed = _rightOpenPosition + Vector3.left * _slideDistance;
            var panelSize = _leftPanel.localScale;
            _doorwayBlock = gameObject.AddComponent<NavMeshObstacle>();
            _doorwayBlock.shape = NavMeshObstacleShape.Box;
            _doorwayBlock.center = (leftClosed + rightClosed) * 0.5f;
            _doorwayBlock.size = new Vector3(
                Mathf.Abs(rightClosed.x - leftClosed.x) + panelSize.x,
                panelSize.y,
                panelSize.z
            );
            _doorwayBlock.carving = true;
            _doorwayBlock.enabled = !IsOpen;
        }

        private void Update()
        {
            _doorwayBlock.enabled = !IsOpen;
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
