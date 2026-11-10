using System.Collections;
using FactoryEscape.Telemetry;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Velopack;
#endif

namespace FactoryEscape.Core
{
    // Velopack 설치기는 설치·업데이트·제거 때 게임 exe를 특별 인자로 실행한다.
    // 그 인자를 가장 먼저 처리해야 하므로 씬보다 먼저 부른다. 에디터와 Windows 외 빌드에서는 하지 않는다.
    // 설치·업데이트 때 사이트 GAME START가 쓰는 phonebooth:// 주소를 등록하고, 제거 때 지운다.
    // 설치본이면 켜질 때 새 버전을 확인하고, 있으면 Bootstrap이 메뉴로 넘어가기 전에 받아 적용한 뒤 새 버전으로 다시 켠다.
    // 서버와 버전이 다른 클라이언트로 방에 들어가지 않게 하려는 것이다.
    public static class VelopackStartup
    {
        // 서버 downloads/ 폴더. 사이트 다운로드 버튼과 같은 릴리스 목록(releases.win.json)을 본다.
        private const string UpdateUrl = "https://k15e107.p.ssafy.io/downloads/";

        // 서버가 응답하지 않으면 이 시간만 기다리고 지금 버전으로 켠다.
        private const float CheckTimeoutSeconds = 10f;

