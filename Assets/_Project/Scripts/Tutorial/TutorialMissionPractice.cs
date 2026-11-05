using System;
using System.Collections.Generic;
using FactoryEscape.Missions;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Tutorial
{
    // 미션 체험 구간. 게임처럼 무작위로 놓지 않고 정해진 자리에 실제 미션을 놓는다.
    // 튜토리얼은 한 층이라 정보 단말기는 다른 층 대신 같은 복도 맞은편 벽에 두고,
    // 발전기 부품은 이 구간 바닥에서만 고르게 그 바닥에만 NavMesh를 만든다.
    public sealed class TutorialMissionPractice : MonoBehaviour
    {
        [Serializable]
        private struct Station
        {
            public NetworkObject Prefab;
            public Transform Spot;

            // 정보 교환형 미션의 단말기 자리. 다른 미션은 비워 둔다.
            public Transform Terminal;
        }

        [SerializeField]
        private Station[] _stations = Array.Empty<Station>();

        [SerializeField]
        private Bounds _partFloor;

        private NavMeshDataInstance _navMesh;

        // 서버(이 PC 호스트)에서 MissionDirector 배치가 끝난 뒤 한 번 부른다.
        public void Spawn()
        {
            BuildPartFloor();
            foreach (var station in _stations)
            {
                var mission = Instantiate(
                    station.Prefab,
                    station.Spot.position,
                    station.Spot.rotation
                );
                if (station.Terminal != null)
                {
                    mission
                        .GetComponent<Mission>()
                        .AssignExtraSpots(
                            new[] { new Pose(station.Terminal.position, station.Terminal.rotation) }
                        );
                }

                mission.Spawn(destroyWithScene: true);
            }

            // HUD 작업 수(완료/목표)에 체험 미션도 들어가게 한다. 빠지면 목표 1을 넘어 2/1처럼 보인다.
            MissionDirector.Instance.AddPlacedMissions(_stations.Length);
        }

        private void OnDestroy()
        {
            if (_navMesh.valid)
            {
                _navMesh.Remove();
            }
        }

        private void BuildPartFloor()
        {
            var floor = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(_partFloor.size.x, 0.1f, _partFloor.size.z),
                transform = Matrix4x4.Translate(_partFloor.center + Vector3.down * 0.05f),
            };
            var data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { floor },
                new Bounds(_partFloor.center, _partFloor.size + Vector3.up * 4f),
                Vector3.zero,
                Quaternion.identity
            );
            _navMesh = NavMesh.AddNavMeshData(data);
        }
    }
}
