using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Vents
{
    // 벽면 환풍구. 루트는 벽에 붙는 시각 위치이고, 괴물이 실제로 서는 자리는 앞쪽 NavAccess 자식이다.
    // MonsterBrain은 MonsterVent.transform.position으로 걸어와 같은 자리로 Warp하므로,
    // MonsterVent를 벽면 루트에 붙이면 Agent Radius만큼 안쪽인 NavMesh 밖으로 나가 경로가 끊긴다.
    [DisallowMultipleComponent]
    public sealed class VentModule : MonoBehaviour
    {
        [SerializeField]
        private string _ventId;

        [SerializeField]
        private int _floorIndex;

        // 괴물 AI(봉민님)의 환풍구 노드. EntryPoint와 같은 오브젝트여야 한다.
        [SerializeField]
        private MonsterVent _monsterVent;

        [SerializeField]
        private Transform _entryPoint;

        [SerializeField]
        private Transform _exitPoint;

        [SerializeField]
        private Transform _facingDirection;

        [SerializeField]
        private Transform _clearanceCheck;

        [SerializeField]
        private Vector3 _clearanceSize = new Vector3(1f, 2f, 1.5f);

        [SerializeField]
        private BoxCollider _collisionArea;

        [SerializeField]
        private VentModule _connectedVent;

        public string VentId => _ventId;
        public int FloorIndex => _floorIndex;
        public MonsterVent MonsterVent => _monsterVent;
        public Transform EntryPoint => _entryPoint;
        public Transform ExitPoint => _exitPoint;
        public Transform FacingDirection => _facingDirection;
        public Transform ClearanceCheck => _clearanceCheck;
        public Vector3 ClearanceSize => _clearanceSize;
        public BoxCollider CollisionArea => _collisionArea;
        public VentModule ConnectedVent => _connectedVent;

        // 괴물이 걸어와 사라지고 다시 나타나는 지점. NavMesh 위에 있어야 한다.
        public Vector3 MonsterAccessPosition => _monsterVent.Position;

        public void Setup(
            MonsterVent monsterVent,
            Transform entryPoint,
            Transform exitPoint,
            Transform facingDirection,
            Transform clearanceCheck,
            BoxCollider collisionArea
        )
        {
            _monsterVent = monsterVent;
            _entryPoint = entryPoint;
            _exitPoint = exitPoint;
            _facingDirection = facingDirection;
            _clearanceCheck = clearanceCheck;
            _collisionArea = collisionArea;
        }

        public void Configure(string ventId, int floorIndex)
        {
            _ventId = ventId;
            _floorIndex = floorIndex;
        }

        public void SetConnectedVent(VentModule connectedVent)
        {
            _connectedVent = connectedVent;
        }

        public bool HasRequiredReferences(out string reason)
        {
            if (_entryPoint == null || _exitPoint == null || _facingDirection == null)
            {
                reason = "진입·출구·방향 Transform 중 하나가 없습니다.";
                return false;
            }

            if (_clearanceCheck == null || _collisionArea == null)
            {
                reason = "진입 공간 또는 충돌 영역이 설정되지 않았습니다.";
                return false;
            }

            if (_monsterVent == null)
            {
                reason = "MonsterVent가 연결되지 않았습니다.";
                return false;
            }

            // 어긋나면 괴물이 벽면 좌표로 Warp해 NavMesh를 벗어난다. 이 조합이 기존 오류의 원인이었다.
            if (_monsterVent.transform != _entryPoint)
            {
                reason = "MonsterVent가 EntryPoint와 다른 오브젝트에 붙어 있습니다.";
                return false;
            }

            if (_clearanceSize.z < 1f)
            {
                reason = "환풍구 전면 진입 공간은 최소 1m여야 합니다.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        // 입구 지점과 층간 연결을 씬 뷰에서 바로 확인한다.
        private void OnDrawGizmos()
        {
            if (_entryPoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(_entryPoint.position, 0.12f);
                Gizmos.DrawLine(transform.position, _entryPoint.position);
            }

            if (_exitPoint != null && _exitPoint != _entryPoint)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(_exitPoint.position, 0.12f);
            }

            if (_connectedVent != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(transform.position, _connectedVent.transform.position);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (_facingDirection != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(
                    _facingDirection.position,
                    _facingDirection.position + _facingDirection.forward
                );
            }

            if (_clearanceCheck != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.35f);
                Matrix4x4 previous = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(
                    _clearanceCheck.position,
                    _clearanceCheck.rotation,
                    Vector3.one
                );
                Gizmos.DrawCube(Vector3.zero, _clearanceSize);
                Gizmos.DrawWireCube(Vector3.zero, _clearanceSize);
                Gizmos.matrix = previous;
            }
        }
    }
}