        // 사이트 content.ts의 launchScheme(phonebooth://play)과 맞춘다.
        private const string LaunchScheme = "phonebooth";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Run()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                // 훅 뒤 Velopack은 Environment.Exit으로 끝내려 하지만 Unity 플레이어에서는 멈춰서,
                // 설치기가 30초 기다렸다 강제 종료했다. 훅마다 일을 마치면 직접 끝낸다.
                VelopackApp
                    .Build()
                    .OnAfterInstallFastCallback(_ => ExitAfter(RegisterLaunchScheme))
                    .OnAfterUpdateFastCallback(_ => ExitAfter(RegisterLaunchScheme))
                    .OnBeforeUpdateFastCallback(_ => ExitAfter(null))
                    .OnBeforeUninstallFastCallback(_ => ExitAfter(UnregisterLaunchScheme))
                    .OnFirstRun(_ => RefreshShellIcons())
                    .OnRestarted(_ => RefreshShellIcons())
                    .Run();
                // 설치기로 깔지 않고 빌드 폴더에서 바로 켜면 버전이 비어 있다(정상).
                var version = Velopack.Locators.VelopackLocator.Current.CurrentlyInstalledVersion;
                Debug.Log(
                    $"[Velopack] 시작 처리 완료. 설치 버전: {version?.ToString() ?? "설치본 아님"}"
                );
                if (version != null)
                {
                    // 씬을 불러오는 동안 미리 확인해 둔다. 결과는 UpdateBeforePlay가 기다린다.
                    _manager = new UpdateManager(UpdateUrl);
                    _check = Task.Run(() => _manager.CheckForUpdates());
                }
            }
            catch (System.Exception exception)
            {
                // 업데이트 기능이 실패해도 게임은 그대로 켠다.
                Debug.LogError($"[Velopack] 시작 처리 실패: {exception}");
            }
#endif
        }

        // Bootstrap이 메뉴 씬으로 넘어가기 전에 기다린다. 새 버전이 있으면 받는 동안 진행률을 보여 주고,
        // 다 받으면 게임을 끄고 Velopack이 적용한 뒤 새 버전으로 다시 켠다. 이때는 끝나지 않는다.
        // 설치본이 아니거나, 최신이거나, 확인·다운로드가 실패하면 바로 끝나 지금 버전으로 진행한다.
        public static IEnumerator UpdateBeforePlay()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_check == null)
            {
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + CheckTimeoutSeconds;
            while (!_check.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            if (!_check.IsCompleted || _check.IsFaulted)
            {
                string reason = _check.Exception?.GetBaseException().Message ?? "시간 초과";
                Debug.LogWarning(
                    $"[Velopack] 업데이트 확인 실패, 지금 버전으로 시작합니다: {reason}"
                );
                ErrorReporter.ReportIssue("update", $"업데이트 확인 실패: {reason}");
                yield break;
            }

            UpdateInfo update = _check.Result;
            if (update == null)
            {
                Debug.Log("[Velopack] 최신 버전입니다.");
                yield break;
            }

            string target = update.TargetFullRelease.Version.ToString();
            var overlay = new GameObject("[VelopackUpdate]").AddComponent<UpdateOverlay>();
            Task download = Task.Run(() =>
                _manager.DownloadUpdates(update, progress => overlay.Progress = progress)
            );
            while (!download.IsCompleted)
            {
                yield return null;
            }

            if (download.IsFaulted)
            {
                string reason = download.Exception.GetBaseException().Message;
                Debug.LogWarning(
                    $"[Velopack] {target} 다운로드 실패, 지금 버전으로 시작합니다: {reason}"
                );
                ErrorReporter.ReportIssue("update", $"{target} 다운로드 실패: {reason}");
                Object.Destroy(overlay.gameObject);
                yield break;
            }

            // ApplyUpdatesAndRestart는 끝에 Environment.Exit을 불러 Unity 플레이어에서 멈춘다(설치 훅과 같은 문제).
            // 적용기를 띄워 두고 게임은 Unity 정상 종료로 끝낸다. 적용기는 이 프로세스가 끝나길 기다렸다 새 버전을 켠다.
            Debug.Log($"[Velopack] {target}을 받았습니다. 적용하고 다시 시작합니다.");
            _manager.WaitExitThenApplyUpdates(update.TargetFullRelease, false, true, null);
            Application.Quit();
            while (true)
            {
                yield return null;
            }
#else
            yield break;
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static UpdateManager _manager;
        private static Task<UpdateInfo> _check;

        // Velopack은 업데이트 훅 뒤에 바로가기를 저장한다. 새 게임 프로세스에서 알림을 보내야
        // Windows가 저장을 마친 바로가기와 같은 경로로 교체된 exe의 아이콘을 다시 읽는다.
        private static void RefreshShellIcons()
        {
            try
            {
                string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                NotifyShellIconChanged(exe);
                var folders = new[]
                {
                    System.Environment.SpecialFolder.DesktopDirectory,
                    System.Environment.SpecialFolder.Programs,
                };
                foreach (var folder in folders)
                {
                    string directory = System.Environment.GetFolderPath(folder);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        NotifyShellIconChanged(
                            System.IO.Path.Combine(directory, "PHONE BOOTH.lnk")
                        );
                    }
                }
                Debug.Log("[Velopack] Windows 게임 아이콘 갱신 알림을 보냈습니다.");
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning(
                    $"[Velopack] 아이콘 갱신 알림 실패, 게임을 계속 시작합니다: {exception.Message}"
                );
            }
        }

        private const int ShellUpdateItem = 0x00002000;
        private const uint ShellPathUnicode = 0x0005;
        private const uint ShellFlushNoWait = 0x3000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern void SHChangeNotify(
            int eventId,
            uint flags,
            string item1,
            System.IntPtr item2
        );

        private static void NotifyShellIconChanged(string path)
        {
            if (System.IO.File.Exists(path))
            {
                // 전달은 시작하되 탐색기의 응답을 기다리며 게임 시작을 지연시키지 않는다.
                SHChangeNotify(
                    ShellUpdateItem,
                    ShellPathUnicode | ShellFlushNoWait,
                    path,
                    System.IntPtr.Zero
                );
            }
        }

        // 다운로드 중 화면을 가리고 진행률을 보여 준다. 씬보다 먼저라 UI 프리팹 없이 IMGUI로 그린다.
        private sealed class UpdateOverlay : MonoBehaviour
        {
            // 다운로드 스레드가 쓰고 OnGUI가 읽는다.
            public volatile int Progress;

            private GUIStyle _style;

            private void OnGUI()
            {
                _style ??= new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 28,
                };
                var screen = new Rect(0, 0, Screen.width, Screen.height);
                GUI.Box(screen, GUIContent.none);
                GUI.Label(screen, $"업데이트 중 / Updating  {Progress}%", _style);
            }
        }

        // Process.Kill은 종료 코드가 -1이라 설치기가 "설치가 부분적으로 성공했습니다" 창을 띄운다.
        // ExitProcess는 Unity 종료 처리에서 Environment.Exit처럼 멈추므로, 종료 처리 없이 0으로 바로 끝낸다.
        [DllImport("kernel32.dll")]
        private static extern System.IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(System.IntPtr process, uint exitCode);

        private static void ExitAfter(System.Action work)
        {
            try
            {
                work?.Invoke();
            }
            finally
            {
                TerminateProcess(GetCurrentProcess(), 0);
            }
        }

        // 설치 폴더의 current 이름은 업데이트해도 그대로라 한 번 등록한 경로가 계속 맞는다.
        // 관리자 권한 없이 쓰도록 현재 사용자 영역(HKCU)에 등록한다. 프로젝트가 .NET Standard 프로필이라
        // Microsoft.Win32.Registry를 쓸 수 없어 Windows 기본 reg.exe로 쓴다.
        private const string SchemeKey = @"HKCU\Software\Classes\" + LaunchScheme;

        private static void RegisterLaunchScheme()
        {
            string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            Reg($@"add ""{SchemeKey}"" /ve /d ""URL:PHONE BOOTH"" /f");
            Reg($@"add ""{SchemeKey}"" /v ""URL Protocol"" /d """" /f");
            Reg($@"add ""{SchemeKey}\shell\open\command"" /ve /d ""\""{exe}\"" \""%1\"""" /f");
        }

        private static void UnregisterLaunchScheme()
        {
            Reg($@"delete ""{SchemeKey}"" /f");
        }

        private static void Reg(string arguments)
        {
            var start = new System.Diagnostics.ProcessStartInfo("reg.exe", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            };
            using var process = System.Diagnostics.Process.Start(start);
            process.WaitForExit(5000);
        }
#endif
    }
}
