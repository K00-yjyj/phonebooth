using System;
using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Missions
{
    // 게임 씬에 하나 둔다. 모든 피어가 맵을 만든 뒤 서버가 미션 자리 중 스테이지의 최대 미션 수만큼 무작위로 골라
    // MissionSettings 목록의 미션을 배치하고, 스테이지의 탈출 목표만큼 완료되면 탈출 가능(GoalReached)을 알린다.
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

        [SerializeField]
        private RoomMission[] _roomMissions;

        private readonly NetworkVariable<int> _completed = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _target = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _placed = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _difficulty = new NetworkVariable<int>();

        // 탈출 가능 여부는 서버만 정한다. 목표 달성 또는 미션을 하나도 못 놓은 판(탈출이 막히지 않게)에 켜진다.
        private readonly NetworkVariable<bool> _escapeUnlocked = new NetworkVariable<bool>();

        public static MissionDirector Instance { get; private set; }

        // 모든 피어에서 완료 수·목표가 바뀔 때 발생한다.
        public event Action CompletedChanged;

        // 모든 피어에서 완료 수가 목표에 처음 닿을 때 한 번 발생한다. 탈출 쪽(엘리베이터·UI)이 받는다.
        public event Action EscapeUnlocked;

        // 서버에서 미션 배치와 전화부스 자리 조정이 끝나면 한 번 발생한다. 전화부스는 이 뒤에 스폰해야 옮긴 자리에 생긴다.
        public event Action MissionsPlacedOnServer;

        public bool MissionsPlaced { get; private set; }

        public MissionSettings Settings => _settings;
        public int Completed => _completed.Value;
        public int Target => _target.Value;
        public int Difficulty => _difficulty.Value;

        // 이번 판에 배치된 미션 수.
        public int Placed => _placed.Value;

        public bool GoalReached => _escapeUnlocked.Value;

        // 서버 전용. 이번 판 플레이어별 미션 완료 수(결과 화면 통계용).
        private readonly Dictionary<ulong, int> _completionsBy = new Dictionary<ulong, int>();

        // 서버에서만 발생한다. 완료 수를 올린 뒤, 완료된 미션과 그 미션을 조작한 사람. 매치 로그가 받는다.
        public event Action<Mission, IReadOnlyList<ulong>> MissionCompleted;

        public int CompletionsBy(ulong clientId)
        {
            return _completionsBy.TryGetValue(clientId, out int count) ? count : 0;
        }

        // 시간제한 미션의 유효 시간에 곱한다. 수리가 진행될수록 줄어든다.
        public float TimeLimitScale =>
            _settings.TimeLimitScale(
                _target.Value > 0 ? (float)_completed.Value / _target.Value : 0f
            );

        public int FloorOf(Vector3 position)
        {
            return _monsterSettings.FloorOf(position);
        }

        // 정보 단말기·정답 쪽지처럼 본체와 떨어진 곳에 둘 자리인지. 보통은 다른 층이다.
        // 1층뿐인 백룸 모드는 가장자리 너머로 잰 거리가 BackroomsMap.SeparatedDistance 이상이면 떨어진 것으로 본다.
        public bool IsSeparated(Vector3 a, Vector3 b)
        {
            var backrooms = MapGeneration.BackroomsMap.Current;
            if (backrooms != null)
            {
                return backrooms.Distance(a, b) >= MapGeneration.BackroomsMap.SeparatedDistance;
            }

            return FloorOf(a) != FloorOf(b);
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _completed.OnValueChanged += OnCompletedChanged;
            _target.OnValueChanged += OnTargetChanged;
            _escapeUnlocked.OnValueChanged += OnEscapeUnlockedChanged;
            if (IsServer)
            {
                _difficulty.Value = _settings.DifficultyForRound(RoundContinuation.CompletedRounds);
                NetworkManager.SceneManager.OnLoadEventCompleted += SpawnMissions;
            }
        }

        public override void OnNetworkDespawn()
        {
            _completed.OnValueChanged -= OnCompletedChanged;
            _target.OnValueChanged -= OnTargetChanged;
            _escapeUnlocked.OnValueChanged -= OnEscapeUnlockedChanged;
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
        public void ReportCompleted(Mission mission, IReadOnlyList<ulong> operators)
        {
            if (!IsServer)
            {
                return;
            }

            foreach (ulong clientId in operators)
            {
                _completionsBy.TryGetValue(clientId, out int count);
                _completionsBy[clientId] = count + 1;
            }

            _completed.Value++;
            MissionCompleted?.Invoke(mission, operators);
            UnlockIfGoalReached();

            Debug.Log(
                $"[MissionDirector] {mission.name} 완료 ({_completed.Value}/{_target.Value})"
                    + (GoalReached ? " 탈출 가능" : "")
            );
        }

        // 서버 전용. 무작위·방 전용 배치 밖에서 따로 놓은 미션(튜토리얼 체험)을 배치 수와 목표에 더한다.
        // 배치가 끝난 뒤(MissionsPlaced) 불러야 SpawnMissions가 덮어쓰지 않는다.
        public void AddPlacedMissions(int count)
        {
            if (!IsServer || !MissionsPlaced)
            {
                return;
            }

            _placed.Value += count;
            _target.Value += count;
        }

        // 목표는 배치가 끝나야 정해진다. 그 전(목표 0)에 완료가 보고돼도 탈출을 열지 않는다.
        private void UnlockIfGoalReached()
        {
            if (_target.Value > 0 && _completed.Value >= _target.Value)
            {
                _escapeUnlocked.Value = true;
            }
        }

        private void OnCompletedChanged(int previous, int current)
        {
            CompletedChanged?.Invoke();
        }

        private void OnTargetChanged(int previous, int current)
        {
            CompletedChanged?.Invoke();
        }

        private void OnEscapeUnlockedChanged(bool previous, bool current)
        {
            if (previous || !current)
            {
                return;
            }

            EscapeUnlocked?.Invoke();
            if (IsServer && ElevatorSync.Instance != null)
            {
                ElevatorSync.Instance.ReopenEntryDoor();
            }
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

            var entries = SpawnableEntries();
            var free = new List<Vector3>();
            foreach (var marker in SpawnMarkers.Find(Mission.SpawnMarkerName))
            {
                free.Add(SpawnMarkers.Ground(marker.position));
            }

            Shuffle(free);
            int spots = free.Count;
            // 외부 관전자는 작업자가 아니라서 인원 조건(MinPlayers)에 넣지 않는다.
            int players = NetworkManager.ConnectedClientsIds.Count;
            if (NetworkManager.ConnectedClients.ContainsKey(SpectatorSlot.ClientId))
            {
                players--;
            }
            var counts = new Dictionary<MissionSettings.Entry, int>();

            // 방 전용 미션은 그 방이 나오면 항상 놓고, 스테이지의 최대 미션 수에 포함한다.
            int placed = SpawnRoomMissions();

            // 섞인 순서대로 본체 자리를 정한다. 맞는 미션이 없던 자리는 다른 미션의 추가 자리로 쓸 수 있게 남긴다.
            foreach (var main in free.ToArray())
            {
                if (placed >= _settings.MaxMissionsFor(Difficulty))
                {
                    break;
                }

                if (!free.Remove(main))
                {
                    continue;
                }

                var entry = Pick(entries, counts, players, main, free);
                if (entry == null)
                {
                    free.Add(main);
                    continue;
                }

                var mission = entry.Prefab.GetComponent<Mission>();
                var extras = new List<Pose>();
                for (int i = 0; i < free.Count && extras.Count < mission.ExtraSpotCount; )
                {
                    if (mission.AcceptsExtraSpot(main, free[i]))
                    {
                        extras.Add(new Pose(free[i], SpawnMarkers.FacingAwayFromWall(free[i])));
                        free.RemoveAt(i);
                    }
                    else
                    {
                        i++;
                    }
                }

                var instance = Instantiate(
                    entry.Prefab,
                    main,
                    SpawnMarkers.FacingAwayFromWall(main)
                );
                instance.GetComponent<Mission>().AssignExtraSpots(extras);
                instance.Spawn(destroyWithScene: true);
                counts[entry] = counts.TryGetValue(entry, out int count) ? count + 1 : 1;
                placed++;
            }

            // 시간제한 미션 바로 옆에 전화부스를 둔다. TelephoneSpawner는 MissionsPlacedOnServer를 받은 뒤 스폰한다.
            MapGeneration.TimedMissionBooths.MoveNear(
                Mission.All.OfType<InfoExchangeMission>().Select(m => m.transform)
            );
            MissionsPlaced = true;
            MissionsPlacedOnServer?.Invoke();

            _placed.Value = placed;
            _target.Value = _settings.EscapeTarget(placed, Difficulty);

            // 스폰 중에 바로 완료된 미션(정보 단말기·부품 자리를 못 찾은 경우)은 목표가 정해진 지금 반영한다.
            UnlockIfGoalReached();
            if (placed == 0)
            {
                Debug.LogError(
                    "[MissionDirector] 미션을 하나도 놓지 못해 탈출을 바로 엽니다(미션 자리·MissionSettings 목록 확인)."
                );
                _escapeUnlocked.Value = true;
            }
            Debug.Log(
                $"[MissionDirector] 단계 {Difficulty}, 미션 {placed}개 배치(자리 {spots}개, 최대 {_settings.MaxMissionsFor(Difficulty)}개, 작업자 {players}명), 탈출 목표 {_target.Value}/{placed}"
            );
            if (_target.Value < _settings.PlannedEscapeTargetFor(Difficulty))
            {
                Debug.LogWarning(
                    $"[MissionDirector] 맵의 미션 자리가 모자라 탈출 목표를 {_settings.PlannedEscapeTargetFor(Difficulty)}에서 {_target.Value}로 줄였습니다."
                );
            }
        }

        private int SpawnRoomMissions()
        {
            int spawned = 0;
            foreach (var roomMission in _roomMissions ?? Array.Empty<RoomMission>())
            {
                foreach (var marker in SpawnMarkers.Find(roomMission.MarkerName))
                {
                    Instantiate(roomMission.Prefab, marker.position, marker.rotation)
                        .Spawn(destroyWithScene: true);
                    spawned++;
                }
            }

            return spawned;
        }

        // 프리팹이 비었거나 Mission이 없거나 네트워크 프리팹 목록에 없으면 스폰할 수 없으니 이유를 알리고 뺀다.
        private List<MissionSettings.Entry> SpawnableEntries()
        {
            var entries = new List<MissionSettings.Entry>();
            foreach (var entry in _settings.Missions)
            {
                // 아직 풀리지 않은 단계의 미션은 설정 실수가 아니므로 알리지 않고 뺀다.
                if (
                    entry == null
                    || entry.Prefab == null
                    || entry.Weight <= 0f
                    || entry.MinStage > Difficulty
                )
                {
                    continue;
                }

                if (entry.Prefab.GetComponent<Mission>() == null)
                {
                    Debug.LogError(
                        $"[MissionDirector] {entry.Prefab.name}에 Mission을 상속한 컴포넌트가 없어 뺍니다."
                    );
                    continue;
                }

                if (!NetworkManager.NetworkConfig.Prefabs.Contains(entry.Prefab.gameObject))
                {
                    Debug.LogError(
                        $"[MissionDirector] {entry.Prefab.name}이 네트워크 프리팹 목록(DefaultNetworkPrefabs)에 없어 뺍니다."
                    );
                    continue;
                }

                entries.Add(entry);
            }

            if (entries.Count == 0)
            {
                Debug.LogWarning(
                    "[MissionDirector] 배치할 수 있는 미션이 없습니다(MissionSettings 목록 확인)."
                );
            }

            return entries;
        }

        // 이 자리에 놓을 수 있는 미션 중 가중치로 하나를 고른다. 없으면 null.
        private static MissionSettings.Entry Pick(
            List<MissionSettings.Entry> entries,
            Dictionary<MissionSettings.Entry, int> counts,
            int players,
            Vector3 main,
            List<Vector3> free
        )
        {
            var fits = new List<MissionSettings.Entry>();
            float total = 0f;
            foreach (var entry in entries)
            {
                counts.TryGetValue(entry, out int count);
                if (
                    players < entry.MinPlayers
                    || !entry.Prefab.GetComponent<Mission>().CanPlace(main)
                    || (entry.MaxPerGame > 0 && count >= entry.MaxPerGame)
                    || !HasExtraSpots(entry.Prefab.GetComponent<Mission>(), main, free)
                )
                {
                    continue;
                }

                fits.Add(entry);
                total += entry.Weight;
            }

            float roll = UnityEngine.Random.value * total;
            foreach (var entry in fits)
            {
                roll -= entry.Weight;
                if (roll < 0f)
                {
                    return entry;
                }
            }

            return fits.Count > 0 ? fits[fits.Count - 1] : null;
        }

        private static bool HasExtraSpots(Mission mission, Vector3 main, List<Vector3> free)
        {
            int needed = mission.ExtraSpotCount;
            foreach (var candidate in free)
            {
                if (needed <= 0)
                {
                    break;
                }

                if (mission.AcceptsExtraSpot(main, candidate))
                {
                    needed--;
                }
            }

            return needed <= 0;
        }

        private static void Shuffle(List<Vector3> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
