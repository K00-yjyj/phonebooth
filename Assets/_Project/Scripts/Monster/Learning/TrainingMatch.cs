using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using UnityEngine;

namespace FactoryEscape.Monster.Learning
{
    public enum ReleaseReason
    {
        Done,
        Stuck,
        Flee,
        Wait,
        Dead,
    }

    // 학습 씬의 오프라인 판 진행자. 실제 MissionDirector·ElevatorSync가 하는 배치·완료 집계·탈출을 네트워크 없이 한다.
    // GeneratedMap에 붙어 판이 끝나면 맵과 함께 지워진다. 규칙 수치는 MissionSettings와 실제 프리팹 값을 따른다.
    public sealed class TrainingMatch : MonoBehaviour
    {
        // GeneratorStation 프리팹의 GeneratorMission 값.
        private const int PartCount = 4;
        private const float PartDistance = 15f;
        private const float PartSpacing = 8f;
        private const float GeneratorStartSeconds = 3f;

        // ElevatorSync.DepartureDelaySeconds. 닫기 뒤 이 시간이 지나야 출발한다.
        private const float DepartureDelaySeconds = 3f;

        // 길이 막혀 포기한 자리를 다시 시도하기까지. 봇이 다른 층으로 옮겨 가면 닿을 수도 있다.
        private const float StuckRetrySeconds = 120f;

        // 동시 재가동·교환기 자리 조건: 같은 층(높이 차 4 m 안) 24 m 안에 전화부스가 있어야 한다.
        private const float BoothMaxHorizontal = 24f;
        private const float BoothMaxVertical = 4f;

        private readonly List<TrainingMission> _missions = new List<TrainingMission>();
        private readonly List<Vector3> _booths = new List<Vector3>();
        private readonly List<Vector3> _boarding = new List<Vector3>();
        private readonly List<PlayerBot> _bots = new List<PlayerBot>();

        private MissionSettings _settings;
        private MonsterSettings _monsterSettings;
        private ElevatorEntrySequence _entry;
        private float _firstInsideAt = -1f;
        private float _departAt;

        public static TrainingMatch Current { get; private set; }

        public PlayerBotSettings BotSettings { get; private set; }
        public IReadOnlyList<TrainingMission> Missions => _missions;
        public int Placed => _missions.Count;
        public int BotCount => _bots.Count;
        public float StartedAt { get; private set; }
        public int Target { get; private set; }
        public int Difficulty { get; private set; }
        public int CompletedCount { get; private set; }
        public bool GoalReached { get; private set; }
        public bool Departed { get; private set; }
        public int EscapedCount { get; private set; }
        public float FailLockSeconds => _settings.InfoFailLockSeconds;

        // 봇이 미션을 왜 못 끝내는지 보는 판 통계. 역할을 맡은 수, 길이 막혀 포기한 수, 도주·기다림으로 놓은 수, 역할을 끝낸 수.
        public int Claims { get; private set; }
        public int StuckReleases { get; private set; }
        public int FleeReleases { get; private set; }
        public int WaitReleases { get; private set; }
        public int RolesDone { get; private set; }

        // 봇이 실제 플레이어처럼 아이템을 줍고 쓰는지 보는 판 통계.
        public int PickedBatteries { get; private set; }
        public int PickedCans { get; private set; }
        public int CansUsed { get; private set; }
        public int Reloads { get; private set; }

        public string Stats =>
            $"역할 {Claims}회 맡음, 끝냄 {RolesDone}, 길 막힘 {StuckReleases}, 도주 {FleeReleases}, 대기 포기 {WaitReleases}, "
            + $"배터리 {PickedBatteries}개·캔 {PickedCans}개 주움, 캔 사용 {CansUsed}회, 배터리 교체 {Reloads}회";

        public void CountPickup(bool can)
        {
            if (can)
            {
                PickedCans++;
            }
            else
            {
                PickedBatteries++;
            }
        }

        public void CountCanUsed()
        {
            CansUsed++;
        }

