using FactoryEscape.Telephone;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Missions
{
    // 정보 교환형 미션(정보 위치와 실행 위치가 다른 층)이 같이 쓰는 계산. 서버에서만 부른다.
    public static class InfoExchange
    {
        // NavMesh 경로를 못 찾으면 직선거리에 이만큼 곱하고 층 높이 차를 더해 대신 쓴다.
        private const float DetourFactor = 1.5f;
        private const float SampleDistance = 3f;

        // 정보가 바뀌는 주기(초). 기획서 공식: 1인은 정보 → 실행 위치, 2인 이상은 실행 위치 → 가장 가까운 전화부스.
        public static float Period(Vector3 info, Vector3 action, int playerCount)
        {
            var director = MissionDirector.Instance;
            float travel =
                playerCount >= 2 && TryNearestBooth(action, out var booth)
                    ? PathLength(action, booth)
                    : PathLength(info, action);
            return director.Settings.InfoPeriod(travel, playerCount, director.TimeLimitScale);
        }

        public static float PathLength(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (
                NavMesh.SamplePosition(from, out var start, SampleDistance, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var end, SampleDistance, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete
            )
            {
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++)
                {
                    length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                }

                return length;
            }

            return Vector3.Distance(from, to) * DetourFactor + Mathf.Abs(from.y - to.y);
        }

        private static bool TryNearestBooth(Vector3 position, out Vector3 nearest)
        {
            nearest = position;
            float best = float.MaxValue;
            foreach (var booth in TelephoneBooth.All)
            {
                float distance = Vector3.Distance(booth.transform.position, position);
                if (distance < best)
                {
                    best = distance;
                    nearest = booth.transform.position;
                }
            }

            return best < float.MaxValue;
        }
    }
}
