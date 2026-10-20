using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // 방 프리팹이 제공하는 환풍구 후보 지점. 로컬 +Z가 방 안쪽이다.
    [DisallowMultipleComponent]
    public sealed class VentPlacementPoint : MonoBehaviour
    {
        private const float FloorTolerance = 0.15f;

        // NavMesh는 Agent Radius만큼 벽에서 물러나 생기므로, 이 거리 안에 NavMesh가 없으면 후보에서 뺀다.
        private const float NavSampleRadius = 0.3f;

        [SerializeField]
        private string _stableId;

        [SerializeField]
        private int _floorIndex;

        [SerializeField]
        private Vector3 _clearanceCenter = new Vector3(0f, 1f, 0.75f);

        [SerializeField]
        private Vector3 _clearanceSize = new Vector3(1f, 2f, 1.5f);

        // 괴물이 환풍구 앞에 서는 거리. Agent Radius(0.5)보다 넉넉해야 NavMesh 위에 올라간다.
        [SerializeField]
        private float _navAccessDistance = 1f;

        [SerializeField]
        private float _groundProbeDistance = 1.5f;

        public string StableId => _stableId;
        public int FloorIndex => _floorIndex;
        public Vector3 Position => transform.position;
        public Quaternion Rotation => transform.rotation;
        public float NavAccessDistance => _navAccessDistance;

        public Vector3 NavAccessPosition =>
            transform.TransformPoint(new Vector3(0f, 0f, _navAccessDistance));

        public void Setup(string stableId, int floorIndex)
        {
            _stableId = stableId;
            _floorIndex = floorIndex;
        }

        // 기하 검사만 한다. NavMesh가 아직 없는 에디터 빌드 시점에도 쓸 수 있어야 하기 때문이다.
        public bool IsValid(out string reason)
        {
            Vector3 center = transform.TransformPoint(_clearanceCenter);
            Vector3 halfExtents = Vector3.Scale(_clearanceSize * 0.5f, Abs(transform.lossyScale));
            Collider[] overlaps = Physics.OverlapBox(
                center,
                halfExtents,
                transform.rotation,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );

            foreach (Collider obstacle in overlaps)
            {
                if (obstacle == null || obstacle.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (obstacle.bounds.max.y <= transform.position.y + FloorTolerance)
                {
                    continue;
                }

                reason = $"진입 공간이 {obstacle.name}과 겹칩니다.";
                return false;
            }

            Vector3 probeOrigin = NavAccessPosition + Vector3.up * 0.5f;
            if (
                !Physics.Raycast(
                    probeOrigin,
                    Vector3.down,
                    out _,
                    _groundProbeDistance,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                reason = $"환풍구 앞 {_navAccessDistance:0.##}m 지점에서 바닥을 찾지 못했습니다.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        // NavMesh가 구워진 뒤에만 의미가 있다. 괴물이 설 자리를 NavMesh 위 좌표로 되돌린다.
        public bool TryGetNavAccess(out Vector3 position, out string reason)
        {
            Vector3 desired = NavAccessPosition;
            if (
                !NavMesh.SamplePosition(
                    desired,
                    out NavMeshHit hit,
                    NavSampleRadius,
                    NavMesh.AllAreas
                )
            )
            {
                position = desired;
                reason =
                    $"환풍구 앞 {_navAccessDistance:0.##}m 지점이 NavMesh 밖입니다"
                    + $"(허용 {NavSampleRadius:0.##}m).";
                return false;
            }

            position = hit.position;
            reason = string.Empty;
            return true;
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, NavAccessPosition);
            Gizmos.DrawSphere(NavAccessPosition, 0.1f);

            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(
                transform.TransformPoint(_clearanceCenter),
                transform.rotation,
                transform.lossyScale
            );
            Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.3f);
            Gizmos.DrawCube(Vector3.zero, _clearanceSize);
            Gizmos.DrawWireCube(Vector3.zero, _clearanceSize);
            Gizmos.matrix = previous;
        }
    }
}