        public void CountReload()
        {
            Reloads++;
        }

        public int AliveBots
        {
            get
            {
                int alive = 0;
                foreach (PlayerBot bot in _bots)
                {
                    if (bot.IsAlive)
                    {
                        alive++;
                    }
                }

                return alive;
            }
        }

        public void Setup(
            MissionSettings settings,
            IReadOnlyList<PlayerBot> bots,
            IReadOnlyList<Vector3> boarding,
            int difficulty
        )
        {
            Current = this;
            _settings = settings;
            Difficulty = difficulty;
            StartedAt = Time.time;
            _bots.AddRange(bots);
            _boarding.AddRange(boarding);
            BotSettings = bots[0].Settings;
            _monsterSettings = bots[0].MonsterSettings;
            _entry = FindFirstObjectByType<ElevatorEntrySequence>();

            foreach (Transform marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
            {
                _booths.Add(SpawnMarkers.Ground(marker.position));
            }

            PlaceMissions();
            Target = settings.EscapeTarget(_missions.Count, difficulty);
            Debug.Log(
                $"[TrainingMatch] 난이도 {difficulty}, 미션 {_missions.Count}개 배치, 탈출 목표 {Target}개"
            );
            if (Target == 0)
            {
                ReachGoal();
            }
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        // 탈출 목표를 채우면 엘리베이터 문이 다시 열린다. 봇은 칸 안에 모이고, 전원이 타거나 기다림이 끝나면 닫고 3초 뒤 출발한다.
        // 출발 순간 칸 안에 있는 산 봇만 탈출이고 판은 그때 끝난다(실제 ElevatorSync.Departure와 같음).
        private void Update()
        {
            if (!GoalReached || Departed || _entry == null)
            {
                return;
            }

            int alive = 0;
            int inside = 0;
            foreach (PlayerBot bot in _bots)
            {
                if (!bot.IsAlive)
                {
                    continue;
                }

                alive++;
                if (_entry.IsInside(bot.transform.position))
                {
                    inside++;
                }
            }

            if (!_entry.IsDeparting)
            {
                if (inside == 0)
                {
                    _firstInsideAt = -1f;
                    return;
                }

                if (_firstInsideAt < 0f)
                {
                    _firstInsideAt = Time.time;
                }

                if (inside == alive || Time.time - _firstInsideAt >= BotSettings.DepartWaitSeconds)
                {
                    _entry.BeginDeparture();
                    _departAt = Time.time + DepartureDelaySeconds;
                }

                return;
            }

            if (Time.time < _departAt)
            {
                return;
            }

            _entry.Depart();
            foreach (PlayerBot bot in _bots)
            {
                if (bot.IsAlive && _entry.IsInside(bot.transform.position))
                {
                    bot.Escape();
                    EscapedCount++;
                }
            }

            Departed = true;
        }

        public bool HasOpenRole(PlayerBot bot)
        {
            foreach (TrainingMission mission in _missions)
            {
                foreach (TrainingRole role in mission.Roles)
                {
                    if (Time.time >= role.BlockedUntil && mission.IsOpen(role, bot))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // 동료가 이미 붙은 미션의 빈 역할을 먼저, 없으면 가장 가까운 열린 역할을 준다. 사람은 혼자 기다리는 동료에게 간다.
        public bool TryClaim(PlayerBot bot, out TrainingRole claimed)
        {
            claimed = null;
            float best = float.MaxValue;
            bool bestPartnered = false;
            foreach (TrainingMission mission in _missions)
            {
                bool partnered = HasOtherOwner(mission, bot);
                foreach (TrainingRole role in mission.Roles)
                {
                    float distance = (role.Position - bot.transform.position).sqrMagnitude;
                    bool better = partnered != bestPartnered ? partnered : distance < best;
                    if (better && Time.time >= role.BlockedUntil && mission.IsOpen(role, bot))
                    {
                        best = distance;
                        bestPartnered = partnered;
                        claimed = role;
                    }
                }
            }

            if (claimed == null)
            {
                return false;
            }

            claimed.Owner = bot;
            claimed.Waiting = false;
            Claims++;
            return true;
        }

        private static bool HasOtherOwner(TrainingMission mission, PlayerBot bot)
        {
            foreach (TrainingRole role in mission.Roles)
            {
                if (role.Owner != null && role.Owner != bot && !role.Done)
                {
                    return true;
                }
            }

            return false;
        }

        // 길이 막힌 자리를 찾는 진단. 판마다 앞 5건만 남긴다.
        public void LogStuck(TrainingRole role, Vector3 from, string stage)
        {
            if (StuckReleases >= 5)
            {
                return;
            }

            Debug.Log(
                $"[TrainingMatch] 길 막힘({stage}) {role.Mission.Name} 자리 {role.Position:F0} {_monsterSettings.FloorOf(role.Position) + 1}층 "
                    + $"← 봇 {from:F0} {_monsterSettings.FloorOf(from) + 1}층"
            );
        }

        public void Release(TrainingRole role, ReleaseReason reason)
        {
            switch (reason)
            {
                case ReleaseReason.Done:
                    RolesDone++;
                    break;
                case ReleaseReason.Stuck:
                    StuckReleases++;
                    role.BlockedUntil = Time.time + StuckRetrySeconds;
                    break;
                case ReleaseReason.Flee:
                    FleeReleases++;
                    break;
                case ReleaseReason.Wait:
                    WaitReleases++;
                    break;
            }

            role.Mission.Release(role);
        }

        // 시작 엘리베이터 안 자리. 탈출할 때 봇마다 자기 자리로 돌아간다.
        public Vector3 BoardingSpot(PlayerBot bot)
        {
            int index = Mathf.Max(0, _bots.IndexOf(bot));
            return _boarding[index % _boarding.Count];
        }

        public bool TryNearestBooth(Vector3 from, out Vector3 booth)
        {
            booth = from;
            float best = float.MaxValue;
            foreach (Vector3 candidate in _booths)
            {
                float distance = (candidate - from).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    booth = candidate;
                }
            }

            return best < float.MaxValue;
        }

        // 기획서 주기: 1인은 정보 → 실행 자리, 2인 이상은 실행 자리 → 가장 가까운 전화부스 경로 길이 기준.
        public float InfoPeriod(Vector3 info, Vector3 work)
        {
            int players = Mathf.Max(1, AliveBots);
            float travel =
                players >= 2 && TryNearestBooth(work, out Vector3 booth)
                    ? InfoExchange.PathLength(work, booth)
                    : InfoExchange.PathLength(info, work);
            float completion = Target > 0 ? CompletedCount / (float)Target : 0f;
            return _settings.InfoPeriod(travel, players, _settings.TimeLimitScale(completion));
        }

        public void Alarm(Vector3 at)
        {
            NoiseEvents.Emit(NoiseType.Alarm, at, _monsterSettings.FloorOf(at));
        }

        internal void ReportCompleted(TrainingMission mission)
        {
            CompletedCount++;
            Debug.Log($"[TrainingMatch] {mission.Name} 완료 ({CompletedCount}/{Target})");
            MonsterAgent agent = FindFirstObjectByType<MonsterAgent>();
            if (agent != null)
            {
                agent.OnMissionCompleted();
            }
            if (!GoalReached && CompletedCount >= Target)
            {
                ReachGoal();
            }
        }

        private void ReachGoal()
        {
            GoalReached = true;
            if (_entry != null)
            {
                _entry.Reopen();
            }
        }

        // MissionDirector.SpawnMissions와 같은 순서: 방 미션(유리 미로) 먼저, 그다음 자리마다 가중치로 종류를 고른다.
        private void PlaceMissions()
        {
            var spots = new List<Vector3>();
            foreach (Transform marker in SpawnMarkers.Find(Mission.SpawnMarkerName))
            {
                spots.Add(SpawnMarkers.Ground(marker.position));
            }

            Shuffle(spots);
            foreach (Transform marker in SpawnMarkers.Find("GlassMazeSpawnPoint"))
            {
                _missions.Add(
                    new HoldMission(
                        this,
                        "유리 미로",
                        SpawnMarkers.Ground(marker.position),
                        1,
                        BotSettings.MazeSeconds,
                        RoleNoise.None,
                        BotSettings.MistakeChance
                    )
                );
            }

            var counts = new Dictionary<MissionSettings.Entry, int>();
            int players = _bots.Count;
            while (_missions.Count < _settings.MaxMissionsFor(Difficulty) && spots.Count > 0)
            {
                Vector3 main = spots[0];
                spots.RemoveAt(0);
                MissionSettings.Entry entry = Pick(main, spots, counts, players);
                if (entry == null)
                {
                    continue;
                }

                counts[entry] = counts.TryGetValue(entry, out int count) ? count + 1 : 1;
                _missions.Add(Build(entry, main, spots));
            }
        }

        private MissionSettings.Entry Pick(
            Vector3 main,
            List<Vector3> spots,
            Dictionary<MissionSettings.Entry, int> counts,
            int players
        )
        {
            float total = 0f;
            foreach (MissionSettings.Entry entry in _settings.Missions)
            {
                if (IsEligible(entry, main, spots, counts, players))
                {
                    total += entry.Weight;
                }
            }

            float pick = Random.value * total;
            foreach (MissionSettings.Entry entry in _settings.Missions)
            {
                if (!IsEligible(entry, main, spots, counts, players))
                {
                    continue;
                }

                pick -= entry.Weight;
                if (pick < 0f)
                {
                    return entry;
                }
            }

            return null;
        }

        private bool IsEligible(
            MissionSettings.Entry entry,
            Vector3 main,
            List<Vector3> spots,
            Dictionary<MissionSettings.Entry, int> counts,
            int players
        )
        {
            if (
                entry.Prefab == null
                || entry.Weight <= 0f
                || players < entry.MinPlayers
                || (
                    entry.MaxPerGame > 0
                    && counts.TryGetValue(entry, out int count)
                    && count >= entry.MaxPerGame
                )
            )
            {
                return false;
            }

            switch (entry.Prefab.GetComponent<Mission>())
            {
                case ValveMission:
                case SecurityCodeMission:
                    return FindExtraSpot(main, spots, false) >= 0;
                case SynchronizedRestartMission:
                case SwitchboardMission:
                    return HasBoothNear(main) && FindExtraSpot(main, spots, true) >= 0;
                case RepairMission:
                case GeneratorMission:
                    return true;
                default:
                    return false;
            }
        }

        private TrainingMission Build(
            MissionSettings.Entry entry,
            Vector3 main,
            List<Vector3> spots
        )
        {
            switch (entry.Prefab.GetComponent<Mission>())
            {
                case RepairMission:
                    return new HoldMission(
                        this,
                        "일반 수리",
                        main,
                        2,
                        _settings.RepairHoldSeconds * 0.5f,
                        RoleNoise.Machine,
                        0f
                    );
                case ValveMission:
                    return BuildInfo(
                        "밸브",
                        main,
                        TakeExtraSpot(main, spots, false),
                        BotSettings.ValveWorkSeconds,
                        RoleNoise.Machine
                    );
                case SecurityCodeMission:
                    return BuildInfo(
                        "보안 코드",
                        main,
                        TakeExtraSpot(main, spots, false),
                        BotSettings.KeypadWorkSeconds,
                        RoleNoise.None
                    );
                case SynchronizedRestartMission:
                    return new SyncMission(
                        this,
                        "동시 재가동",
                        main,
                        TakeExtraSpot(main, spots, true)
                    );
                case SwitchboardMission:
                    return BuildSwitchboard(main, TakeExtraSpot(main, spots, true));
                default:
                    return new CollectMission(
                        this,
                        "발전기",
                        main,
                        PlaceParts(main),
                        GeneratorStartSeconds
                    );
            }
        }

        private TrainingMission BuildInfo(
            string name,
            Vector3 work,
            Vector3 info,
            float workSeconds,
            RoleNoise noise
        )
        {
            var mission = new InfoMission(this, name, workSeconds, noise);
            mission.AddSide(info, work);
            return mission;
        }

        // 교환기: 각 패널의 답은 상대 패널 쪽 전화부스 메모에 있다.
        private TrainingMission BuildSwitchboard(Vector3 first, Vector3 second)
        {
            var mission = new InfoMission(
                this,
                "교환기",
                BotSettings.SwitchboardWorkSeconds,
                RoleNoise.Machine
            );
            TryNearestBooth(first, out Vector3 firstBooth);
            TryNearestBooth(second, out Vector3 secondBooth);
            mission.AddSide(secondBooth, first);
            mission.AddSide(firstBooth, second);
            return mission;
        }

        private Vector3 TakeExtraSpot(Vector3 main, List<Vector3> spots, bool needsBooth)
        {
            int index = FindExtraSpot(main, spots, needsBooth);
            Vector3 extra = spots[index];
            spots.RemoveAt(index);
            return extra;
        }

        // 다른 층의 남은 자리. 전화부스 조건이 있으면 그것도 본다.
        private int FindExtraSpot(Vector3 main, List<Vector3> spots, bool needsBooth)
        {
            int mainFloor = _monsterSettings.FloorOf(main);
            for (int i = 0; i < spots.Count; i++)
            {
                if (
                    _monsterSettings.FloorOf(spots[i]) != mainFloor
                    && (!needsBooth || HasBoothNear(spots[i]))
                )
                {
                    return i;
                }
            }

            return -1;
        }

        private bool HasBoothNear(Vector3 position)
        {
            foreach (Vector3 booth in _booths)
            {
                Vector3 offset = booth - position;
                float vertical = Mathf.Abs(offset.y);
                offset.y = 0f;
                if (vertical < BoothMaxVertical && offset.magnitude <= BoothMaxHorizontal)
                {
                    return true;
                }
            }

            return false;
        }

        // 부품 자리: 발전기에서 15 m, 서로 8 m 떨어진 방 지점. 모자라면 거리 조건을 풀고 채운다(실제 GeneratorMission과 같음).
        private List<Vector3> PlaceParts(Vector3 generator)
        {
            // 발전기에서 걸어갈 수 있는 방만 후보다(실제 GeneratorMission의 경로 확인과 같음).
            var candidates = new List<Vector3>();
            var path = new UnityEngine.AI.NavMeshPath();
            foreach (MonsterWaypoint room in MonsterWaypoint.Active)
            {
                if (
                    UnityEngine.AI.NavMesh.CalculatePath(
                        generator,
                        room.Position,
                        UnityEngine.AI.NavMesh.AllAreas,
                        path
                    )
                    && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete
                )
                {
                    candidates.Add(room.Position);
                }
            }

            Shuffle(candidates);
            var parts = new List<Vector3>();
            for (int pass = 0; pass < 2 && parts.Count < PartCount; pass++)
            {
                bool strict = pass == 0;
                foreach (Vector3 candidate in candidates)
                {
                    if (parts.Count >= PartCount || parts.Contains(candidate))
                    {
                        continue;
                    }

                    if (strict && !IsFarEnough(candidate, generator, parts))
                    {
                        continue;
                    }

                    parts.Add(candidate);
                }
            }

            return parts;
        }

        private static bool IsFarEnough(Vector3 candidate, Vector3 generator, List<Vector3> parts)
        {
            if (Vector3.Distance(candidate, generator) < PartDistance)
            {
                return false;
            }

            foreach (Vector3 part in parts)
            {
                if (Vector3.Distance(candidate, part) < PartSpacing)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Shuffle(List<Vector3> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
