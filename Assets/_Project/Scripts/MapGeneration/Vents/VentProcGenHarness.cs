#if UNITY_EDITOR
using FactoryEscape.Monster;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Vents
{
    // ProcGenTest 통합 검증용. 씬 파일을 고치지 않고 플레이 시작 때 스스로 붙는다.
    // 프리팹을 AssetDatabase로 읽으므로 에디터에서만 쓴다.
    //
    // TempMapGenerator는 Generate On Awake로 맵과 NavMesh를 Awake에서 만든다.
    // 이 하네스는 Start 이후에 도므로 맵과 NavMesh가 이미 있는 상태에서 시작한다.
    //
    // 맵 생성기가 이미 만든 것(순찰 지점)은 다시 만들지 않는다. 비어 있을 때만 채운다.
    // 괴물도 네트워크나 씬이 이미 띄웠으면 새로 만들지 않고 그 괴물에 프로브만 붙인다.
    [DisallowMultipleComponent]
    public sealed class VentProcGenHarness : MonoBehaviour
    {
        private const string TargetScene = "ProcGenTest";
        private const string MapRootName = "GeneratedMap";
        private const string VentPrefabPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentModule.prefab";
        private const string MonsterPrefabPath = "Assets/_Project/Prefabs/Monsters/Monster.prefab";

        // TempMapGenerator와 MonsterSettings가 모두 9 m를 쓴다. 한쪽이 바뀌면 여기도 바꾼다.
        private const float FloorHeight = 9f;
        private const int VentsPerFloor = 4;
        private const float ReadyTimeout = 10f;
        private const float SampleRadius = 4f;

        private float _deadline;
        private bool _done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SceneManager.GetActiveScene().name != TargetScene)
            {
                return;
            }

            new GameObject(nameof(VentProcGenHarness)).AddComponent<VentProcGenHarness>();
        }

        private void Start()
        {
            _deadline = Time.realtimeSinceStartup + ReadyTimeout;
        }

        // 프레임 수로 추측하지 않는다. 맵 루트와 방, 구워진 NavMesh가 모두 보일 때만 진행한다.
        private void Update()
        {
            if (_done)
            {
                return;
            }

            if (TryGetReadyMap(out Transform mapRoot))
            {
                _done = true;
                Run(mapRoot);
                return;
            }

            if (Time.realtimeSinceStartup > _deadline)
            {
                _done = true;
                Debug.LogError(
                    $"[VentHarness] {ReadyTimeout}초 안에 맵과 NavMesh가 준비되지 않았습니다. "
                        + "ProcGenTest 맵 생성 로그를 확인하세요."
                );
            }
        }

        private static bool TryGetReadyMap(out Transform mapRoot)
        {
            mapRoot = null;
            GameObject root = GameObject.Find(MapRootName);
            if (root == null)
            {
                return false;
            }

            int rooms = 0;
            foreach (Transform child in root.transform)
            {
                if (child.Find("Points") != null)
                {
                    rooms++;
                }
            }

            if (rooms == 0)
            {
                return false;
            }

            // NavMesh 삼각형이 생겼다는 것이 BakeNavMesh가 끝났다는 신호다.
            if (NavMesh.CalculateTriangulation().indices.Length == 0)
            {
                return false;
            }

            mapRoot = root.transform;
            return true;
        }

        private void Run(Transform mapRoot)
        {
            int waypoints = CreateWaypoints(mapRoot);
            Debug.Log($"[VentHarness] 순찰 지점 {waypoints}개 생성");

            var ventPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VentPrefabPath);
            if (ventPrefab == null)
            {
                Debug.LogError($"[VentHarness] 환풍구 Prefab이 없습니다: {VentPrefabPath}");
                return;
            }

            int seed = LayoutSeed(mapRoot);
            if (
                !VentMapAdapter.TryPlaceVents(
                    mapRoot,
                    ventPrefab,
                    seed,
                    VentsPerFloor,
                    FloorHeight,
                    out string report
                )
            )
            {
                Debug.LogError($"[VentHarness] 환풍구 배치 실패. {report}");
                return;
            }

            Debug.Log($"[VentHarness] {report}");
            SpawnMonster(mapRoot, waypoints);
        }

        // 맵이 같으면 환풍구 배치도 같게 만든다. 맵 시드는 TempMapGenerator가 공개하지 않는다.
        private static int LayoutSeed(Transform mapRoot)
        {
            unchecked
            {
                int hash = 17;
                foreach (Transform child in mapRoot)
                {
                    Vector3 position = child.position;
                    hash = (hash * 31) + Mathf.RoundToInt(position.x);
                    hash = (hash * 31) + Mathf.RoundToInt(position.y);
                    hash = (hash * 31) + Mathf.RoundToInt(position.z);
                }

                return hash & 0x7fffffff;
            }
        }

        private static int CreateWaypoints(Transform mapRoot)
        {
            // 최신 맵 생성기가 MonsterSpawnPoint 자리마다 순찰 지점을 만든다. 있으면 그대로 쓴다.
            int existing = MonsterWaypoint.Active.Count;
            if (existing > 0)
            {
                Debug.Log(
                    $"[VentHarness] 순찰 지점 {existing}개를 맵 생성기가 이미 만들어 두었습니다."
                );
                return existing;
            }

            int created = 0;
            foreach (Transform room in mapRoot)
            {
                Transform points = room.Find("Points");
                if (points == null)
                {
                    continue;
                }

                Vector3 guess = RoomInsideGuess(room, points);
                if (
                    !NavMesh.SamplePosition(
                        guess,
                        out NavMeshHit hit,
                        SampleRadius,
                        NavMesh.AllAreas
                    )
                )
                {
                    Debug.LogWarning(
                        $"[VentHarness] {room.name}: NavMesh 위에서 순찰 지점을 찾지 못했습니다."
                    );
                    continue;
                }

                var waypoint = new GameObject($"Waypoint_{room.name}");
                waypoint.transform.SetParent(room, true);
                waypoint.transform.position = hit.position;
                waypoint.AddComponent<MonsterWaypoint>();
                created++;
            }

            return created;
        }

        private static Vector3 RoomInsideGuess(Transform room, Transform points)
        {
            foreach (Transform point in points)
            {
                if (!point.name.StartsWith("DoorPoint"))
                {
                    return point.position;
                }
            }

            // 문만 있는 방(통로·엘리베이터)은 기준점에서 한 칸 안쪽을 쓴다.
            return room.TransformPoint(new Vector3(3f, 0f, 3f));
        }

        private static void SpawnMonster(Transform mapRoot, int waypointCount)
        {
            // 네트워크나 씬이 이미 괴물을 띄웠으면 하나 더 만들지 않고 그 괴물을 검증한다.
            MonsterBrain existing = FindFirstObjectByType<MonsterBrain>();
            if (existing != null)
            {
                AttachProbe(existing.gameObject);
                Debug.Log(
                    $"[VentHarness] 이미 있는 괴물 {existing.name}에 VentTravelProbe만 붙였습니다."
                );
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[VentHarness] 괴물 Prefab이 없습니다: {MonsterPrefabPath}");
                return;
            }

            if (waypointCount < 2)
            {
                Debug.LogWarning(
                    "[VentHarness] 순찰 지점이 2개 미만이라 괴물이 층을 옮기지 않습니다."
                );
            }

            if (!TryFindSpawn(mapRoot, out Vector3 position))
            {
                Debug.LogError("[VentHarness] NavMesh 위에서 괴물 시작 위치를 찾지 못했습니다.");
                return;
            }

            GameObject monster = Instantiate(prefab, position, Quaternion.identity);
            monster.name = "ProcGenTestMonster";
            AttachProbe(monster);
            Debug.Log($"[VentHarness] 괴물 생성 {position:F2}, VentTravelProbe 부착");
        }

        // VentTravelProbe는 DisallowMultipleComponent라 두 번 붙이면 실패한다.
        private static void AttachProbe(GameObject monster)
        {
            if (monster.GetComponent<VentTravelProbe>() == null)
            {
                monster.AddComponent<VentTravelProbe>();
            }
        }

        private static bool TryFindSpawn(Transform mapRoot, out Vector3 position)
        {
            position = Vector3.zero;
            Transform markers = mapRoot.Find("SpawnMarkers");
            Transform marker = markers == null ? null : markers.Find("MonsterSpawnPoint");
            Vector3 guess;
            if (marker != null)
            {
                guess = marker.position;
            }
            else if (MonsterWaypoint.Active.Count > 0)
            {
                guess = MonsterWaypoint.Active[0].Position;
            }
            else
            {
                guess = mapRoot.position;
            }

            // 마커는 바닥에서 띄워 두고 콜라이더 제거도 한 프레임 늦으므로 NavMesh 위로 되돌린다.
            if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas))
            {
                return false;
            }

            position = hit.position;
            return true;
        }
    }
}
#endif
