using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FactoryEscape.Audio;
using FactoryEscape.Missions;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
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
        private const int SchemaVersion = 2;
        private const string MonsterId = "m";

        private static readonly string[] _noiseNames = Enum.GetNames(typeof(NoiseType));
        private static readonly string[] _stateNames = Enum.GetNames(typeof(MonsterState));

        private readonly StringBuilder _lines = new StringBuilder(16 * 1024);
        private readonly Dictionary<MonsterTarget, Track> _tracks =
            new Dictionary<MonsterTarget, Track>();

        private MatchTelemetrySettings _settings;
        private MatchLogFile _file;
        private MonsterBrain _monster;
        private ElevatorSync _elevator;
        private MissionDirector _missions;
        private float _startTime;
        private float _nextSample;
        private float _nextFlush;
        private MonsterState _lastState;
        private bool _ended;

        private sealed class Track
        {
            public string Id;
            public bool WasAlive = true;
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
            Subscribe();
            _nextFlush = Time.time + _settings.FlushSeconds;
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
            EndLine();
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
                Flush();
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
                if (track.WasAlive && !alive)
                {
                    BeginEvent("death");
                    AppendText("who", track.Id);
                    EndLine();
                }

                track.WasAlive = alive;
                BeginPosition(track.Id, target.transform);
                AppendNumber("alive", alive ? 1 : 0);
                AppendNumber("light", target.IsFlashlightOn ? 1 : 0);
                EndLine();
            }

            BeginPosition(MonsterId, _monster.transform);
            AppendText("state", _stateNames[(int)_lastState]);
            AppendNumber("vent", _monster.IsInVent ? 1 : 0);
            if (_monster.Chased != null)
            {
                AppendText("target", TrackOf(_monster.Chased).Id);
            }

            EndLine();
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

        private void OnMissionsChanged()
        {
            BeginEvent("mission");
            AppendNumber("completed", _missions.Completed);
            AppendNumber("target", _missions.Target);
            var operators = _missions.LastOperators;
            if (operators.Count > 0)
            {
                _lines.Append(",\"by\":[");
                for (int i = 0; i < operators.Count; i++)
                {
                    if (i > 0)
                    {
                        _lines.Append(',');
                    }

                    _lines.Append('"').Append(SeatId(operators[i])).Append('"');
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

        private void End(string reason, ulong[] escaped)
        {
            _ended = true;
            Unsubscribe();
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
                };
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
