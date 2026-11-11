using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Telemetry
{
    // 접속 결과·연결 끊김·런타임 예외·지난 실행의 비정상 종료를 백엔드에 한 건씩 보고한다. 플레이어 PC의 Player.log를
    // 받지 않아도 어떤 오류가 어느 버전·씬·망에서 나는지 보려는 용도다. 로그·접속 실패·판정 이상은 실행마다 한 번만 보내고,
    // 접속 성공·끊김·멈춤은 일어날 때마다 보낸다. 실행당 상한을 둔다.
    // 닉네임·플레이어 ID·IP는 넣지 않고 스택의 사용자 폴더 이름은 지운다. 에디터 판은 매치 로그처럼 기본으로 보내지 않는다.
    public static class ErrorReporter
    {
        private const int MaxReportsPerLaunch = 40;
        private const int MaxHitchesPerLaunch = 10;
        private const int MaxMessageLength = 2000;
        private const int MaxStackLength = 8000;
        private const int BreadcrumbCount = 20;
        private const int BreadcrumbLength = 200;
        private const int TimeoutSeconds = 15;
        private const string LogPrefix = "[ErrorReport]";
        private const string LaunchFileName = "error-report-launch.json";
        private const string PreviousLogFileName = "Player-prev.log";
        private const string CrashLogFileName = "error.log";

        // 로그 끝부분은 이만큼만 읽는다. 보고 필드(8000자)보다 넉넉하면 된다.
        private const int TailReadBytes = 64 * 1024;

        // 지난 실행의 마지막 상태 저장 시각과 이만큼 안에 쓰인 로그·크래시 폴더만 그 실행의 것으로 본다.
        private const double SameLaunchMinutes = 10;

        private static readonly Regex _userFolder = new Regex(
            @"[A-Za-z]:[\\/]Users[\\/][^\\/\s]+",
            RegexOptions.Compiled
        );

        private static readonly object _gate = new object();
        private static readonly HashSet<string> _seen = new HashSet<string>();
        private static readonly Queue<string> _breadcrumbs = new Queue<string>();
        private static MatchTelemetrySettings _settings;
        private static SynchronizationContext _mainThread;
        private static string _launchId;
        private static string _lastConnectMessage;
        private static int _sent;
        private static int _hitches;

        // 실행 중 주기적으로 파일에 남기는 상태. 다음 실행에 파일이 남아 있으면 지난 실행이 정상 종료되지 않은 것이다.
        [Serializable]
        private sealed class LaunchState
        {
            public string LaunchId;
            public string Version;
            public string Scene;
            public string Role;
            public int Uptime;
            public string Breadcrumbs;
        }

        private static string LaunchPath =>
            Path.Combine(Application.persistentDataPath, LaunchFileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            _settings = MatchTelemetrySettings.Load();
            if (
                _settings == null
                || !_settings.Enabled
                || string.IsNullOrEmpty(_settings.ErrorUrl)
                || (Application.isEditor && !_settings.UploadFromEditor)
            )
            {
                _settings = null;
                return;
            }

            lock (_gate)
            {
                _seen.Clear();
                _breadcrumbs.Clear();
                _sent = 0;
                _hitches = 0;
            }

            _mainThread = SynchronizationContext.Current;
            _launchId = Guid.NewGuid().ToString("N");
            Application.logMessageReceivedThreaded += OnLog;

            var runtime = new GameObject("[ErrorReporter]");
            UnityEngine.Object.DontDestroyOnLoad(runtime);
            runtime.AddComponent<ErrorReporterRuntime>();
        }

        // 방 만들기·참가가 예외로 끝났을 때 NetworkSession이 부른다. seconds는 시도부터 실패까지 걸린 시간이라
        // 즉시 거절과 타임아웃을 가른다. 메뉴가 같은 예외를 LogException으로 다시 찍으므로 그 로그는 한 번 건너뛴다.
        public static void ReportConnection(string stage, Exception exception, float seconds)
        {
            if (_settings == null)
            {
                return;
            }

            lock (_gate)
            {
                _lastConnectMessage = exception.Message;
            }

            Report(
                "connect",
                $"{stage}: {exception.GetType().Name}: {exception.Message}",
                exception.StackTrace ?? string.Empty,
                dedupe: true,
                seconds: seconds
            );
        }

        // 방 만들기·참가 성공. 실패율의 분모와 망(DTLS/WSS)·지역별 접속 시간을 보려고 남긴다. region은 방장만 안다.
        public static void ReportConnected(
            string stage,
            string protocol,
            string region,
            float seconds
        )
        {
            Report(
                "connected",
                stage,
                string.Empty,
                dedupe: false,
                protocol: protocol,
                region: region,
                seconds: seconds
            );
        }

        // Relay 프로토콜 판정·QoS 지역 선택이 정상 경로를 벗어났을 때(UDP 막힘, 확인 불가, 측정 실패).
        public static void ReportRelay(string message)
        {
            ReportIssue("relay", message);
        }

        // 게임은 계속되지만 알아 둘 일(update: 업데이트 확인·다운로드 실패, account: 계정 토큰 확인 실패). 실행마다 한 번.
        public static void ReportIssue(string kind, string message)
        {
            Report(kind, message, string.Empty, dedupe: true);
        }

        // 연결이 끊겨 시작화면으로 돌아갈 때. 방장이 나간 정상 종료도 섞이므로 사유로 가른다.
        // seconds는 접속 뒤 지난 시간, rtt는 끊기기 직전 핑(ms, 모르면 -1)이다.
        public static void ReportDisconnect(string reason, float seconds, int rtt)
        {
            Report(
                "disconnect",
                string.IsNullOrEmpty(reason) ? "(사유 없음)" : reason,
                string.Empty,
                dedupe: false,
                seconds: seconds,
                rtt: rtt
            );
        }

        // Transport가 죽어 Netcode가 스스로 끝날 때(UDP 61초 실패, WSS 3초 멈춤 등). 끊김 콜백이 안 올 수 있어 따로 받는다.
        public static void ReportTransportFailure(float seconds, int rtt)
        {
            Report(
                "transport",
                "transport failure",
                string.Empty,
                dedupe: false,
                seconds: seconds,
                rtt: rtt
            );
        }

        // 접속 중 한 프레임이 길게 멈춘 경우. WSS는 3초 멈추면 Relay가 끊으므로 어디서 멈추는지 본다. 실행당 10건까지.
        public static void ReportHitch(float seconds)
        {
            lock (_gate)
            {
                if (_hitches >= MaxHitchesPerLaunch)
                {
                    return;
                }

                _hitches++;
            }

            Report("hitch", $"{seconds:F1}s", string.Empty, dedupe: false, seconds: seconds);
        }

        // 실행 중 상태를 파일에 남긴다(ErrorReporterRuntime이 몇 초마다 부른다). 비정상 종료 때 마지막 상태가 남는다.
        internal static void WriteLaunchState()
        {
            if (_settings == null)
            {
                return;
            }

            var state = new LaunchState
            {
                LaunchId = _launchId,
                Version = Application.version,
                Scene = SceneManager.GetActiveScene().name,
                Role = Role(),
                Uptime = Mathf.RoundToInt(Time.realtimeSinceStartup),
                Breadcrumbs = Breadcrumbs(),
            };
            try
            {
                File.WriteAllText(LaunchPath, JsonUtility.ToJson(state));
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{LogPrefix} 실행 상태를 남기지 못했습니다: {exception.Message}");
            }
        }

        // 정상 종료 때 지운다. 남아 있으면 다음 실행이 비정상 종료로 보고한다.
        internal static void ClearLaunchState()
        {
            try
            {
                File.Delete(LaunchPath);
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    $"{LogPrefix} 실행 상태 파일을 지우지 못했습니다: {exception.Message}"
                );
            }
        }

        // 지난 실행이 남긴 상태가 있으면 그 실행의 launchId로 crash를 보고한다. 크래시·강제 종료·전원 꺼짐이 섞인다.
        internal static void ReportPreviousLaunchIfCrashed()
        {
            if (_settings == null || !File.Exists(LaunchPath))
            {
                return;
            }

            LaunchState previous;
            try
            {
                previous = JsonUtility.FromJson<LaunchState>(File.ReadAllText(LaunchPath));
            }
            catch (Exception exception)
                when (exception is IOException || exception is ArgumentException)
            {
                Debug.LogWarning(
                    $"{LogPrefix} 지난 실행 상태를 읽지 못했습니다: {exception.Message}"
                );
                return;
            }

            if (previous == null || string.IsNullOrEmpty(previous.LaunchId))
            {
                return;
            }

            // 상태는 5초마다 메인 스레드에서 저장해 멈춘 마지막 몇 초가 빠진다. Unity가 끝까지 쓴 지난 실행 로그와
            // 엔진 크래시 기록(error.log)을 붙여 멈춤·강제 종료와 엔진 크래시를 가른다.
            DateTime lastSaved = File.GetLastWriteTimeUtc(LaunchPath);
            string engineCrash = ReadEngineCrashLog(lastSaved);
            string logTail = ReadPreviousLogTail(lastSaved);
            string cause =
                engineCrash != null
                    ? "엔진 크래시 기록 있음"
                    : "엔진 크래시 기록 없음(강제 종료·멈춤·전원 꺼짐)";
            Report(
                "crash",
                $"지난 실행 비정상 종료: {previous.Version} {previous.Scene} {previous.Role} {previous.Uptime}s, {cause}",
                engineCrash ?? string.Empty,
                dedupe: false,
                seconds: previous.Uptime,
                breadcrumbs: logTail ?? previous.Breadcrumbs,
                launchId: previous.LaunchId
            );
        }

        // Unity가 새 실행을 시작하며 지난 Player.log를 Player-prev.log로 옮긴다.
        private static string ReadPreviousLogTail(DateTime lastSaved)
        {
            string current = Application.consoleLogPath;
            if (string.IsNullOrEmpty(current))
            {
                return null;
            }

            string path = Path.Combine(Path.GetDirectoryName(current), PreviousLogFileName);
            return File.Exists(path) && IsSameLaunch(File.GetLastWriteTimeUtc(path), lastSaved)
                ? ReadTail(path)
                : null;
        }

        // 엔진이 죽으면 UnityCrashHandler가 %TEMP%\회사\제품\Crashes\Crash_*\error.log에 네이티브 스택을 남긴다.
        private static string ReadEngineCrashLog(DateTime lastSaved)
        {
            string root = Path.Combine(
                Path.GetTempPath(),
                Application.companyName,
                Application.productName,
                "Crashes"
            );
            try
            {
                if (!Directory.Exists(root))
                {
                    return null;
                }

                DirectoryInfo newest = null;
                foreach (var folder in new DirectoryInfo(root).GetDirectories())
                {
                    if (
                        IsSameLaunch(folder.LastWriteTimeUtc, lastSaved)
                        && (newest == null || folder.LastWriteTimeUtc > newest.LastWriteTimeUtc)
                    )
                    {
                        newest = folder;
                    }
                }

                if (newest == null)
                {
                    return null;
                }

                string log = Path.Combine(newest.FullName, CrashLogFileName);
                return File.Exists(log) ? ReadTail(log) : $"({newest.Name}에 error.log 없음)";
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static bool IsSameLaunch(DateTime writtenAt, DateTime lastSaved) =>
            writtenAt >= lastSaved - TimeSpan.FromMinutes(1)
            && writtenAt <= lastSaved + TimeSpan.FromMinutes(SameLaunchMinutes);

        // 파일 끝에서 최대 TailReadBytes를 읽고, 보고 필드 길이에 맞게 줄 단위로 앞을 자른다.
        private static string ReadTail(string path)
        {
            try
            {
                using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite
                );
                long start = Math.Max(0, stream.Length - TailReadBytes);
                stream.Seek(start, SeekOrigin.Begin);
                var buffer = new byte[stream.Length - start];
                int read = stream.Read(buffer, 0, buffer.Length);
                string text = _userFolder.Replace(
                    Encoding.UTF8.GetString(buffer, 0, read),
                    "<user>"
                );
                if (text.Length <= MaxStackLength)
                {
                    return text;
                }

                text = text.Substring(text.Length - MaxStackLength);
                int lineStart = text.IndexOf('\n');
                return lineStart >= 0 ? text.Substring(lineStart + 1) : text;
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            // 자기 전송 실패 로그에 다시 반응하면 끝없이 보낸다.
            if (condition.StartsWith(LogPrefix, StringComparison.Ordinal))
            {
                return;
            }

            string crumbs;
            lock (_gate)
            {
                // 오류 앞에 무슨 로그가 있었는지 같이 보내려고 모든 로그의 첫 줄을 최근 20개까지 둔다.
                crumbs = string.Join("\n", _breadcrumbs);
                string line = type + ": " + FirstLine(condition);
                _breadcrumbs.Enqueue(
                    line.Length > BreadcrumbLength ? line.Substring(0, BreadcrumbLength) : line
                );
                while (_breadcrumbs.Count > BreadcrumbCount)
                {
                    _breadcrumbs.Dequeue();
                }

                if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert)
                {
                    return;
                }

                if (
                    _lastConnectMessage != null
                    && type == LogType.Exception
                    && condition.Contains(_lastConnectMessage)
                )
                {
                    _lastConnectMessage = null;
                    return;
                }
            }

            string kind = type switch
            {
                LogType.Exception => "exception",
                LogType.Assert => "assert",
                _ => "error",
            };
            // 로그 콜백은 어느 스레드에서든 오고 Unity API를 부를 수 없어 메인 스레드로 넘긴다.
            _mainThread.Post(
                _ => Report(kind, condition, stackTrace, dedupe: true, breadcrumbs: crumbs),
                null
            );
        }

        private static string Breadcrumbs()
        {
            lock (_gate)
            {
                return string.Join("\n", _breadcrumbs);
            }
        }

        private static void Report(
            string kind,
            string message,
            string stack,
            bool dedupe,
            string protocol = null,
            string region = null,
            float seconds = -1f,
            int rtt = -1,
            string breadcrumbs = null,
            string launchId = null
        )
        {
            if (_settings == null)
            {
                return;
            }

            string key = kind + "|" + FirstLine(message) + "|" + FirstLine(stack);
            lock (_gate)
            {
                if (_sent >= MaxReportsPerLaunch || (dedupe && !_seen.Add(key)))
                {
                    return;
                }

                _sent++;
            }

            var json = new StringBuilder("{");
            AppendText(json, "kind", kind);
            json.Append(',');
            AppendText(json, "message", Clean(message, MaxMessageLength));
            json.Append(',');
            AppendText(json, "stack", Clean(stack, MaxStackLength));
            json.Append(',');
            AppendText(json, "version", Application.version);
            json.Append(',');
            AppendText(json, "os", SystemInfo.operatingSystem);
            json.Append(',');
            AppendText(json, "scene", SceneManager.GetActiveScene().name);
            json.Append(',');
            AppendText(json, "role", Role());
            json.Append(',');
            AppendText(json, "runId", RoundContinuation.RunId);
            json.Append(',');
            AppendText(json, "launchId", launchId ?? _launchId);
            json.Append(",\"uptime\":").Append(Mathf.RoundToInt(Time.realtimeSinceStartup));
            if (protocol != null)
            {
                json.Append(',');
                AppendText(json, "protocol", protocol);
            }

            if (region != null)
            {
                json.Append(',');
                AppendText(json, "region", region);
            }

            if (seconds >= 0f)
            {
                json.Append(",\"seconds\":").Append(Mathf.RoundToInt(seconds));
            }

            if (rtt >= 0)
            {
                json.Append(",\"rtt\":").Append(rtt);
            }

            if (!string.IsNullOrEmpty(breadcrumbs))
            {
                json.Append(',');
                AppendText(json, "breadcrumbs", Clean(breadcrumbs, MaxStackLength));
            }

            json.Append('}');
            Post(json.ToString());
        }

        private static string Role()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                return "offline";
            }

            if (network.IsHost)
            {
                return "host";
            }

            return network.IsServer ? "server" : "client";
        }

        private static void Post(string json)
        {
            var request = new UnityWebRequest(_settings.ErrorUrl, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SendWebRequest().completed += _ =>
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning(
                        $"{LogPrefix} 오류 보고 전송 실패: {request.responseCode} {request.error}"
                    );
                }

                request.Dispose();
            };
        }

        private static string Clean(string text, int maxLength)
        {
            string cleaned = _userFolder.Replace(text ?? string.Empty, "<user>");
            return cleaned.Length > maxLength ? cleaned.Substring(0, maxLength) : cleaned;
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            int newline = text.IndexOf('\n');
            return newline < 0 ? text : text.Substring(0, newline);
        }

        private static void AppendText(StringBuilder json, string name, string value)
        {
            json.Append('"').Append(name).Append("\":\"");
            foreach (char character in value ?? string.Empty)
            {
                switch (character)
                {
                    case '"':
                        json.Append("\\\"");
                        break;
                    case '\\':
                        json.Append("\\\\");
                        break;
                    case '\n':
                        json.Append("\\n");
                        break;
                    case '\r':
                        json.Append("\\r");
                        break;
                    case '\t':
                        json.Append("\\t");
                        break;
                    default:
                        if (character < ' ')
                        {
                            json.Append("\\u").Append(((int)character).ToString("x4"));
                        }
                        else
                        {
                            json.Append(character);
                        }
                        break;
                }
            }

            json.Append('"');
        }
    }
}
