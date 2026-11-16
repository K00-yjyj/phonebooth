using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Debug = UnityEngine.Debug;
#endif

namespace FactoryEscape.Core
{
    // 게임은 한 PC에서 하나만 켠다. GAME START를 여러 번 누르거나 바로가기를 두 번 눌러도 창이 늘지 않게,
    // 이미 켜진 게임이 있으면 중복 실행 알림 창을 띄우고, 확인을 누르면 기존 창을 앞으로 가져오며 새로 켠 쪽은 끈다.
    // Velopack 설치기가 설치·업데이트·제거 때 exe를 특별 인자로 다시 실행하는 처리는 VelopackStartup이
    // SubsystemRegistration에서 먼저 끝내므로, 그보다 늦은 시점에 검사해 그 처리를 막지 않는다.
    // 개발 빌드는 한 PC에서 여러 개 띄워 멀티플레이를 시험할 수 있게 막지 않는다. 에디터와 Windows 외 빌드도 대상이 아니다.
    public static class SingleInstance
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // 같은 Windows 사용자 세션 안에서만 하나로 센다.
        private const string MutexName = @"Local\PhoneBooth.S15P31E107";
        private const int RestoreWindow = 9;

        // 게임의 언어 설정·글꼴을 불러오기 전이라 Windows 기본 알림 창에 두 언어를 함께 적는다.
        private const string AlertTitle = "PHONE BOOTH";
        private const string AlertMessage =
            "게임이 이미 실행 중입니다. 실행 중인 게임 창을 사용해 주세요.\n\n"
            + "The game is already running. Please use the open game window.";

        // MB_OK | MB_ICONERROR | MB_SETFOREGROUND | MB_TOPMOST
        private const uint AlertStyle = 0x0 | 0x10 | 0x10000 | 0x40000;

        // 프로세스가 살아 있는 동안 잡고 있어야 하므로 필드에 둔다. 프로세스가 끝나면 Windows가 놓는다.
        private static Mutex _mutex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Claim()
        {
            if (Debug.isDebugBuild)
            {
                return;
            }

            try
            {
                _mutex = new Mutex(true, MutexName, out bool createdNew);
                if (createdNew)
                {
                    return;
                }

                Debug.Log("[SingleInstance] 이미 켜진 게임이 있어 알림을 띄우고 종료합니다.");
                // 확인을 누를 때까지 기다렸다가 기존 창을 앞으로 가져온다.
                MessageBoxW(IntPtr.Zero, AlertMessage, AlertTitle, AlertStyle);
                FocusRunningGame();
            }
            catch (Exception exception)
            {
                // 검사가 실패하면 막지 않고 그대로 켠다.
                Debug.LogError($"[SingleInstance] 중복 실행 확인 실패: {exception}");
                return;
            }

            // Application.Quit은 첫 씬을 띄운 뒤에야 끝나고, Environment.Exit은 Unity 플레이어에서 멈춘다(VelopackStartup과 같은 이유).
            TerminateProcess(GetCurrentProcess(), 0);
        }

        private static void FocusRunningGame()
        {
            Process current = Process.GetCurrentProcess();
            foreach (Process other in Process.GetProcessesByName(current.ProcessName))
            {
                IntPtr window = other.Id != current.Id ? other.MainWindowHandle : IntPtr.Zero;
                if (window == IntPtr.Zero)
                {
                    continue;
                }

                if (IsIconic(window))
                {
                    ShowWindow(window, RestoreWindow);
                }

                SetForegroundWindow(window);
                return;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);
#endif
    }
}
