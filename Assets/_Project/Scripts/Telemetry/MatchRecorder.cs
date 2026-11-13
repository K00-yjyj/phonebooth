using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FactoryEscape.Audio;
using FactoryEscape.Hiding;
using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.Voice;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telemetry
{
    // 서버(호스트)에서 한 판의 플레이어·괴물 위치와 사건을 JSON Lines로 남긴다. 괴물 AI 학습·분석용.
    // 형식은 docs/development/match-telemetry.md. 좌표는 cm 정수, 시간은 판 시작 뒤 ms 정수다.
    // 프레임 부담을 줄이려고 숫자는 할당 없이 직접 쓰고, 줄은 메모리에 모았다가 몇 초마다 백그라운드로 넘긴다.
    // 닉네임·클라이언트 ID·음성은 남기지 않는다. 플레이어는 로비 자리 번호(p0~p3)로만 구분한다.
    public sealed class MatchRecorder : MonoBehaviour
    {
        private const int SchemaVersion = 6;

        // 플레이어 시점 판정. 시야 반각은 1인칭 카메라(세로 60°, 16:9 가로 약 90°)보다 조금 넓게 잡고, 눈 위치가 자기 콜라이더 안이라 조금 앞에서 쏜다.
        private const float SeeHalfAngle = 50f;
        private const float MonsterChestHeight = 1.2f;
        private const float ViewStartOffset = 0.5f;
        private const float AimDistance = 3f;
        private const string MonsterId = "m";
        private const float TileSize = 6f;
        private const float FloorHeight = 9f;
        private const float VisibilitySettleSeconds = 0.3f;

        private static readonly string[] _noiseNames = Enum.GetNames(typeof(NoiseType));
        private static readonly string[] _stateNames = Enum.GetNames(typeof(MonsterState));
        private static readonly string[] _boothStateNames = Enum.GetNames(typeof(BoothState));
        private static readonly string[] _itemNames = Enum.GetNames(typeof(ItemKind));

        private readonly StringBuilder _lines = new StringBuilder(16 * 1024);
        private readonly Dictionary<MonsterTarget, Track> _tracks =
            new Dictionary<MonsterTarget, Track>();
        private readonly Dictionary<ulong, string> _seatOfClient = new Dictionary<ulong, string>();
        private readonly Dictionary<Mission, string> _missionIds =
            new Dictionary<Mission, string>();
        private readonly Dictionary<InfoExchangeMission, double> _infoChanges =
            new Dictionary<InfoExchangeMission, double>();
        private readonly List<BoothTrack> _booths = new List<BoothTrack>();

        private MatchTelemetrySettings _settings;
        private MatchLogFile _file;
        private MonsterBrain _monster;
        private MonsterVision _vision;
        private MonsterVoiceMimic _mimic;
        private ElevatorSync _elevator;
        private MissionDirector _missions;
        private ProximityVoice _voice;
        private float _startTime;
        private float _nextSample;
        private float _nextFlush;
        private float _perfSince;
        private int _perfFrames;
        private MonsterTarget _lastVisible;
        private MonsterTarget _pendingVisible;
        private float _pendingSince;
        private readonly Dictionary<MonsterWaypoint, string> _waypointIds =
            new Dictionary<MonsterWaypoint, string>();
        private MonsterState _lastState;
        private int _loggedTarget = -1;
        private bool _ended;

        private sealed class Track
        {
            public string Id;
            public ulong ClientId = ulong.MaxValue;
            public PlayerHealth Health;
            public FirstPersonPlayerController Controller;
            public PlayerInputReporter Input;
            public bool WasAlive = true;
            public int Hits;
            public ulong Dragger = ulong.MaxValue;
            public bool HasLast;
            public Vector3 LastPosition;
            public float LastTime;
        }

        private sealed class BoothTrack
        {
            public TelephoneBooth Booth;
            public string Id;
            public BoothState State;
            public ulong Holder = TelephoneBooth.NoClient;
        }

        // 괴물을 스폰한 서버가 부른다. 설정이 없거나 꺼져 있으면 아무것도 하지 않는다.
        public static void Begin(MonsterBrain monster)
        {
            var settings = MatchTelemetrySettings.Load();
            if (settings == null || !settings.Enabled || monster == null)
            {
                return;
            }

            var recorder = new GameObject("[MatchRecorder]");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(
                recorder,
                monster.gameObject.scene
            );
            recorder.AddComponent<MatchRecorder>().Initialize(settings, monster);
        }

        private void Initialize(MatchTelemetrySettings settings, MonsterBrain monster)
        {
            _settings = settings;
            _monster = monster;
            _vision = monster.GetComponent<MonsterVision>();
            _mimic = monster.GetComponent<MonsterVoiceMimic>();
            _voice = FindAnyObjectByType<ProximityVoice>();
            _elevator = ElevatorSync.Instance;
            _missions = MissionDirector.Instance;
            _startTime = Time.time;
            _lastState = monster.State;

            string folder = MatchLogFile.Folder;
            Directory.CreateDirectory(folder);
            var seedSync = FindAnyObjectByType<MapSeedSync>();
            int seed = seedSync != null ? seedSync.Seed : 0;
            string name =
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                + "-"
                + seed;
            _file = new MatchLogFile(Path.Combine(folder, name + MatchLogFile.WritingExtension));

            WriteHeader(seed);
            WriteLayout();
            Subscribe();
            _nextFlush = Time.time + _settings.FlushSeconds;
            _perfSince = Time.realtimeSinceStartup;
        }

        private void WriteHeader(int seed)
        {
            _lines.Append("{\"type\":\"match\"");
            AppendNumber("schema", SchemaVersion);
            AppendNumber("seed", seed);
            AppendText("version", Application.version);
            AppendText("build", Application.buildGUID);
            AppendText("utc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
            AppendNumber("players", MonsterTarget.Active.Count);
            AppendNumber("difficulty", _missions != null ? _missions.Difficulty : -1);
            AppendText("monsterMode", _monster.UsesLearnedRoomChoice ? "Learned" : "Heuristic");

            // 성공해서 이어지는 단계들은 같은 runId를 가진다. round는 이번 게임에서 이미 성공한 단계 수.
            AppendText("runId", RoundContinuation.RunId);
            AppendNumber("round", RoundContinuation.CompletedRounds);
            EndLine();
        }

        // 판 시작 때 한 번. 맵 생성 코드가 바뀌어 같은 시드로 같은 맵이 안 나와도 방 단위로 분석할 수 있게 한다.
        // 방 크기는 PdaMapSource.ReadMap과 같은 방식(바닥 타일 범위)으로 읽는다.
        private void WriteLayout()
        {
            var root = GameObject.Find("GeneratedMap");
            if (root != null)
            {
                int id = 0;
                foreach (Transform placed in root.transform)
                {
                    var structure = placed.Find("Structure");
                    var points = placed.Find("Points");
                    if (structure == null || points == null)
                    {
                        continue;
                    }

                    float width = 0f;
                    float depth = 0f;
                    foreach (Transform tile in structure)
                    {
                        if (
                            tile.name.StartsWith("Floor Tile")
                            && Mathf.Abs(tile.localPosition.y) < 0.01f
                        )
                        {
                            width = Mathf.Max(width, tile.localPosition.x + TileSize);
                            depth = Mathf.Max(depth, tile.localPosition.z + TileSize);
                        }
                    }

                    if (width <= 0f)
                    {
                        continue;
                    }

                    int levels = 1;
                    foreach (Transform point in points)
                    {
                        levels = Mathf.Max(
                            levels,
                            Mathf.RoundToInt(point.localPosition.y / FloorHeight) + 1
                        );
                    }

                    Vector3 a = placed.position;
                    Vector3 b = placed.TransformPoint(new Vector3(width, 0f, depth));
                    BeginEvent("room");
                    AppendNumber("id", id++);
                    AppendText("name", placed.name);
                    AppendNumber("floor", Mathf.RoundToInt(a.y / FloorHeight));
                    AppendNumber("levels", levels);
                    AppendNumber("x0", Mathf.RoundToInt(Mathf.Min(a.x, b.x) * 100f));
                    AppendNumber("z0", Mathf.RoundToInt(Mathf.Min(a.z, b.z) * 100f));
                    AppendNumber("x1", Mathf.RoundToInt(Mathf.Max(a.x, b.x) * 100f));
                    AppendNumber("z1", Mathf.RoundToInt(Mathf.Max(a.z, b.z) * 100f));
                    EndLine();
                }
            }

            RecordNewFixtures();
        }

        // 괴물이 먼저 스폰되면 부스·미션은 그 뒤에 생긴다. 목록 수가 늘 때만 새로 생긴 것을 남긴다(판 중에는 늘지 않는다).
        private void RecordNewFixtures()
        {
            if (TelephoneBooth.All.Count > _booths.Count)
            {
                foreach (var booth in TelephoneBooth.All)
                {
                    if (IsTracked(booth))
                    {
                        continue;
                    }

                    var track = new BoothTrack
                    {
                        Booth = booth,
                        Id = "b" + _booths.Count,
                        State = booth.State,
                        Holder = booth.Holder,
                    };
                    _booths.Add(track);
                    BeginEvent("booth");
                    AppendText("id", track.Id);
                    AppendPosition(booth.transform.position);
                    EndLine();
                }
            }

            if (Mission.All.Count > _missionIds.Count)
            {
                foreach (var mission in Mission.All)
                {
                    if (_missionIds.ContainsKey(mission))
                    {
                        continue;
                    }

                    string id = "q" + _missionIds.Count;
                    _missionIds.Add(mission, id);
                    BeginEvent("placed");
                    AppendText("id", id);
                    AppendText("kind", mission.GetType().Name);
                    AppendPosition(mission.transform.position);
                    AppendNumber("floor", mission.Floor);
                    EndLine();
                    if (mission is InfoExchangeMission info)
                    {
                        _infoChanges.Add(info, -1d);
                    }
                }
            }
        }

        private bool IsTracked(TelephoneBooth booth)
        {
            for (int i = 0; i < _booths.Count; i++)
            {
                if (_booths[i].Booth == booth)
                {
                    return true;
                }
            }

            return false;
        }

        private void Subscribe()
        {
            NoiseEvents.Emitted += OnNoise;
            _monster.NoiseHeard += OnNoiseHeard;
            _monster.RoomChecked += OnRoomChecked;
            _monster.ChaseStarted += OnChaseStarted;
            _monster.TargetHit += OnTargetHit;
            _monster.TargetKilled += OnTargetKilled;
            _monster.VentEntered += OnVentEntered;
            _monster.VentExited += OnVentExited;
            if (_elevator != null)
            {
                _elevator.ResultsShown += OnResultsShown;
            }

            if (_missions != null)
            {
                _missions.CompletedChanged += OnMissionsChanged;
                _missions.MissionCompleted += OnMissionCompleted;
            }

            if (_mimic != null)
            {
                _mimic.Mimicked += OnMimicked;
            }

            _monster.PatrolChosen += OnPatrolChosen;
            if (_elevator != null)
            {
                _elevator.RequestAccepted += OnElevatorRequest;
            }

            Mission.Touched += OnMissionTouched;
            Mission.Failed += OnMissionFailed;
            Mission.Worked += OnMissionWorked;
            ItemPickup.PickedUp += OnPickedUp;
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientLeft;
            }
        }

        private void Unsubscribe()
        {
            NoiseEvents.Emitted -= OnNoise;
            if (_monster != null)
            {
                _monster.NoiseHeard -= OnNoiseHeard;
                _monster.RoomChecked -= OnRoomChecked;
                _monster.ChaseStarted -= OnChaseStarted;
                _monster.TargetHit -= OnTargetHit;
                _monster.TargetKilled -= OnTargetKilled;
                _monster.VentEntered -= OnVentEntered;
                _monster.VentExited -= OnVentExited;
            }

            if (_elevator != null)
            {
                _elevator.ResultsShown -= OnResultsShown;
            }

            if (_missions != null)
            {
                _missions.CompletedChanged -= OnMissionsChanged;
                _missions.MissionCompleted -= OnMissionCompleted;
            }

            if (_mimic != null)
            {
                _mimic.Mimicked -= OnMimicked;
            }

            if (_monster != null)
            {
                _monster.PatrolChosen -= OnPatrolChosen;
            }

            if (_elevator != null)
            {
                _elevator.RequestAccepted -= OnElevatorRequest;
            }

            Mission.Touched -= OnMissionTouched;
            Mission.Failed -= OnMissionFailed;
            Mission.Worked -= OnMissionWorked;
            ItemPickup.PickedUp -= OnPickedUp;
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientLeft;
            }
        }

        private void Update()
        {
            if (_ended)
            {
                return;
            }

            if (_monster == null)
            {
                End("aborted", Array.Empty<ulong>());
                return;
            }

            if (_monster.State != _lastState)
            {
                _lastState = _monster.State;
                BeginEvent("state");
                AppendText("state", _stateNames[(int)_lastState]);
                EndLine();
            }

            RecordNewFixtures();
            RecordBoothChanges();
            RecordInfoChanges();
            RecordVisibility();
            _perfFrames++;

            if (Time.time >= _nextSample)
            {
                bool chasing = _lastState == MonsterState.Chase;
                _nextSample =
                    Time.time
                    + (chasing ? _settings.ChaseSampleSeconds : _settings.IdleSampleSeconds);
                SamplePositions();
            }

            if (Time.time >= _nextFlush)
            {
                _nextFlush = Time.time + _settings.FlushSeconds;
                RecordPerformance();
                Flush();
            }
        }

        // 닫힌 캐비닛이나 드럼통 안에 있으면 hid에 종류를 남긴다(c 캐비닛, d 드럼통). 숨지 않았으면 키가 없다.
        // 사람이 언제 어디에 숨는지 보고 학습 봇의 숨는 행동을 만드는 데 쓴다(S15P31E107-578).
        private void AppendHiding(Vector3 position)
        {
            IHidingSpot spot = HidingSpots.Holding(position);
            if (spot != null && !spot.IsOpen)
            {
                AppendText("hid", spot is HidingBarrel ? "d" : "c");
            }
        }

        private void SamplePositions()
        {
            var targets = MonsterTarget.Active;
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                var track = TrackOf(target);
                bool alive = target.IsAlive;
                bool wasAlive = track.WasAlive;
                if (wasAlive && !alive)
                {
                    BeginEvent("death");
                    AppendText("who", track.Id);
                    EndLine();
                }
                else if (!wasAlive && alive)
                {
                    // 재세동기 부활. 체력 칸도 함께 줄지만 회복(heal)으로 세지 않는다.
                    BeginEvent("revive");
                    AppendText("who", track.Id);
                    EndLine();
                }

                track.WasAlive = alive;
                RecordHealthChanges(track, wasAlive && alive);
                BeginPosition(track.Id, target.transform);
                AppendNumber("alive", alive ? 1 : 0);
                AppendNumber("light", target.IsFlashlightOn ? 1 : 0);
                AppendNumber("crouch", target.IsCrouching ? 1 : 0);
                AppendNumber("booth", IsInAnyBooth(target.Position) ? 1 : 0);
                AppendHiding(target.Position);
                AppendMotion(track, target.transform.position);
                AppendView(track);
                AppendInput(track);
                if (track.ClientId != ulong.MaxValue)
                {
                    ulong client = track.ClientId;
                    AppendNumber("talk", _voice != null && _voice.IsSpeaking(client) ? 1 : 0);
                    AppendNumber(
                        "voice",
                        Mathf.RoundToInt(
                            _voice != null
                                ? _voice.TakeVoiceLevelDb(client)
                                : ProximityVoice.SilentDb
                        )
                    );
                    AppendNumber("hits", track.Health != null ? track.Health.Hits : 0);
                    AppendNumber("bat", BatteryCount(client));
                    AppendNumber(
                        "charge",
                        Flashlights.Instance != null
                            ? Mathf.RoundToInt(Flashlights.Instance.GetCharge(client) * 100f)
                            : -1
                    );
                }

                EndLine();
            }

            BeginPosition(MonsterId, _monster.transform);
            AppendText("state", _stateNames[(int)_lastState]);
            AppendNumber("vent", _monster.IsInVent ? 1 : 0);
            if (_vision != null)
            {
                AppendNumber("aware", Mathf.RoundToInt(_vision.Awareness * 100f));
            }
            if (_monster.Chased != null)
            {
                AppendText("target", TrackOf(_monster.Chased).Id);
            }

            EndLine();
        }

        private bool IsInAnyBooth(Vector3 position)
        {
            for (int i = 0; i < _booths.Count; i++)
            {
                if (_booths[i].Booth != null && _booths[i].Booth.IsInside(position))
                {
                    return true;
                }
            }

            return false;
        }

        private static int BatteryCount(ulong clientId)
        {
            var inventories = Inventories.Instance;
            if (inventories == null)
            {
                return -1;
            }

            int count = 0;
            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    inventories.TryGetSlot(clientId, slot, out var kind)
                    && kind == ItemKind.Battery
                )
                {
                    count++;
                }
            }

            return count;
        }

        // 부스는 판마다 몇 개뿐이라 매 프레임 상태만 비교한다. 수화기 들기·벨·통화·끊기가 모두 상태 변화로 남는다.
        private void RecordBoothChanges()
        {
            for (int i = 0; i < _booths.Count; i++)
            {
                var track = _booths[i];
                var booth = track.Booth;
                if (booth == null || (booth.State == track.State && booth.Holder == track.Holder))
                {
                    continue;
                }

                track.State = booth.State;
                track.Holder = booth.Holder;
                BeginEvent("phone");
                AppendText("booth", track.Id);
                AppendText("state", _boothStateNames[(int)track.State]);
                if (track.Holder != TelephoneBooth.NoClient)
                {
                    AppendText("who", SeatOf(track.Holder));
                }

                var peer = booth.Peer;
                if (
                    peer != null
                    && track.State != BoothState.OffHook
                    && track.State != BoothState.Idle
                )
                {
                    for (int j = 0; j < _booths.Count; j++)
                    {
                        if (_booths[j].Booth == peer)
                        {
                            AppendText("peer", _booths[j].Id);
                            break;
                        }
                    }
                }

                EndLine();
            }
        }

        // 정보가 바뀔 때마다 그때 계산된 주기를 남긴다. 실제 플레이에서 주기가 짧은지 검증하는 데 쓴다.
        private void RecordInfoChanges()
        {
            foreach (var mission in _missionIds.Keys)
            {
                if (
                    mission is not InfoExchangeMission info
                    || info.IsCompleted
                    || !_infoChanges.TryGetValue(info, out double last)
                    || info.NextChange == last
                )
                {
                    continue;
                }

                _infoChanges[info] = info.NextChange;

                // 첫 정보가 정해지기 전(주기 0)은 남기지 않는다.
                if (info.Period <= 0f)
                {
                    continue;
                }

                BeginEvent("info");
                AppendText("mission", _missionIds[info]);
                AppendNumber("period", Mathf.RoundToInt(info.Period * 1000f));
                EndLine();
            }
        }

        private void OnMissionTouched(Mission mission, ulong clientId)
        {
            BeginEvent("touch");
            AppendText("mission", MissionId(mission));
            AppendText("who", SeatOf(clientId));
            EndLine();
        }

        private void OnMissionFailed(Mission mission)
        {
            BeginEvent("fail");
            AppendText("mission", MissionId(mission));
            EndLine();
        }

        // 서버가 검증한 조작 단계(schema 6). 어떤 미션을 누가 어디까지 했는지 봇 학습용으로 남긴다.
        private void OnMissionWorked(Mission mission, ulong clientId, string step, int value)
        {
            BeginEvent("work");
            AppendText("mission", MissionId(mission));
            AppendText("who", SeatOf(clientId));
            AppendText("step", step);
            AppendNumber("value", value);
            EndLine();
        }

        // 이동 속도(cm/s)·시선 pitch·달리기. 호스트가 보는 동기화 상태라 클라이언트 입력 그 자체는 아니지만 방향·달리기 판단에 쓸 수 있다.
        private void AppendMotion(Track track, Vector3 position)
        {
            float now = Time.time;
            if (track.HasLast && now > track.LastTime)
            {
                Vector3 velocity = (position - track.LastPosition) / (now - track.LastTime);
                AppendNumber("vx", Mathf.RoundToInt(velocity.x * 100f));
                AppendNumber("vy", Mathf.RoundToInt(velocity.y * 100f));
                AppendNumber("vz", Mathf.RoundToInt(velocity.z * 100f));
            }

            track.LastPosition = position;
            track.LastTime = now;
            track.HasLast = true;
            if (track.Controller != null)
            {
                AppendNumber("pitch", Mathf.RoundToInt(track.Controller.AimPitch));
                AppendNumber("run", track.Controller.IsRunningSynced ? 1 : 0);
            }
        }

        // 그 사람 시점에서 괴물이 보이는지(sees)와 바라보는 장치·부스(aim). 동기화된 pitch가 적용된 카메라 피벗에서 쏜다.
        private void AppendView(Track track)
        {
            Transform pivot =
                track.Controller != null ? track.Controller.FlashlightAimTransform : null;
            if (pivot == null)
            {
                return;
            }

            Vector3 origin = pivot.position;
            Vector3 toMonster =
                _monster.transform.position + Vector3.up * MonsterChestHeight - origin;
            bool sees = false;
            if (Vector3.Angle(pivot.forward, toMonster) <= SeeHalfAngle)
            {
                Vector3 start = origin + toMonster.normalized * ViewStartOffset;
                sees =
                    !Physics.Linecast(
                        start,
                        origin + toMonster,
                        out RaycastHit block,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    ) || block.transform.IsChildOf(_monster.transform);
            }

            AppendNumber("sees", sees ? 1 : 0);
            if (
                !Physics.Raycast(
                    origin + pivot.forward * ViewStartOffset,
                    pivot.forward,
                    out RaycastHit hit,
                    AimDistance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                return;
            }

            var mission = hit.collider.GetComponentInParent<Mission>();
            if (mission != null)
            {
                AppendText("aim", MissionId(mission));
                return;
            }

            string boothId = BoothId(hit.collider.GetComponentInParent<TelephoneBooth>());
            if (boothId != null)
            {
                AppendText("aim", boothId);
            }
        }

        // 플레이어 본인이 보낸 입력 샘플(PlayerInputReporter). 호스트가 모르는 키·PDA·로컬 조준이다. 2초 안의 것만 쓴다.
        private void AppendInput(Track track)
        {
            if (track.Input == null || !track.Input.TryGetRecent(out var sample))
            {
                return;
            }

            AppendNumber("ix", sample.MoveX);
            AppendNumber("iz", sample.MoveZ);
            AppendNumber("keys", (int)sample.Keys);
            if (
                sample.LookObjectId == 0
                || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(
                    sample.LookObjectId,
                    out var looked
                )
            )
            {
                return;
            }

            var mission = looked.GetComponentInParent<Mission>();
            if (mission != null)
            {
                AppendText("look", MissionId(mission));
                return;
            }

            string boothId = BoothId(looked.GetComponentInParent<TelephoneBooth>());
            if (boothId != null)
            {
                AppendText("look", boothId);
            }
        }

        private string BoothId(TelephoneBooth booth)
        {
            if (booth == null)
            {
                return null;
            }

            for (int i = 0; i < _booths.Count; i++)
            {
                if (_booths[i].Booth == booth)
                {
                    return _booths[i].Id;
                }
            }

            return null;
        }

        private void OnPickedUp(ulong clientId, ItemKind kind)
        {
            BeginEvent("pickup");
            AppendText("who", SeatOf(clientId));
            AppendText("item", _itemNames[(int)kind]);
            EndLine();
        }

        // 피격 수가 계속 살아 있는 동안 줄면 회복 아이템을 쓴 것이다(부활한 순간은 제외). 시체는 누가 끌기 시작하고 놓는지 남긴다.
        private void RecordHealthChanges(Track track, bool stayedAlive)
        {
            var health = track.Health;
            if (health == null)
            {
                return;
            }

            if (stayedAlive && health.Hits < track.Hits)
            {
                BeginEvent("heal");
                AppendText("who", track.Id);
                EndLine();
            }

            track.Hits = health.Hits;
            ulong dragger = health.DraggerClientId;
            if (dragger == track.Dragger)
            {
                return;
            }

            BeginEvent(dragger == ulong.MaxValue ? "drop" : "drag");
            AppendText("who", track.Id);
            AppendText("by", SeatOf(dragger == ulong.MaxValue ? track.Dragger : dragger));
            EndLine();
            track.Dragger = dragger;
        }

        // 시야는 매 프레임 바뀔 수 있어 보인 대상이 바뀐 순간만 남긴다.
        // 시야 끝·벽 모서리에서는 매 프레임 보였다 안 보였다 해서, 같은 대상이 VisibilitySettleSeconds 동안 이어져야 바뀐 것으로 친다.
        // 그래서 seen·unseen의 t는 실제 순간보다 그만큼 늦다.
        private void RecordVisibility()
        {
            if (_vision == null)
            {
                return;
            }

            var visible = _vision.Visible;
            if (visible != _pendingVisible)
            {
                _pendingVisible = visible;
                _pendingSince = Time.time;
            }

            if (
                _pendingVisible == _lastVisible
                || Time.time - _pendingSince < VisibilitySettleSeconds
            )
            {
                return;
            }

            if (_lastVisible != null)
            {
                BeginEvent("unseen");
                AppendText("who", TrackOf(_lastVisible).Id);
                EndLine();
            }

            _lastVisible = _pendingVisible;
            if (_lastVisible != null)
            {
                BeginEvent("seen");
                AppendText("who", TrackOf(_lastVisible).Id);
                AppendNumber("dist", Mathf.RoundToInt(_vision.VisibleDistance * 100f));
                EndLine();
            }
        }

        // flush 간격마다 호스트 평균 FPS와 플레이어별 왕복 지연(ms). 호스트 자신은 0이라 빼고 쓴다.
        private void RecordPerformance()
        {
            float now = Time.realtimeSinceStartup;
            float elapsed = now - _perfSince;
            if (elapsed <= 0f)
            {
                return;
            }

            BeginEvent("perf");
            AppendNumber("fps", Mathf.RoundToInt(_perfFrames / elapsed));
            _perfFrames = 0;
            _perfSince = now;
            var network = NetworkManager.Singleton;
            if (network != null && network.IsServer)
            {
                _lines.Append(",\"rtt\":{");
                bool first = true;
                foreach (ulong clientId in network.ConnectedClientsIds)
                {
                    if (clientId == network.LocalClientId)
                    {
                        continue;
                    }

                    if (!first)
                    {
                        _lines.Append(',');
                    }

                    first = false;
                    _lines.Append('"').Append(SeatOf(clientId)).Append("\":");
                    AppendInt((int)network.NetworkConfig.NetworkTransport.GetCurrentRtt(clientId));
                }

                _lines.Append('}');
            }

            EndLine();
        }

        // 순찰 지점은 이름이 모두 같아 처음 나올 때 ID와 위치를 한 번 남기고, 결정에는 ID만 쓴다.
        private string WaypointId(MonsterWaypoint waypoint)
        {
            if (waypoint == null)
            {
                return "w?";
            }

            if (!_waypointIds.TryGetValue(waypoint, out string id))
            {
                id = "w" + _waypointIds.Count;
                _waypointIds.Add(waypoint, id);
                BeginEvent("waypoint");
                AppendText("id", id);
                AppendPosition(waypoint.Position);
                EndLine();
            }

            return id;
        }

        private void OnPatrolChosen(string mode, PatrolChoice choice)
        {
            // 후보·고른 방의 ID를 먼저 정해 waypoint 줄이 patrol 줄보다 앞에 오게 한다.
            var options = _monster.PatrolCandidates;
            for (int i = 0; i < options.Count; i++)
            {
                WaypointId(options[i]);
            }

            string room = WaypointId(choice.Room);
            BeginEvent("patrol");
            AppendText("mode", mode);
            AppendText("room", room);
            AppendNumber("ambush", Mathf.RoundToInt(choice.AmbushSeconds * 1000f));
            AppendNumber("mimic", choice.MimicVoice ? 1 : 0);
            AppendText("vent", choice.Vent.ToString());
            _lines.Append(",\"options\":[");
            for (int i = 0; i < options.Count; i++)
            {
                if (i > 0)
                {
                    _lines.Append(',');
                }

                _lines.Append('"').Append(_waypointIds[options[i]]).Append('"');
            }

            _lines.Append(']');
            EndLine();
        }

        private void OnElevatorRequest(string kind, ulong clientId, int floor)
        {
            BeginEvent("elevator");
            AppendText("kind", kind);
            AppendText("who", SeatOf(clientId));
            if (floor >= 0)
            {
                AppendNumber("floor", floor);
            }

            EndLine();
        }

        private void OnMimicked(ulong clientId)
        {
            BeginEvent("mimic");
            AppendText("who", SeatOf(clientId));
            EndLine();
        }

        private void OnClientLeft(ulong clientId)
        {
            BeginEvent("leave");
            AppendText("who", SeatOf(clientId));
            EndLine();
        }

        private string MissionId(Mission mission)
        {
            return mission != null && _missionIds.TryGetValue(mission, out string id) ? id : "q?";
        }

        // 나간 사람은 자리 번호가 지워질 수 있어 위치 기록 때 본 번호를 먼저 쓴다.
        private string SeatOf(ulong clientId)
        {
            return _seatOfClient.TryGetValue(clientId, out string id) ? id : SeatId(clientId);
        }

        private void OnNoise(NoiseEvent noise)
        {
            BeginEvent("noise");
            AppendText("kind", _noiseNames[(int)noise.Type]);
            AppendPosition(noise.Position);
            AppendNumber("floor", noise.Floor);
            EndLine();
        }

        private void OnNoiseHeard(MonsterWaypoint room)
        {
            RoomEvent("heard", room);
        }

        private void OnRoomChecked(MonsterWaypoint room)
        {
            RoomEvent("checked", room);
        }

        // 순찰 지점 오브젝트 이름은 모두 같아서, 방은 그 지점의 위치로 구분한다.
        private void RoomEvent(string type, MonsterWaypoint room)
        {
            BeginEvent(type);
            if (room != null)
            {
                AppendPosition(room.transform.position);
            }

            EndLine();
        }

        private void OnChaseStarted()
        {
            TargetEvent("chase");
        }

        private void OnTargetHit()
        {
            TargetEvent("hit");
        }

        private void OnTargetKilled()
        {
            TargetEvent("kill");
        }

        private void TargetEvent(string type)
        {
            BeginEvent(type);
            if (_monster.Chased != null)
            {
                AppendText("target", TrackOf(_monster.Chased).Id);
            }

            EndLine();
        }

        private void OnVentEntered(MonsterVent vent)
        {
            BeginEvent("vent");
            AppendNumber("in", 1);
            EndLine();
        }

        private void OnVentExited(MonsterVent vent)
        {
            BeginEvent("vent");
            AppendNumber("in", 0);
            EndLine();
        }

        // 완료 수가 바뀐 알림은 OnMissionCompleted가 완료자와 함께 남기므로 여기서는 목표가 바뀔 때만 쓴다.
        private void OnMissionsChanged()
        {
            if (_missions.Target == _loggedTarget)
            {
                return;
            }

            _loggedTarget = _missions.Target;
            BeginEvent("mission");
            AppendNumber("completed", _missions.Completed);
            AppendNumber("target", _missions.Target);
            EndLine();
        }

        private void OnMissionCompleted(Mission mission, IReadOnlyList<ulong> operators)
        {
            BeginEvent("mission");
            AppendNumber("completed", _missions.Completed);
            AppendNumber("target", _missions.Target);
            AppendText("mission", MissionId(mission));
            if (operators.Count > 0)
            {
                _lines.Append(",\"by\":[");
                for (int i = 0; i < operators.Count; i++)
                {
                    if (i > 0)
                    {
                        _lines.Append(',');
                    }

                    _lines.Append('"').Append(SeatOf(operators[i])).Append('"');
                }

                _lines.Append(']');
            }

            EndLine();
        }

        private void OnResultsShown(ulong[] escaped, bool departed)
        {
            string reason;
            if (escaped.Length > 0)
            {
                reason = "escaped";
            }
            else
            {
                reason = departed ? "departedEmpty" : "allDead";
            }

            End(reason, escaped);
        }

        private void OnDestroy()
        {
            if (!_ended && _file != null)
            {
                End("aborted", Array.Empty<ulong>());
            }
        }

        // 괴물이 이번 판에서 플레이어마다 기억한 것을 한 줄씩 남긴다(S15P31E107-579). 사람들의 성향 분포를 모으는 데 쓴다.
        // 괴물 오브젝트가 먼저 사라졌어도 기억은 일반 객체라 읽을 수 있다. 위치 샘플이 한 번도 없던 대상은 건너뛴다.
        private void WriteMonsterMemory()
        {
            if (ReferenceEquals(_monster, null))
            {
                return;
            }

            MonsterPlayerMemory memory = _monster.PlayerMemory;
            foreach (MonsterTarget target in memory.Known)
            {
                if (!_tracks.TryGetValue(target, out var track))
                {
                    continue;
                }

                MonsterPlayerMemory.Record record = memory.Of(target);
                BeginEvent("memory");
                AppendText("who", track.Id);
                AppendNumber("chases", record.Chases);
                AppendNumber("hits", record.Hits);
                AppendNumber("hidC", record.HidCabinet);
                AppendNumber("hidD", record.HidBarrel);
                AppendNumber("hidB", record.HidBooth);
                AppendNumber("vanished", record.VanishedNearHideout);
                AppendNumber("escOther", record.EscapedOtherFloor);
                AppendNumber("escMate", record.EscapedToMate);
                AppendNumber("escSame", record.EscapedSameFloor);
                AppendNumber("seen", Mathf.RoundToInt(record.SeenSeconds * 1000f));
                AppendNumber("run", Mathf.RoundToInt(record.RunSeconds * 1000f));
                AppendNumber("alone", Mathf.RoundToInt(record.AloneSeconds * 1000f));
                EndLine();
            }
        }

        private void End(string reason, ulong[] escaped)
        {
            _ended = true;
            Unsubscribe();
            WriteMonsterMemory();
            BeginEvent("end");
            AppendText("reason", reason);
            _lines.Append(",\"escaped\":[");
            for (int i = 0; i < escaped.Length; i++)
            {
                if (i > 0)
                {
                    _lines.Append(',');
                }

                _lines.Append('"').Append(SeatId(escaped[i])).Append('"');
            }

            _lines.Append(']');
            EndLine();
            Flush();

            // 압축이 끝나면 메인 스레드에서 업로드 대기열에 넣는다. 업로더는 정적이라 씬이 바뀌어도 이어진다.
            _file
                .Finish()
                .ContinueWith(
                    task =>
                    {
                        if (task.Result != null)
                        {
                            MatchLogUploader.Enqueue(task.Result);
                        }
                    },
                    TaskScheduler.FromCurrentSynchronizationContext()
                );
        }

        private void Flush()
        {
            if (_lines.Length == 0)
            {
                return;
            }

            _file.Append(_lines.ToString());
            _lines.Clear();
        }

        private Track TrackOf(MonsterTarget target)
        {
            if (!_tracks.TryGetValue(target, out var track))
            {
                var networkObject = target.GetComponent<NetworkObject>();
                track = new Track
                {
                    Id =
                        networkObject != null
                            ? SeatId(networkObject.OwnerClientId)
                            : "x" + _tracks.Count,
                    Health = target.GetComponent<PlayerHealth>(),
                    Controller = target.GetComponent<FirstPersonPlayerController>(),
                    Input = target.GetComponent<PlayerInputReporter>(),
                };
                if (networkObject != null)
                {
                    track.ClientId = networkObject.OwnerClientId;
                    _seatOfClient[track.ClientId] = track.Id;
                }

                if (track.Health != null)
                {
                    track.Hits = track.Health.Hits;
                }

                _tracks.Add(target, track);
            }

            return track;
        }

        private static string SeatId(ulong clientId)
        {
            return PlayerSpawner.TryGetSeat(clientId, out int seat) ? "p" + seat : "p?";
        }

        private void BeginEvent(string type)
        {
            _lines.Append("{\"t\":");
            AppendInt(Mathf.RoundToInt((Time.time - _startTime) * 1000f));
            AppendText("type", type);
        }

        private void BeginPosition(string id, Transform subject)
        {
            BeginEvent("pos");
            AppendText("who", id);
            AppendPosition(subject.position);
            AppendNumber("yaw", Mathf.RoundToInt(subject.eulerAngles.y));
        }

        private void AppendPosition(Vector3 position)
        {
            AppendNumber("x", Mathf.RoundToInt(position.x * 100f));
            AppendNumber("y", Mathf.RoundToInt(position.y * 100f));
            AppendNumber("z", Mathf.RoundToInt(position.z * 100f));
        }

        private void AppendNumber(string key, int value)
        {
            _lines.Append(",\"").Append(key).Append("\":");
            AppendInt(value);
        }

        private void AppendText(string key, string value)
        {
            _lines.Append(",\"").Append(key).Append("\":\"").Append(value).Append('"');
        }

        private void EndLine()
        {
            _lines.Append("}\n");
        }

        // StringBuilder.Append(int)는 런타임에 따라 문자열을 할당하므로 자릿수를 직접 쓴다.
        private void AppendInt(int value)
        {
            long remaining = value;
            if (remaining < 0)
            {
                _lines.Append('-');
                remaining = -remaining;
            }

            int start = _lines.Length;
            do
            {
                _lines.Append((char)('0' + (int)(remaining % 10)));
                remaining /= 10;
            } while (remaining > 0);

            for (int left = start, right = _lines.Length - 1; left < right; left++, right--)
            {
                char swap = _lines[left];
                _lines[left] = _lines[right];
                _lines[right] = swap;
            }
        }
    }
}
