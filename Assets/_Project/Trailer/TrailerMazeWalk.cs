using System.Collections.Generic;
using FactoryEscape.Missions;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 유리미로의 안전한 길(초록 칸)을 따라 걷는 연출용 팀원. 길은 판마다 서버가 새로 고르므로
    // 컷이 켜질 때 이번 판의 길을 읽어 걷기 테이크를 만들고 같은 오브젝트의 TrailerGhost로 재생한다.
    // 칸마다 멈추지 않고 꺾는 곳에서만 걸으면서 부드럽게 방향을 튼다.
    [RequireComponent(typeof(TrailerGhost))]
    public sealed class TrailerMazeWalk : MonoBehaviour
    {
        // GlassMazeMission 아래 바닥 길 칸들의 부모 이름. 길 칸만 Renderer가 켜져 있다.
        private const string FloorPathName = "Floor Path";

        // 이웃 칸 중심 거리(칸 1.5m)보다 조금 넉넉하게 잡는다.
        private const float NeighborDistance = 1.6f;

        // 게임 플레이어 Animator(NetworkPlayer.controller)의 걷기 상태와 파라미터. 컨트롤러가 바뀌면 함께 바꾼다.
        private static readonly string[] _parameters =
        {
            "IsMoving",
            "IsSprinting",
            "IsCrouching",
            "MoveX",
            "MoveY",
        };
        private static readonly float[] _walking = { 1f, 0f, 0f, 0f, 1f };
        private static readonly int _walkState = Animator.StringToHash("Base Layer.Walk");

        [SerializeField, Min(0.1f)]
        private float _speed = 2f;

        // 첫 칸보다 이만큼 입구 쪽에서 걷기 시작한다.
        [SerializeField, Min(0f)]
        private float _approach = 2.5f;

        [SerializeField, Min(1f)]
        private float _turnDegreesPerSecond = 360f;

        private TrailerGhostTake _take;

        private void OnEnable()
        {
            var corners = FindCorners();
            if (corners == null)
            {
                Debug.LogWarning("[Trailer] 유리미로 길을 찾지 못해 걷지 않습니다.");
                return;
            }

            _take = TrailerGhostTake.FromPath(
                "MazeWalk",
                corners,
                _speed,
                _turnDegreesPerSecond,
                _walkState,
                _parameters,
                _walking
            );
            GetComponent<TrailerGhost>().Play(_take);
        }

        private void OnDisable()
        {
            if (_take != null)
            {
                Destroy(_take);
                _take = null;
            }
        }

        // 입구에 가장 가까운 칸에서 가장 먼 칸까지 이웃 칸으로 이어 길을 찾고, 꺾는 곳만 남긴다.
        private List<Vector3> FindCorners()
        {
            var mission = FindFirstObjectByType<GlassMazeMission>();
            var floorPath = mission != null ? mission.transform.Find(FloorPathName) : null;
            if (floorPath == null)
            {
                return null;
            }

            var cells = new List<Vector3>();
            foreach (var cell in floorPath.GetComponentsInChildren<Renderer>())
            {
                if (cell.enabled)
                {
                    var bounds = cell.bounds;
                    cells.Add(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
                }
            }

            if (cells.Count < 2)
            {
                return null;
            }

            int start = 0;
            for (int i = 1; i < cells.Count; i++)
            {
                if (LocalZ(mission, cells[i]) < LocalZ(mission, cells[start]))
                {
                    start = i;
                }
            }

            var previous = new int[cells.Count];
            for (int i = 0; i < previous.Length; i++)
            {
                previous[i] = -2;
            }

            previous[start] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                for (int next = 0; next < cells.Count; next++)
                {
                    var gap = cells[next] - cells[current];
                    gap.y = 0f;
                    if (previous[next] == -2 && gap.magnitude < NeighborDistance)
                    {
                        previous[next] = current;
                        queue.Enqueue(next);
                    }
                }
            }

            int end = start;
            for (int i = 0; i < cells.Count; i++)
            {
                if (previous[i] != -2 && LocalZ(mission, cells[i]) > LocalZ(mission, cells[end]))
                {
                    end = i;
                }
            }

            var route = new List<Vector3>();
            for (int i = end; i >= 0; i = previous[i])
            {
                route.Insert(0, cells[i]);
            }

            route.Insert(0, route[0] - mission.transform.forward * _approach);
            var corners = new List<Vector3> { route[0] };
            for (int i = 1; i < route.Count - 1; i++)
            {
                var before = (route[i] - route[i - 1]).normalized;
                var after = (route[i + 1] - route[i]).normalized;
                if (Vector3.Dot(before, after) < 0.99f)
                {
                    corners.Add(route[i]);
                }
            }

            corners.Add(route[route.Count - 1]);
            return corners;
        }

        private static float LocalZ(GlassMazeMission mission, Vector3 point)
        {
            return mission.transform.InverseTransformPoint(point).z;
        }
    }
}
