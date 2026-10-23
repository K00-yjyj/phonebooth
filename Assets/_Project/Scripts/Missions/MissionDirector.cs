using System;
using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Missions
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 미션 자리(노란 원기둥)에 미션을 스폰하고, 완료 수를 집계해 목표 달성을 알린다.
    public sealed class MissionDirector : NetworkBehaviour
    {
        // 전용 방에 딸린 미션. 맵 생성기가 그 방에 남긴 자리 표시(이름)마다 방과 같은 위치·방향으로 하나씩 스폰한다.
        [Serializable]
        private struct RoomMission
        {
            public string MarkerName;
            public NetworkObject Prefab;
        }

        [SerializeField]
        private MissionSettings _settings;

        [SerializeField]
        private MonsterSettings _monsterSettings;

        // 자리마다 순서대로 돌아가며 스폰한다. 지금은 일반 수리 하나다.
        [SerializeField]
        private NetworkObject[] _missionPrefabs;

        [SerializeField]
        private RoomMission[] _roomMissions;

        private readonly NetworkVariable<int> _completed = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _target = new NetworkVariable<int>();

        public static MissionDirector Instance { get; private set; }

        // 모든 피어에서 완료 수가 바뀔 때 발생한다. 목표 달성(탈출 층 해금)은 GoalReached로 확인한다.
        public event Action CompletedChanged;

        public MissionSettings Settings => _settings;
        public int Completed => _completed.Value;
        public int Target => _target.Value;
        public bool GoalReached => _target.Value > 0 && _completed.Value >= _target.Value;

        // 시간제한 미션의 유효 시간에 곱한다. 수리가 진행될수록 줄어든다.
        public float TimeLimitScale =>
            _settings.TimeLimitScale(
                _target.Value > 0 ? (float)_completed.Value / _target.Value : 0f
            );

        public int FloorOf(Vector3 position)
        {
            return _monsterSettings.FloorOf(position);
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _completed.OnValueChanged += OnCompletedChanged;
            if (IsServer)
            {
                _target.Value = _settings.RepairTarget(NetworkManager.ConnectedClientsIds.Count);
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnMissions;
            }
        }

        public override void OnNetworkDespawn()
        {
            _completed.OnValueChanged -= OnCompletedChanged;
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= SpawnMissions;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        // 서버에서 Mission.Complete()가 부른다.
        public void ReportCompleted(Mission mission)
        {
            if (!IsServer)
            {
                return;
            }

            _completed.Value++;
            Debug.Log(
                $"[MissionDirector] {mission.name} 완료 ({_completed.Value}/{_target.Value})"
                    + (GoalReached ? " 목표 달성" : "")
            );
        }

        private void OnCompletedChanged(int previous, int current)
        {
            CompletedChanged?.Invoke();
        }

        private void SpawnMissions(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut
        )
        {
            if (sceneName != gameObject.scene.name)
            {
                return;
            }

            int roomMissions = 0;
            foreach (var roomMission in _roomMissions ?? Array.Empty<RoomMission>())
            {
                foreach (var marker in SpawnMarkers.Find(roomMission.MarkerName))
                {
                    Instantiate(roomMission.Prefab, marker.position, marker.rotation)
                        .Spawn(destroyWithScene: true);
                    roomMissions++;
                }
            }

            if (_missionPrefabs == null || _missionPrefabs.Length == 0)
            {
                Debug.LogWarning("[MissionDirector] 미션 프리팹이 없어 미션을 만들지 않았습니다.");
                return;
            }

            int index = 0;
            foreach (var marker in SpawnMarkers.Find(Mission.SpawnMarkerName))
            {
                Vector3 position = SpawnMarkers.Ground(marker.position);
                var prefab = _missionPrefabs[index % _missionPrefabs.Length];
                index++;
                Instantiate(prefab, position, SpawnMarkers.FacingAwayFromWall(position))
                    .Spawn(destroyWithScene: true);
            }

            if (index == 0)
            {
                Debug.LogWarning(
                    "[MissionDirector] 생성된 맵에 미션 자리가 없어 미션을 만들지 않았습니다."
                );
            }
            else if (index + roomMissions < _target.Value)
            {
                Debug.LogWarning(
                    $"[MissionDirector] 미션 자리 {index + roomMissions}개가 수리 목표 {_target.Value}보다 적습니다."
                );
            }
        }
    }
}
