using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using FactoryEscape.UI;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
#endif

namespace FactoryEscape.Core
{
    // 그래픽 API는 실행할 때만 정할 수 있다. 빌드 기본은 DirectX 11이고(DX12 장치 오류로 튕기던 PC 대응),
    // 설정에서 고른 값과 지금 API가 다르면 -force-d3d11/-force-d3d12를 붙여 스스로 한 번 다시 켠다.
    // 바로가기·사이트(phonebooth://) 실행 인자는 그대로 넘긴다. 이미 -force- 인자로 켜졌는데도 다르면
    // (DX12 미지원으로 Unity가 되돌린 경우) 다시 켜지 않는다.
    public static class GraphicsApiLauncher
    {
        public const int Direct3D11 = 0;
        public const int Direct3D12 = 1;

        internal static bool IsSupported => Application.platform == RuntimePlatform.WindowsPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Run()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var wanted =
                GameSettings.Current.GraphicsApi == Direct3D12
                    ? GraphicsDeviceType.Direct3D12
                    : GraphicsDeviceType.Direct3D11;
            if (SystemInfo.graphicsDeviceType == wanted)
            {
                return;
            }

            string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray();
            if (args.Any(arg => arg.StartsWith("-force-", StringComparison.OrdinalIgnoreCase)))
            {
                Debug.LogWarning(
                    $"[GraphicsApi] {wanted}로 켜지 못해 {SystemInfo.graphicsDeviceType}로 진행합니다."
                );
                return;
            }

            string flag = wanted == GraphicsDeviceType.Direct3D12 ? "-force-d3d12" : "-force-d3d11";
            try
            {
                Process.Start(
                    new ProcessStartInfo(
                        Process.GetCurrentProcess().MainModule.FileName,
                        string.Join(" ", args.Select(Quote).Append(flag))
                    )
                    {
                        UseShellExecute = false,
                    }
                );
                Application.Quit();
            }
            catch (Exception exception)
                when (exception is Win32Exception || exception is InvalidOperationException)
            {
                Debug.LogWarning(
                    $"[GraphicsApi] {flag}로 다시 켜지 못했습니다: {exception.Message}"
                );
            }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static string Quote(string arg) =>
            arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0
                ? arg
                : "\"" + arg.Replace("\"", "\\\"") + "\"";
#endif
    }
}
