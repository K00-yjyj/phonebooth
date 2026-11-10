using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telemetry
{
    // ErrorReporter가 켜질 때 하나 만든다. 프레임이 필요한 일만 맡는다: 지난 실행의 비정상 종료 확인,
    // 실행 상태 주기 저장, 접속 중 긴 멈춤 감지, 정상 종료 때 상태 파일 삭제.
    public sealed class ErrorReporterRuntime : MonoBehaviour
    {
        private const float HeartbeatSeconds = 5f;
        private const float HitchSeconds = 1f;

        // 시작 직후 몇 프레임은 씬 로딩으로 길어서 멈춤으로 세지 않는다.
        private const int WarmupFrames = 5;

        private float _sinceHeartbeat;
        private int _frames;

        private void Start()
        {
            ErrorReporter.ReportPreviousLaunchIfCrashed();
            ErrorReporter.WriteLaunchState();
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            _frames++;
            if (delta >= HitchSeconds && _frames > WarmupFrames && IsConnected())
            {
                ErrorReporter.ReportHitch(delta);
            }

            _sinceHeartbeat += delta;
            if (_sinceHeartbeat >= HeartbeatSeconds)
            {
                _sinceHeartbeat = 0f;
                ErrorReporter.WriteLaunchState();
            }
        }

        private void OnApplicationQuit()
        {
            ErrorReporter.ClearLaunchState();
        }

        private static bool IsConnected()
        {
            var manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening && !manager.ShutdownInProgress;
        }
    }
}
