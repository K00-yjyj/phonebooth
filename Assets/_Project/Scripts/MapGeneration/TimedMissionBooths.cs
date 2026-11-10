using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Networking;
using UnityEngine;

namespace FactoryEscape.MapGeneration
{
    // 시간제한 미션(정보 교환형) 바로 옆에 전화부스를 둔다. 서버가 미션을 다 놓은 뒤, 전화부스를 스폰하기 전에 한 번 부른다.
    // 맵 생성기가 고른 층당 부스 중 하나를 같은 층 미션 옆 빈 벽으로 옮기므로 층당 부스 수와
    // 다른 층 부스를 고르는 미션(배전반 메모)의 규칙은 그대로다.
    public static class TimedMissionBooths
    {
        private const string BoothMarkerName = "TelephoneSpawnPoint";

        // 부스 표시(파란 상자 2.4 m)의 중심 높이. 맵 생성기 Marker와 같다. TelephoneSpawner는 그 아래 바닥에 스폰한다.
        private const float MarkerHeight = 1.2f;

        // 미션 장치와 겹치지 않으면서 바로 옆으로 보이는 거리.
        private const float MinDistance = 1.8f;
        private const float MaxDistance = 6f;
        private const float SearchStep = 0.3f;

        // 이 거리 안에 이미 부스가 있으면 옮기지 않는다.
        private const float NearEnough = 6f;

        // 부스는 맵의 다른 부스 자리처럼 벽에서 이만큼 떨어진 곳에 둔다.
        private const float MinWallGap = 0.4f;
        private const float MaxWallGap = 0.85f;
        private const float SameFloorHeight = 4f;
        private const float EyeHeight = 1.5f;

        private static readonly Vector3[] _directions =
        {
            Vector3.forward,
            Vector3.back,
            Vector3.left,
            Vector3.right,
        };

        public static void MoveNear(IEnumerable<Transform> missions)
        {
            var booths = SpawnMarkers.Find(BoothMarkerName).ToList();
            var assigned = new HashSet<Transform>();
            var waiting = new List<Transform>();

            // 이미 옆에 부스가 있는 미션은 그 부스를 붙잡아 둔다.
            foreach (var mission in missions)
            {
                var booth = booths
                    .Where(b =>
                        !assigned.Contains(b) && Distance(Floor(b), mission.position) < NearEnough
                    )
                    .OrderBy(b => Distance(Floor(b), mission.position))
                    .FirstOrDefault();
                if (booth != null)
                {
                    assigned.Add(booth);
                }
                else
                {
                    waiting.Add(mission);
                }
            }

            foreach (var mission in waiting)
            {
                if (!TryFindSpot(mission, booths, out Vector3 spot))
                {
                    Debug.LogWarning(
                        $"[TimedMissionBooths] {mission.name} 옆에 전화부스를 놓을 빈 벽이 없어 옮기지 않았습니다."
                    );
                    continue;
                }

                var booth = booths
                    .Where(b =>
                        !assigned.Contains(b) && Mathf.Abs(Floor(b).y - spot.y) < SameFloorHeight
                    )
                    .OrderBy(b => Vector3.Distance(Floor(b), spot))
                    .FirstOrDefault();
                if (booth == null)
                {
                    Debug.LogWarning(
                        $"[TimedMissionBooths] {mission.name}과 같은 층에 옮길 전화부스가 없습니다."
                    );
                    continue;
                }

                booth.position = spot + Vector3.up * MarkerHeight;
                assigned.Add(booth);
            }
        }

        // 미션 주변을 가까운 곳부터 훑어, 벽에 붙고 막히지 않으며 미션이 바로 보이는 바닥 자리를 찾는다.
        private static bool TryFindSpot(Transform mission, List<Transform> booths, out Vector3 spot)
        {
            Vector3 center = mission.position;
            // 재세동기 스테이션·숨는 캐비닛은 스폰 순서와 상관없이 자리가 겹치지 않게 표시 위치로 피한다(S15P31E107-432, 529).
            var stations = SpawnMarkers
                .Find(FactoryEscape.Items.DefibrillatorStationSpawner.SpawnMarkerName)
                .Concat(
                    SpawnMarkers.Find(FactoryEscape.Hiding.HidingCabinetSpawner.SpawnMarkerName)
                )
                .Concat(
                    SpawnMarkers.Find(FactoryEscape.Hiding.HidingCabinetSpawner.BarrelMarkerName)
                )
                .Select(s => s.position)
                .ToList();
            var candidates = new List<Vector3>();
            for (float x = -MaxDistance; x <= MaxDistance; x += SearchStep)
            {
                for (float z = -MaxDistance; z <= MaxDistance; z += SearchStep)
                {
                    float distance = new Vector2(x, z).magnitude;
                    if (distance >= MinDistance && distance <= MaxDistance)
                    {
                        candidates.Add(center + new Vector3(x, 0f, z));
                    }
                }
            }

            foreach (var candidate in candidates.OrderBy(c => Distance(c, center)))
            {
                if (
                    Physics.Raycast(
                        candidate + Vector3.up,
                        Vector3.down,
                        out var floor,
                        1.5f,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                    && Mathf.Abs(floor.point.y - center.y) < 0.3f
                    && NearWall(floor.point)
                    && SeesMission(floor.point, mission)
                    && booths.All(b => Distance(Floor(b), floor.point) > 2f)
                    && stations.All(s => Distance(s, floor.point) > 2f)
                    && TempMapGenerator.TelephoneFits(floor.point, null)
                )
                {
                    spot = floor.point;
                    return true;
                }
            }

            spot = default;
            return false;
        }

        private static bool NearWall(Vector3 position)
        {
            float nearest = float.MaxValue;
            foreach (var direction in _directions)
            {
                if (
                    Physics.Raycast(
                        position + Vector3.up,
                        direction,
                        out var hit,
                        MaxWallGap + 0.5f,
                        ~0,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    nearest = Mathf.Min(nearest, hit.distance);
                }
            }

            return nearest >= MinWallGap && nearest <= MaxWallGap;
        }

        // 벽 너머 다른 방이 아니라 같은 공간에서 미션 장치가 보이는지. 미션 장치 자체에 닿는 것은 보이는 것으로 친다.
        private static bool SeesMission(Vector3 position, Transform mission)
        {
            Vector3 from = position + Vector3.up * EyeHeight;
            Vector3 to = mission.position + Vector3.up * EyeHeight;
            return !Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(mission);
        }

        // 부스 표시 아래 바닥 위치.
        private static Vector3 Floor(Transform booth)
        {
            return booth.position - Vector3.up * MarkerHeight;
        }

        // 다른 층은 멀게 치는 거리. 같은 층 안에서만 부스를 고르고 옮긴다.
        private static float Distance(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude + Mathf.Abs(a.y - b.y) * 10f;
        }
    }
}
