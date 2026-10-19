using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // 임시: MonsterSandbox 씬 전용. 맵 생성이 서버에서 NavMesh를 구우면 이 파일과 씬을 지운다.
    // AI Navigation 패키지 없이 엔진 기본 API로 자식 충돌체에서 NavMesh를 만든다.
    public sealed class MonsterSandboxNavMesh : MonoBehaviour
    {
        [SerializeField]
        private Vector3 _buildSize = new Vector3(120f, 20f, 80f);

        // NavMesh가 생긴 뒤에 켜야 NavMeshAgent가 바닥에 붙는다.
        [SerializeField]
        private GameObject[] _activateAfterBuild;

        private NavMeshDataInstance _navMesh;

        private void Awake()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                transform,
                ~0,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                new List<NavMeshBuildMarkup>(),
                sources
            );
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                sources,
                new Bounds(transform.position, _buildSize),
                Vector3.zero,
                Quaternion.identity
            );
            _navMesh = NavMesh.AddNavMeshData(data);

            foreach (GameObject target in _activateAfterBuild)
            {
                target.SetActive(true);
            }
        }

        private void OnDestroy()
        {
            _navMesh.Remove();
        }
    }
}
