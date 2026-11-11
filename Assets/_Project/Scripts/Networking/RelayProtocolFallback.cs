using System;
using System.IO;
using System.Threading.Tasks;
using FactoryEscape.Telemetry;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 학교·회사 망처럼 UDP를 막는 곳에서는 Relay 기본 프로토콜(DTLS, UDP)이 Relay 서버와 연결되지 않고
    // 61초 뒤 Transport failure로 세션이 끝난다. 그런 망에서는 WSS(TCP 443)로 연결해야 한다.
    // 주의: WSS 연결은 게임이 3초 이상 멈추면 Relay 서버가 끊는다(DTLS는 7초도 버틴다). 빌드는 게임 시작 때
    // 1초 넘게 멈추지 않아 괜찮지만, MPPM은 씬 로딩이 5초 이상 멈춰 WSS 플레이어가 게임 시작 직후 끊긴다.
    // 접속 60초 안에 끊기면 Transport가 알리지 못해 30초 타임아웃 뒤에야 끊김으로 나온다.
    // 방장·참가자 모두 게임을 켤 때마다 시험용 Relay 할당으로 DTLS 연결을 확인해 되면 기존과 똑같이 DTLS로, 안 되면 WSS로 연결한다.
    // 확인은 보통 시작화면에 있는 동안 끝나 참가가 기다리지 않는다(켜자마자 누르면 끝날 때까지 기다린다). 망은 실행마다 바뀔 수 있어
    // (노트북을 다른 곳에 가져가는 등) 매 실행 다시 확인하고, 결과는 확인이 안 될 때 쓰도록 파일에 남긴다.
    // 세션을 만든 뒤 실패를 알고 취소하면 SDK가 취소된 세션의 네트워크를 같은 로비 이벤트로 다시 시작해
    // 새 연결과 충돌하므로 세션에 들어가기 전에 판단한다.
    public static class RelayProtocolFallback
    {
        // 정상 망의 DTLS 핸드셰이크는 1초 안에 끝난다(측정 약 0.9초). 1초 간격 재전송을 몇 번 기다려도 안 되면 막힌 망으로 본다.
        // 시간이 아니라 확인 횟수로 센다. 시작 때 씬 로딩으로 게임이 멈춘 시간까지 세면 정상 망도 막힌 망으로 잘못 본다.
        private const int DtlsPollCount = 50;
        private const int PollMilliseconds = 100;
        private const string MarkerFileName = "relay-wss";

        // 이번 실행의 확실한 판정. 판정하지 못했으면(할당 실패 등) 비워 두고 다음 접속 때 다시 확인한다.
        private static bool? _decided;

        // 시작화면의 미리 확인과 방 만들기가 겹치면 같은 확인을 함께 기다린다.
        private static Task<(bool useWss, bool certain)> _checking;

        // 마지막으로 접속에 쓴 판정. 접속 보고용이다.
        private static bool _lastUseWss;

        public static string ProtocolName => _lastUseWss ? "WSS" : "DTLS";

        private static string MarkerPath =>
            Path.Combine(Application.persistentDataPath, MarkerFileName);

        private static UnityTransport Transport =>
            NetworkManager.Singleton.GetComponent<UnityTransport>();

        // 로그인한 뒤 부른다. 게임을 켤 때 미리 부르면 방에 들어갈 때는 결과만 쓴다.
        // 판정하지 못한 결과는 이번 접속에만 쓰고 다음 접속 때 다시 확인한다. 한 번의 실패가 실행 내내 고정되지 않게 한다.
        public static async Task<bool> CheckThisLaunch()
        {
            if (_decided.HasValue)
            {
                _lastUseWss = _decided.Value;
                return _decided.Value;
            }

            var checking = _checking ??= DecideProtocol();
            try
            {
                var (useWss, certain) = await checking;
                if (certain)
                {
                    _decided = useWss;
                }

                _lastUseWss = useWss;
                return useWss;
            }
            finally
            {
                if (_checking == checking)
                {
                    _checking = null;
                }
            }
        }

        // 방장도 참가자와 같이 확인 결과를 따른다. 정상 망은 기존과 같은 DTLS다.
        public static async Task<ISession> Host(
            SessionOptions options,
            Func<SessionOptions, Task<ISession>> create
        )
        {
            if (!await CheckThisLaunch())
            {
                return await create(options);
            }

            return await ConnectWithWss(options, create);
        }

        // join은 받은 옵션으로 참가한다. DTLS가 되면 옵션을 바꾸지 않고 그대로 넘긴다.
        public static async Task<ISession> Join(
            JoinSessionOptions options,
            Func<JoinSessionOptions, Task<ISession>> join
        )
        {
            if (!await CheckThisLaunch())
            {
                return await join(options);
            }

            return await ConnectWithWss(options, join);
        }

        private static async Task<ISession> ConnectWithWss<T>(
            T options,
            Func<T, Task<ISession>> connect
        )
            where T : BaseSessionOptions
        {
            Debug.Log("[RelayProtocolFallback] WSS로 Relay에 연결합니다.");
            Transport.UseWebSockets = true;
            options.WithNetworkOptions(new NetworkOptions { RelayProtocol = RelayProtocol.WSS });
            try
            {
                return await connect(options);
            }
            catch
            {
                // 비밀번호·코드가 틀려 들어가지 못하면 LeaveGame을 거치지 않으므로 여기서 되돌린다.
                RestoreTransport();
                throw;
            }
        }

        // 세션을 나갈 때 부른다. 튜토리얼처럼 Relay 없이 여는 로컬 호스트는 WebSocket을 쓰지 않는다.
        public static void RestoreTransport()
        {
            Transport.UseWebSockets = false;
        }

        private static async Task<(bool useWss, bool certain)> DecideProtocol()
        {
            bool? reachable;
            try
            {
                reachable = await CanReachRelayWithDtls();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                reachable = null;
            }

            if (reachable == null)
            {
                // 망 문제인지 알 수 없으면 지난 실행의 결과를 따른다.
                bool previous = File.Exists(MarkerPath);
                string fallback = previous ? "WSS" : "DTLS";
                Debug.Log(
                    $"[RelayProtocolFallback] DTLS를 확인하지 못해 지난 결과({fallback})로 연결합니다."
                );
                ErrorReporter.ReportRelay($"DTLS 확인 불가, 지난 결과 {fallback} 사용");
                return (previous, false);
            }

            Debug.Log(
                $"[RelayProtocolFallback] DTLS 확인: {(reachable.Value ? "연결됨, DTLS 사용" : "연결 안 됨, WSS 사용")}"
            );
            if (!reachable.Value)
            {
                ErrorReporter.ReportRelay("UDP 막힌 망, WSS 사용");
            }

            SaveResult(!reachable.Value);
            return (!reachable.Value, true);
        }

        // 게임이 쓰는 것과 같은 Transport 드라이버 생성 경로로 시험 할당에 붙어 본다. 확인하지 못하면 null이다.
        private static async Task<bool?> CanReachRelayWithDtls()
        {
            Allocation allocation;
            try
            {
                allocation = await RelayService.Instance.CreateAllocationAsync(1);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"[RelayProtocolFallback] DTLS 확인용 Relay 할당 실패: {exception.Message}"
                );
                return null;
            }

            // 할당을 기다리는 사이 튜토리얼처럼 Relay 없는 호스트가 시작됐으면 그 Transport 설정을 건드리지 않는다.
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsListening)
            {
                return null;
            }

            // 드라이버를 만들 때만 시험 할당을 넣고 같은 프레임에 되돌린다. 남겨 두면 LocalGameplay 테스트 씬처럼
            // 연결 정보를 따로 넣지 않고 바로 호스트를 여는 경로가 버려질 시험 할당으로 Relay 호스트를 연다.
            var transport = Transport;
            var previousConnection = transport.ConnectionData;
            NetworkDriver driver;
            transport.SetRelayServerData(allocation.ToRelayServerData(RelayProtocol.DTLS));
            try
            {
                transport.DriverConstructor.CreateDriver(
                    transport,
                    out driver,
                    out _,
                    out _,
                    out _
                );
            }
            finally
            {
                transport.SetConnectionData(
                    previousConnection.Address,
                    previousConnection.Port,
                    previousConnection.ServerListenAddress
                );
            }

            try
            {
                if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0)
                {
                    return null;
                }

                for (int poll = 0; poll < DtlsPollCount; poll++)
                {
                    driver.ScheduleUpdate().Complete();
                    if (driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established)
                    {
                        return true;
                    }

                    await Task.Delay(PollMilliseconds);
                }
            }
            finally
            {
                driver.Dispose();
            }

            Debug.LogWarning(
                $"[RelayProtocolFallback] DTLS로 {DtlsPollCount * PollMilliseconds / 1000f}초 동안 Relay 서버와 연결되지 않았습니다. UDP가 막힌 망으로 봅니다."
            );
            return false;
        }

        private static void SaveResult(bool useWss)
        {
            try
            {
                if (useWss)
                {
                    File.WriteAllText(MarkerPath, DateTime.UtcNow.ToString("o"));
                }
                else
                {
                    File.Delete(MarkerPath);
                }
            }
            catch (Exception exception)
                when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // 기록하지 못해도 이번 실행은 확인 결과대로 연결한다.
                Debug.LogWarning(
                    $"[RelayProtocolFallback] 확인 결과를 남기지 못했습니다: {exception.Message}"
                );
            }
        }
    }
}
