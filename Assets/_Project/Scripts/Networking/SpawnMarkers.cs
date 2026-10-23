using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 맵 생성기가 GeneratedMap/SpawnMarkers 아래에 둔 자리 표시(이름이 종류)를 읽어 서버 스폰 위치를 정하고, 스폰한 뒤 표시를 숨긴다.
    public static class SpawnMarkers
    {
        private const string RootName = "SpawnMarkers";

        // 표시 도형은 바닥보다 떠 있으므로 아래로 쏴서 바닥을 찾는다.
        private const float GroundSearchDistance = 4f;

        // 자리는 벽 앞이다. 이 거리 안의 가장 가까운 벽을 등지게 한다.
        private const float WallSearchDistance = 3f;
        private const float WallCheckHeight = 1f;

        private static readonly Vector3[] _directions =
        {
            Vector3.forward,
            Vector3.back,
            Vector3.left,
            Vector3.right,
        };

        public static Transform Root
        {
            get
            {
                var root = GameObject.Find(RootName);
                return root != null ? root.transform : null;
            }
        }

        public static IEnumerable<Transform> Find(string kind)
        {
            var root = Root;
            if (root == null)
            {
                yield break;
            }

            foreach (Transform marker in root)
            {
                if (marker.name == kind)
                {
                    yield return marker;
                }
            }
        }

        public static Vector3 Ground(Vector3 markerPosition)
        {
            return Physics.Raycast(
                markerPosition,
                Vector3.down,
                out var ground,
                GroundSearchDistance,
                ~0,
                QueryTriggerInteraction.Ignore
            )
                ? ground.point
                : markerPosition;
        }

        // 뒤판(+Z)이 가장 가까운 벽을 보고, 앞(-Z)으로 플레이어가 다가온다.
        public static Quaternion FacingAwayFromWall(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * WallCheckHeight;
            Vector3 wall = Vector3.forward;
            float nearest = float.MaxValue;
            foreach (var direction in _directions)
            {
                if (
                    Physics.Raycast(
                        origin,
                        direction,
                        out var hit,
                        WallSearchDistance,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                    && hit.distance < nearest
                )
                {
                    nearest = hit.distance;
                    wall = direction;
                }
            }

            return Quaternion.LookRotation(wall);
        }

        public static void HideAll(string kind)
        {
            foreach (var marker in Find(kind))
            {
                marker.gameObject.SetActive(false);
            }
        }

        // 스폰한 물체가 표시 도형을 대신하므로 그 자리의 표시만 끈다. 모든 피어가 각자 맵을 만들어 각자 숨겨야 한다.
        public static void Hide(string kind, Vector3 position, float radius)
        {
            foreach (var marker in Find(kind))
            {
                Vector3 offset = marker.position - position;
                if (new Vector2(offset.x, offset.z).sqrMagnitude <= radius * radius)
                {
                    marker.gameObject.SetActive(false);
                }
            }
        }
    }
}
