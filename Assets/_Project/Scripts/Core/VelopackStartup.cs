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
    // 설치본이면 켜질 때 서버에서 새 버전을 받아 두고, 다음 실행 때 Velopack이 적용한다.
    public static class VelopackStartup
    {
        // 서버 downloads/ 폴더. 사이트 다운로드 버튼과 같은 릴리스 목록(releases.win.json)을 본다.
        private const string UpdateUrl = "https://k15e107.p.ssafy.io/downloads/";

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
                    .Run();
                // 설치기로 깔지 않고 빌드 폴더에서 바로 켜면 버전이 비어 있다(정상).
                var version = Velopack.Locators.VelopackLocator.Current.CurrentlyInstalledVersion;
                Debug.Log(
                    $"[Velopack] 시작 처리 완료. 설치 버전: {version?.ToString() ?? "설치본 아님"}"
                );
                if (version != null)
                {
                    // 받는 동안 게임 시작이 늦어지지 않게 백그라운드에서 한다.
                    Task.Run(DownloadUpdate);
                }
            }
            catch (System.Exception exception)
            {
                // 업데이트 기능이 실패해도 게임은 그대로 켠다.
                Debug.LogError($"[Velopack] 시작 처리 실패: {exception}");
            }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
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

        private static void DownloadUpdate()
        {
            try
            {
                var manager = new UpdateManager(UpdateUrl);
                var update = manager.CheckForUpdates();
                if (update == null)
                {
                    Debug.Log("[Velopack] 최신 버전입니다.");
                    return;
                }

                manager.DownloadUpdates(update);
                Debug.Log(
                    $"[Velopack] 새 버전 {update.TargetFullRelease.Version}을 받았습니다. 다음 실행 때 적용됩니다."
                );
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[Velopack] 업데이트 확인 실패: {exception.Message}");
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
