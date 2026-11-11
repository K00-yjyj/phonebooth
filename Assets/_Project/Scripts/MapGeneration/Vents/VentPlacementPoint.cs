using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // 방 프리팹이 제공하는 환풍구 후보 지점. 로컬 +Z가 방 안쪽이다.
    [DisallowMultipleComponent]
    public sealed class VentPlacementPoint : MonoBehaviour
    {
        private const float FloorTolerance = 0.15f;

        // 맵 층 높이(TempMapGenerator.FloorHeight와 같다). 방이 차지하는 층을 셀 때 쓴다.
        private const float FloorHeight = 9f;

        // 방 범위 위아래 끝의 얇은 바닥판·천장판이 옆 층으로 넘어가 세어지지 않게 빼는 여유.
        private const float LevelEdgeMargin = 0.5f;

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

        // 진입 공간·바닥 검사에서 장애물로 인정할 범위. 보통 생성된 맵 루트(GeneratedMap)다.
        // 플레이어·괴물처럼 런타임에 스폰되는 것은 맵 밖에 있어 자동으로 빠진다.
        // 피어마다 스폰 시점이 달라도 같은 후보가 나오게 하려면 이 제한이 필요하다.
        // null 이면 씬 전체를 본다(맵 없이 쓰는 단독 테스트 씬용).
        [SerializeField]
        private Transform _obstacleRoot;

        // 이 자리를 막고 있는 벽. 봉인 철문이면 환풍구를 붙인 뒤 민짜 벽으로 바꾼다.
        // 옆 방이 민짜 벽을 대주는 자리는 애초에 그 벽이 살아남아 바꿀 필요가 없다.
        [SerializeField]
        private Transform _doorWall;

        public Transform DoorWall => _doorWall;

        public string StableId => _stableId;
        public int FloorIndex => _floorIndex;
        public Vector3 Position => transform.position;
        public Quaternion Rotation => transform.rotation;
        public float NavAccessDistance => _navAccessDistance;

        public Vector3 NavAccessPosition =>
            transform.TransformPoint(new Vector3(0f, 0f, _navAccessDistance));

        public void Setup(
            string stableId,
            int floorIndex,
            Transform obstacleRoot,
            Transform doorWall
        )
        {
            _obstacleRoot = obstacleRoot;
            _stableId = stableId;
            _floorIndex = floorIndex;
            _doorWall = doorWall;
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

                // 봉인 철문은 방 안쪽으로 튀어나와 있지만, 환풍구를 붙이면 민짜 벽으로 바뀐다.
                // 곧 사라질 자기 자리 벽까지 세면 닫힌 문 후보의 절반가량이 떨어진다.
                if (_doorWall != null && obstacle.transform.IsChildOf(_doorWall))
                {
                    continue;
                }

                // 맵에 속한 구조물만 장애물로 센다. 벽·배관·상자는 모두 맵 아래라 그대로 걸린다.
                if (!BelongsToMap(obstacle.transform))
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
            if (!HasMapGroundBelow(probeOrigin))
            {
                reason = $"환풍구 앞 {_navAccessDistance:0.##}m 지점에서 바닥을 찾지 못했습니다.";
                return false;
            }

            // 바닥이 있어도 아래층 방의 천장 윗면(지붕)이면 방 밖이다(S15P31E107-556).
            if (!IsOnRoomFloor(probeOrigin, _obstacleRoot, _groundProbeDistance))
            {
                reason =
                    $"환풍구 앞 {_navAccessDistance:0.##}m 지점이 방 바닥이 아니라 아래층 방 지붕입니다.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        // 위층 바닥과 아래층 천장이 같은 높이(층 높이 9 m)라, 위층에 방이 없는 칸은 아래층 방의 천장 윗면이
        // 위층 바닥처럼 드러난다. 바닥·NavMesh 검사로는 방 안과 구별되지 않는다.
        // 그래서 밟은 면이 속한 방(맵 바로 아래 자식)이 그 높이의 층까지 차지하는지 본다. 지붕은 아래층에만
        // 있는 방의 것이라 떨어지고, 계단실처럼 여러 층에 걸친 방의 층참은 통과한다.
        // 천장 높이(4~9 m)는 방마다 달라 위를 재는 방식으로는 가릴 수 없다. 괴물 위치 진단도 같은 기준을 쓴다.
        // 맵 루트가 없으면(맵 없는 단독 테스트 씬) 검사하지 않는다.
        public static bool IsOnRoomFloor(Vector3 origin, Transform mapRoot, float probeDistance)
        {
            if (mapRoot == null)
            {
                return true;
            }

            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                Vector3.down,
                probeDistance,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );
            RaycastHit ground = default;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(mapRoot) && (!found || hit.distance < ground.distance))
                {
                    ground = hit;
                    found = true;
                }
            }

            if (!found)
            {
                return false;
            }

            Transform room = ground.transform;
            while (room.parent != null && room.parent != mapRoot)
            {
                room = room.parent;
            }

            if (room.parent != mapRoot || !TryGetColliderBounds(room, out Bounds bounds))
            {
                return true;
            }

            int level = LevelOf(ground.point.y + LevelEdgeMargin, mapRoot);
            return LevelOf(bounds.min.y + LevelEdgeMargin, mapRoot) <= level
                && level <= LevelOf(bounds.max.y - LevelEdgeMargin, mapRoot);
        }

        private static int LevelOf(float y, Transform mapRoot)
        {
            return Mathf.FloorToInt((y - mapRoot.position.y) / FloorHeight);
        }

        private static bool TryGetColliderBounds(Transform room, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Collider collider in room.GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger)
                {
                    continue;
                }

                if (any)
                {
                    bounds.Encapsulate(collider.bounds);
                }
                else
                {
                    bounds = collider.bounds;
                    any = true;
                }
            }

            return any;
        }

        private bool BelongsToMap(Transform candidate)
        {
            return _obstacleRoot == null || candidate.IsChildOf(_obstacleRoot);
        }

        // 바닥 검사도 맵 소속만 본다. 플레이어가 그 자리에 서 있으면
        // 플레이어를 바닥으로 착각해 통과시킬 수 있기 때문이다.
        // 가장 가까운 것 하나만 보면 앞을 가린 물체에 가려지므로 전부 훑는다.
        private bool HasMapGroundBelow(Vector3 origin)
        {
            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                Vector3.down,
                _groundProbeDistance,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore
            );
            foreach (RaycastHit hit in hits)
            {
                if (BelongsToMap(hit.transform))
                {
                    return true;
                }
            }

            return false;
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
