using System;
using System.Globalization;
using System.IO;
using FactoryEscape.Monster;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // VentTest 검증용. 괴물 오브젝트에 직접 붙여 쓰고 씬이나 프리팹에는 저장하지 않는다.
    // 상태가 바뀐 순간만 남긴다. 매 프레임 로그는 Console을 덮어 원인을 못 찾게 만든다.
    [DisallowMultipleComponent]
    public sealed class VentTravelProbe : MonoBehaviour
    {
        private const string OutputFolder = "outputs/review/vent-travel";

        // 같은 오류가 계속 나도 Console에는 이 횟수까지만 찍고 집계만 계속한다.
        private const int MaxErrorLogs = 10;

        [SerializeField]
        private VentPlacementGenerator _generator;

        [SerializeField]
        private float _sampleInterval = 0.1f;

        // 환풍구에서 나온 뒤 이 시간 안에 이만큼 움직이지 않으면 순찰 복귀 실패로 본다.
        [SerializeField]
        private float _patrolResumeTimeout = 5f;

        [SerializeField]
        private float _patrolResumeDistance = 0.5f;

        [SerializeField]
        private float _summaryInterval = 60f;

        [SerializeField]
        private bool _writeCsv = true;

        private MonsterBrain _brain;
        private NavMeshAgent _agent;
        private string _csvPath;
        private int _seed;

        private float _startTime;
        private float _nextSample;
        private float _nextSummary;

        private MonsterState _lastState;
        private bool _lastInVent;
        private int _lastFloor;
        private bool _lastOnNavMesh = true;
        private NavMeshPathStatus _lastPathStatus = NavMeshPathStatus.PathComplete;

        private int _ascents;
        private int _descents;
        private int _roundTrips;

        // 직전 층 이동 방향(+1 상승, -1 하강, 0 아직 없음). 방향이 뒤집히면 왕복 1회로 센다.
        private int _lastFloorDirection;

        // Play 종료 시점에는 NavMesh와 Agent가 이미 해체돼 다시 재면 거짓값이 나온다.
        // 그래서 Play 중 마지막 측정치를 들고 있다가 final 행에 그대로 쓴다.
        private float _csvElapsed;
        private Vector3 _csvPosition;
        private string _csvState = "-";
        private int _csvFloor;
        private bool _csvInVent;
        private string _csvOnNavMesh = "n/a";
        private string _csvPathStatus = "n/a";

        private int _navMeshLost;
        private int _pathIncomplete;
        private int _patrolResumeFailed;
        private int _errorLogs;

        private bool _watchingResume;
        private float _resumeDeadline;
        private Vector3 _resumeOrigin;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _agent = GetComponent<NavMeshAgent>();
            if (_brain == null || _agent == null)
            {
                Debug.LogError(
                    "[VentProbe] MonsterBrain과 NavMeshAgent가 있는 괴물에 붙이세요.",
                    this
                );
                enabled = false;
            }
        }

        private void Start()
        {
            if (_generator == null)
            {
                _generator = FindFirstObjectByType<VentPlacementGenerator>();
            }

            _seed = _generator != null ? _generator.Seed : 0;
            _startTime = Time.time;
            _nextSummary = Time.time + _summaryInterval;
            _lastState = _brain.State;
            _lastInVent = _brain.IsInVent;
            _lastFloor = _brain.Floor;
            _lastOnNavMesh = _agent.enabled && _agent.isOnNavMesh;

            if (_writeCsv)
            {
                _csvPath = CreateCsv();
            }

            string report =
                _generator != null ? _generator.LastReport : "생성기를 찾지 못했습니다.";
            Record(
                "start",
                $"환풍구 {MonsterVent.Active.Count}개 / {report?.Replace('\n', ' ')}",
                LogKind.Info
            );
        }

        private void OnDisable()
        {
            // Awake에서 비활성화했거나 Play 종료로 괴물이 먼저 파괴되면 읽을 상태가 없다.
            if (_brain == null || _agent == null)
            {
                return;
            }

            WriteFinalSummary();
        }

        private void Update()
        {
            if (Time.time < _nextSample)
            {
                return;
            }

            _nextSample = Time.time + _sampleInterval;
            CacheState();
            TrackMonsterState();
            TrackNavMesh();
            TrackPatrolResume();

            if (Time.time >= _nextSummary)
            {
                _nextSummary = Time.time + _summaryInterval;
                WriteSummary("summary");
            }
        }

        private void TrackMonsterState()
        {
            MonsterState state = _brain.State;
            if (state != _lastState)
            {
                Record("state", $"{_lastState} -> {state}", LogKind.Info);
                _lastState = state;
            }

            bool inVent = _brain.IsInVent;
            if (inVent != _lastInVent)
            {
                if (inVent)
                {
                    Record("vent_enter", "환풍구 진입", LogKind.Info);
                }
                else
                {
                    Record("vent_exit", "환풍구 탈출", LogKind.Info);
                    _watchingResume = true;
                    _resumeDeadline = Time.time + _patrolResumeTimeout;
                    _resumeOrigin = transform.position;
                }

                _lastInVent = inVent;
            }

            int floor = _brain.Floor;
            if (floor != _lastFloor)
            {
                // 올라갔다 내려오든, 내려갔다 올라오든 방향이 뒤집히면 왕복 1회다.
                // 상승·하강 횟수를 더하지 않고 실제 이동 순서로만 센다.
                int direction = floor > _lastFloor ? 1 : -1;
                if (direction > 0)
                {
                    _ascents++;
                }
                else
                {
                    _descents++;
                }

                if (_lastFloorDirection != 0 && direction != _lastFloorDirection)
                {
                    _roundTrips++;
                }

                _lastFloorDirection = direction;

                Record("floor", $"{_lastFloor}층 -> {floor}층", LogKind.Info);
                _lastFloor = floor;
            }
        }

        // 환풍구 안에서는 MonsterBrain이 Agent를 꺼 두므로 그때는 NavMesh 상태를 판정하지 않는다.
        private void TrackNavMesh()
        {
            if (!_agent.enabled || _brain.IsInVent)
            {
                return;
            }

            bool onNavMesh = _agent.isOnNavMesh;
            if (onNavMesh != _lastOnNavMesh)
            {
                if (onNavMesh)
                {
                    Record("navmesh_ok", "NavMesh 위로 복귀", LogKind.Info);
                }
                else
                {
                    _navMeshLost++;
                    Record("navmesh_lost", "Agent가 NavMesh 밖입니다", LogKind.Error);
                }

                _lastOnNavMesh = onNavMesh;
            }

            if (!onNavMesh || _agent.pathPending)
            {
                return;
            }

            NavMeshPathStatus status = _agent.pathStatus;
            if (status == _lastPathStatus)
            {
                return;
            }

            if (status == NavMeshPathStatus.PathComplete)
            {
                Record("path_ok", "경로 완전", LogKind.Info);
            }
            else
            {
                _pathIncomplete++;
                Record("path_incomplete", status.ToString(), LogKind.Warning);
            }

            _lastPathStatus = status;
        }

        private void TrackPatrolResume()
        {
            if (!_watchingResume)
            {
                return;
            }

            float moved = Vector3.Distance(transform.position, _resumeOrigin);
            if (moved >= _patrolResumeDistance)
            {
                _watchingResume = false;
                Record(
                    "patrol_resumed",
                    $"{moved.ToString("0.00", Invariant)}m 이동",
                    LogKind.Info
                );
                return;
            }

            if (Time.time < _resumeDeadline)
            {
                return;
            }

            _watchingResume = false;
            _patrolResumeFailed++;
            Record(
                "patrol_resume_failed",
                $"{_patrolResumeTimeout.ToString("0.#", Invariant)}초 동안 "
                    + $"{moved.ToString("0.00", Invariant)}m만 이동",
                LogKind.Error
            );
        }

        private void WriteSummary(string kind)
        {
            Record(
                kind,
                SummaryText(),
                _navMeshLost + _patrolResumeFailed > 0 ? LogKind.Warning : LogKind.Info
            );
        }

        // 종료 행은 값을 새로 재지 않는다. NavMesh와 Agent가 이미 해체된 뒤라 거짓값이 나온다.
        // Play 중 마지막 측정치를 그대로 쓰고, 재측정이 아니라는 점을 detail에 남긴다.
        private void WriteFinalSummary()
        {
            string detail =
                "Play 종료. 아래 상태값은 종료 직전 마지막 측정치이며 종료 시점 재측정이 아니다. "
                + SummaryText();
            Debug.Log(
                $"[VentProbe] {_csvElapsed.ToString("0.0", Invariant)}s final | {detail}",
                this
            );
            AppendCsv("final", detail);
        }

        private string SummaryText()
        {
            return $"왕복(방향 전환) {_roundTrips}회 (상승 {_ascents}, 하강 {_descents}) / "
                + $"NavMesh 이탈 {_navMeshLost} / 경로 불완전 {_pathIncomplete} / "
                + $"순찰 복귀 실패 {_patrolResumeFailed}";
        }

        // CSV에 쓸 값을 Play 중에만 측정해 둔다.
        private void CacheState()
        {
            _csvElapsed = Time.time - _startTime;
            _csvPosition = transform.position;
            _csvState = _brain.State.ToString();
            _csvFloor = _brain.Floor;
            _csvInVent = _brain.IsInVent;

            bool agentReady = _agent.enabled && !_csvInVent;
            _csvOnNavMesh = agentReady ? _agent.isOnNavMesh.ToString() : "n/a";
            _csvPathStatus =
                agentReady && _agent.isOnNavMesh && !_agent.pathPending
                    ? _agent.pathStatus.ToString()
                    : "n/a";
        }

        private enum LogKind
        {
            Info,
            Warning,
            Error,
        }

        private static CultureInfo Invariant => CultureInfo.InvariantCulture;

        private void Record(string eventName, string detail, LogKind kind)
        {
            CacheState();

            string message =
                $"[VentProbe] {_csvElapsed.ToString("0.0", Invariant)}s {eventName} | "
                + $"{_csvState} F{_csvFloor} vent={_csvInVent} "
                + $"onNavMesh={_csvOnNavMesh} path={_csvPathStatus} | {detail}";

            if (kind == LogKind.Error && _errorLogs < MaxErrorLogs)
            {
                _errorLogs++;
                Debug.LogError(message, this);
                if (_errorLogs == MaxErrorLogs)
                {
                    Debug.LogWarning(
                        "[VentProbe] 오류 로그는 여기까지만 찍고 집계만 계속합니다.",
                        this
                    );
                }
            }
            else if (kind == LogKind.Warning)
            {
                Debug.LogWarning(message, this);
            }
            else if (kind == LogKind.Info)
            {
                Debug.Log(message, this);
            }

            AppendCsv(eventName, detail);
        }

        private void AppendCsv(string eventName, string detail)
        {
            if (string.IsNullOrEmpty(_csvPath))
            {
                return;
            }

            string line = string.Join(
                ",",
                _csvElapsed.ToString("0.00", Invariant),
                _seed.ToString(Invariant),
                eventName,
                _csvState,
                _csvFloor.ToString(Invariant),
                _csvInVent ? "1" : "0",
                _csvOnNavMesh,
                _csvPathStatus,
                _csvPosition.x.ToString("0.00", Invariant),
                _csvPosition.y.ToString("0.00", Invariant),
                _csvPosition.z.ToString("0.00", Invariant),
                _ascents.ToString(Invariant),
                _descents.ToString(Invariant),
                _roundTrips.ToString(Invariant),
                Quote(detail)
            );

            try
            {
                File.AppendAllText(_csvPath, line + Environment.NewLine);
            }
            catch (IOException exception)
            {
                _csvPath = null;
                Debug.LogWarning($"[VentProbe] CSV 기록을 멈춥니다: {exception.Message}", this);
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private string CreateCsv()
        {
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string folder = Path.Combine(projectRoot, OutputFolder);
                Directory.CreateDirectory(folder);
                string path = Path.Combine(
                    folder,
                    $"vent-travel-seed{_seed}-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
                );
                File.WriteAllText(
                    path,
                    "elapsed,seed,event,state,floor,inVent,onNavMesh,pathStatus,"
                        + "x,y,z,ascents,descents,roundTrips,detail"
                        + Environment.NewLine
                );
                Debug.Log($"[VentProbe] 기록 파일: {path}", this);
                return path;
            }
            catch (IOException exception)
            {
                Debug.LogWarning(
                    $"[VentProbe] CSV를 만들지 못해 Console에만 남깁니다: {exception.Message}"
                );
                return null;
            }
        }
    }
}
