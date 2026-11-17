using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryEscape.Telemetry;
using FactoryEscape.Voice;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Networking
{
    // 메뉴 화면이 호출하는 방 생성·참가 진입점. 실패하면 SessionException 등의 예외를 그대로 던진다.
    public static class NetworkSession
    {
        // 방 정원. Bootstrap 씬의 Bootstrap 컴포넌트 Inspector 값으로 정한다(정식 4, 테스트 때 늘린다).
        public static int MaxPlayers { get; set; } = 4;
        public const string LobbySceneName = "Lobby";
        public const string MenuSceneName = "opening";
        public const string GameSceneName = "Gameplay";

        // 공개 방 목록을 나누는 채널. 지금은 채널 1 하나만 쓴다.
        public const string Channel = "1";
        private const string ChannelPropertyKey = "channel";

        // 방 목록에서 작업자·관전자 인원을 나눠 보이기 위한 공개 세션 속성(S15P31E107-617).
        private const string SpectatorsPropertyKey = "spectators";
        private const int RoomListCount = 20;
        private const int JoinRetryDelayMilliseconds = 1250;

        // 방 이름은 1~32자(세션 이름 한도 64자 안), 비밀번호는 UGS Lobby 규칙대로 8~64자다.
        public const int RoomNameMaxLength = 32;
        public const int PasswordMinLength = 8;
        public const int PasswordMaxLength = 64;

        // 다른 플레이어에게 알려 줄 참가 코드. 방에 들어가기 전에는 null이다.
        public static string JoinCode { get; private set; }
        internal static event Action JoinCodeChanged;

        // 로비의 비밀번호 복사용. 방을 만든 클라이언트의 메모리에만 둔다.
        internal static string HostRoomPassword =>
            _session?.IsHost == true ? _hostRoomPassword : null;

        private static ISession _session;
        private static string _hostRoomPassword;
        private static Task _signIn;
        private static float _connectedAt;
        private static RelayStallGuard _stallGuard;

        public static bool IsValidRoomName(string roomName)
        {
            var value = roomName?.Trim() ?? "";
            return value.Length >= 1 && value.Length <= RoomNameMaxLength;
        }

        public static bool IsValidPassword(string password)
        {
            return string.IsNullOrEmpty(password)
                || (password.Length >= PasswordMinLength && password.Length <= PasswordMaxLength);
        }

        // 방 이름·비밀번호는 호출 전에 위 검사를 통과해야 한다.
        public static async Task StartHost(string roomName, string password)
        {
            bool hasPassword = !string.IsNullOrEmpty(password);
            float started = Time.realtimeSinceStartup;
            string region;
            ISession session;
            // 로그인·지역 선택·세션 생성 어디서 실패하든 접속 실패로 보고하고 예외는 그대로 메뉴에 넘긴다.
            try
            {
                await SignInAsync();
                // 지역을 직접 넘기면 SDK는 QoS 선택을 건너뛴다. 측정 실패 시 미국 중부로 떨어지지 않게 여기서 고른다.
                region = await RelayRegionSelector.ChooseAsync();
                // 세션 정원은 작업자 + 외부 관전 자리다. 작업자 MaxPlayers명 제한은 LobbyRoster가 지킨다.
                var options = new SessionOptions
                {
                    MaxPlayers = MaxPlayers + SpectatorSlot.Capacity,
                    Name = roomName.Trim(),
                    Password = hasPassword ? password : null,
                }.WithRelayNetwork(region);
                options.SessionProperties[ChannelPropertyKey] = new SessionProperty(
                    Channel,
                    VisibilityPropertyOptions.Public,
                    PropertyIndex.String1
                );
                session = await RelayProtocolFallback.Host(
                    options,
                    async sessionOptions =>
                        await MultiplayerService.Instance.CreateSessionAsync(sessionOptions)
                );
            }
            catch (Exception exception)
            {
                ErrorReporter.ReportConnection(
                    "host",
                    exception,
                    Time.realtimeSinceStartup - started
                );
                throw;
            }

            _session = session;
            _hostRoomPassword = hasPassword ? password : null;
            SetJoinCode(session.Code);
            Connected("host", region, started);

            PlayerSpawner.ClearRememberedMembers();
            // Relay 연결이 끊기면 방장도 멈춘 화면에 남지 않고 시작화면으로 돌아간다.
            NetworkManager.Singleton.OnClientDisconnectCallback += ReturnToMenuOnDisconnect;

            NetworkManager.Singleton.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
        }

        // 목록에 공개된 방 가운데 빈자리가 있고 게임 중이 아닌 방을 최근 생성 순으로 돌려준다.
        public static async Task<IList<ISessionInfo>> QueryRooms()
        {
            await SignInAsync();
            var options = new QuerySessionsOptions
            {
                Count = RoomListCount,
                FilterOptions =
                {
                    new FilterOption(FilterField.StringIndex1, Channel, FilterOperation.Equal),
                    new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
                    new FilterOption(FilterField.IsLocked, "false", FilterOperation.Equal),
                },
                SortOptions = { new SortOption(SortOrder.Descending, SortField.CreationTime) },
            };
            var results = await MultiplayerService.Instance.QuerySessionsAsync(options);
            return results.Sessions;
        }

        // 방 목록 한 줄의 관전자 수. 속성이 없는 방(이전 빌드)은 0명으로 본다.
        public static int SpectatorCount(ISessionInfo room)
        {
            return
                room.Properties != null
                && room.Properties.TryGetValue(SpectatorsPropertyKey, out var property)
                && int.TryParse(property.Value, out var count)
                ? count
                : 0;
        }

        // 방장이 로비 명단이 바뀔 때 부른다. 실패해도 방 목록 표시만 늦어지므로 로그만 남긴다.
        internal static async void SetSpectatorCount(int count)
        {
            var session = _session;
            if (session == null || !session.IsHost)
            {
                return;
            }

            var value = count.ToString();
            if (
                session.Properties.TryGetValue(SpectatorsPropertyKey, out var current)
                && current.Value == value
            )
            {
                return;
            }

            var host = session.AsHost();
            host.SetProperty(
                SpectatorsPropertyKey,
                new SessionProperty(value, VisibilityPropertyOptions.Public)
            );
            try
            {
                await host.SavePropertiesAsync();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        public static Task JoinGame(string joinCode, string password = null)
        {
            var options = new JoinSessionOptions
            {
                Password = string.IsNullOrEmpty(password) ? null : password,
            };
            return Join(
                options,
                sessionOptions =>
                    MultiplayerService.Instance.JoinSessionByCodeAsync(joinCode, sessionOptions)
            );
        }

        // 비밀번호 방이면 password를 넘긴다. 틀리면 참가 예외가 난다.
        // role은 방 목록의 JOIN GAME(작업자)·SPECTATE(외부 관전자)다. 서버가 정원을 다시 확인하고 거부하면 JoinRejectedException이 난다.
        public static Task JoinRoom(
            string sessionId,
            string password,
            SpectatorAdmission.JoinRole role = SpectatorAdmission.JoinRole.Player
        )
        {
            var options = new JoinSessionOptions
            {
                Password = string.IsNullOrEmpty(password) ? null : password,
            };
            return Join(
                options,
                sessionOptions =>
                    MultiplayerService.Instance.JoinSessionByIdAsync(sessionId, sessionOptions),
                role
            );
        }

        private static async Task Join(
            JoinSessionOptions options,
            Func<JoinSessionOptions, Task<ISession>> join,
            SpectatorAdmission.JoinRole role = SpectatorAdmission.JoinRole.Player
        )
        {
            float started = Time.realtimeSinceStartup;
            ISession session;
            try
            {
                await SignInAsync();
                SpectatorAdmission.Request(role);
                session = await JoinWithRateLimitRetry(options, join);
            }
            catch (Exception exception)
            {
                ErrorReporter.ReportConnection(
                    "join",
                    exception,
                    Time.realtimeSinceStartup - started
                );
                // 서버가 접속 승인에서 거부했으면 그 이유를 화면에 보이게 넘긴다. 세션 정리는 SDK가 이미 했다.
                // 참가 실패가 거부 이유 메시지보다 먼저 올 수 있어 잠깐 기다려 읽는다.
                // 네트워크 시작 실패일 때만 본다. 방 정원·비밀번호처럼 그 전에 실패하면 지난 접속의 이유가 남아 있을 수 있다.
                var reason = exception
                    is SessionException { Error: SessionError.NetworkManagerStartFailed }
                    ? await RejectReason()
                    : null;
                if (SpectatorAdmission.IsRejectReason(reason))
                {
                    throw new SpectatorAdmission.JoinRejectedException(reason, exception);
                }

                throw;
            }

            // 접속 데이터는 되돌리지 않는다. 참가 호출은 클라이언트가 시작되면 끝나고, 승인 요청은 그 뒤에 이 값을 읽어 보낸다.
            // 다음 참가(방 목록·참가 코드)는 매번 Request로 역할을 다시 정한다.

            _session = session;
            _hostRoomPassword = null;
            SetJoinCode(session.Code);
            Connected("join", null, started);
            // 잘못된 코드로 실패한 시도마다 구독이 쌓이지 않도록 참가 성공 후에 구독한다.
            NetworkManager.Singleton.OnClientDisconnectCallback += ReturnToMenuOnDisconnect;
        }

        private static async Task<string> RejectReason()
        {
            const int WaitSteps = 20;
            const int StepMilliseconds = 50;
            for (int i = 0; i < WaitSteps; i++)
            {
                var reason = NetworkManager.Singleton.DisconnectReason;
                if (SpectatorAdmission.IsRejectReason(reason))
                {
                    return reason;
                }

                await Task.Delay(StepMilliseconds);
            }

            return NetworkManager.Singleton.DisconnectReason;
        }

        private static void SetJoinCode(string code)
        {
            if (JoinCode == code)
            {
                return;
            }

            JoinCode = code;
            JoinCodeChanged?.Invoke();
        }

        private static async Task<ISession> JoinWithRateLimitRetry(
            JoinSessionOptions options,
            Func<JoinSessionOptions, Task<ISession>> join
        )
        {
            try
            {
                return await RelayProtocolFallback.Join(options, join);
            }
            catch (SessionException exception)
                when (exception.Error == SessionError.RateLimitExceeded)
            {
                // Unity Lobby allows one join request per second per player.
                await Task.Delay(JoinRetryDelayMilliseconds);
                return await RelayProtocolFallback.Join(options, join);
            }
        }

        // 접속 성공을 보고하고, 이후 끊김 보고에 쓸 접속 시각과 Transport 실패 구독을 둔다.
        private static void Connected(string stage, string region, float started)
        {
            _connectedAt = Time.realtimeSinceStartup;
            ErrorReporter.ReportConnected(
                stage,
                RelayProtocolFallback.ProtocolName,
                region,
                _connectedAt - started
            );
            var manager = NetworkManager.Singleton;
            manager.OnTransportFailure -= ReturnToMenuOnTransportFailure;
            manager.OnTransportFailure += ReturnToMenuOnTransportFailure;
            if (RelayProtocolFallback.ProtocolName == "WSS" && _stallGuard == null)
            {
                _stallGuard = new GameObject(
                    nameof(RelayStallGuard)
                ).AddComponent<RelayStallGuard>();
                UnityEngine.Object.DontDestroyOnLoad(_stallGuard.gameObject);
            }
        }

        // NGO는 Transport 실패 때 끊김 콜백을 방장에게만 보낸다. 참가자는 여기서 나가야 멈춘 화면에 남지 않고 로비 자리도 비운다.
        private static async void ReturnToMenuOnTransportFailure()
        {
            ErrorReporter.ReportTransportFailure(SecondsSinceConnected(), LastRtt());
            await LeaveAfterConnectionLost();
        }

        // RelayStallGuard가 WSS 접속 중 3초 이상 멈춘 프레임을 보면 부른다. 이미 끊긴 연결로 보고 방을 정리한다.
        internal static async void OnRelayStalled(float seconds)
        {
            DestroyStallGuard();
            Debug.LogWarning(
                $"[NetworkSession] WSS 접속 중 {seconds:F1}초 멈춰 Relay 연결이 끊긴 것으로 보고 방을 나갑니다."
            );
            ErrorReporter.ReportIssue("relay-stall", $"WSS {seconds:F1}s 멈춤으로 방 나감");
            await LeaveAfterConnectionLost();
        }

        private static void DestroyStallGuard()
        {
            if (_stallGuard != null)
            {
                UnityEngine.Object.Destroy(_stallGuard.gameObject);
            }

            _stallGuard = null;
        }

        private static float SecondsSinceConnected()
        {
            return Time.realtimeSinceStartup - _connectedAt;
        }

        private static int LastRtt()
        {
            return NetworkLatency.LastKnownRtt;
        }

        // 게임 중에는 방을 잠가 목록·참가 코드로 새 참가자가 들어오지 못하게 한다. 로비로 돌아오면 다시 연다.
        // 방장(서버)만 바꿀 수 있고, 세션 없이 여는 튜토리얼·로컬 테스트에서는 아무 일도 하지 않는다.
        public static async void SetLocked(bool locked)
        {
            var session = _session;
            if (session == null || !session.IsHost)
            {
                return;
            }

            var host = session.AsHost();
            if (host.IsLocked == locked)
            {
                return;
            }

            host.IsLocked = locked;
            try
            {
                await host.SavePropertiesAsync();
            }
            catch (Exception exception)
            {
                // 잠금 실패는 게임 진행을 막지 않는다. 난입 가능성만 남으므로 로그로 알린다.
                Debug.LogException(exception);
            }
        }

        // 방에서 나가 시작화면으로 돌아간다. 방장이 나가면 다른 참가자도 연결이 끊긴다.
        public static async Task LeaveGame()
        {
            var manager = NetworkManager.Singleton;
            // 직접 나갈 때는 아래 끊김 처리가 다시 나가기를 부르지 않게 먼저 해제한다.
            manager.OnClientDisconnectCallback -= ReturnToMenuOnDisconnect;
            manager.OnTransportFailure -= ReturnToMenuOnTransportFailure;
            DestroyStallGuard();
            var session = _session;
            _session = null;
            _hostRoomPassword = null;
            SetJoinCode(null);
            try
            {
                if (session != null)
                {
                    await session.LeaveAsync();
                }
            }
            finally
            {
                PlayerSpawner.ClearRememberedMembers();
                // Transport 실패 뒤에는 NGO가 이미 종료 중이다.
                if (manager.IsListening && !manager.ShutdownInProgress)
                {
                    manager.Shutdown();
                }

                RelayProtocolFallback.RestoreTransport();
                PlayerVoiceVolumes.Clear();
                SceneManager.LoadScene(MenuSceneName);
            }
        }

        // 게임을 켤 때 Bootstrap이 부른다. 시작화면에 있는 동안 이 망에서 Relay DTLS가 되는지 미리 확인해 둔다.
        // 로그인에 실패하면 방에 들어갈 때 다시 확인하므로 로그만 남긴다.
        public static async void CheckRelayProtocolInBackground()
        {
            try
            {
                await SignInAsync();
                await RelayProtocolFallback.CheckThisLaunch();
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"[NetworkSession] 시작 시 Relay 확인을 하지 못했습니다. 방에 들어갈 때 다시 확인합니다: {exception.Message}"
                );
            }
        }

        // 시작 시 Relay 확인과 방 목록 조회가 동시에 불러도 초기화·로그인은 한 번만 한다. 실패하면 다음 호출에서 다시 한다.
        private static Task SignInAsync()
        {
            if (
                _signIn == null
                || _signIn.IsFaulted
                || _signIn.IsCanceled
                || (_signIn.IsCompleted && !AuthenticationService.Instance.IsSignedIn)
            )
            {
                _signIn = SignIn();
            }

            return _signIn;
        }

        private static async Task SignIn()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                // 같은 PC의 여러 실행본(Multiplayer Play Mode 포함)이 같은 익명 계정을 쓰면
                // 같은 방에 함께 들어갈 수 없어서 실행마다 프로필을 나눈다.
                var profile = Guid.NewGuid().ToString("N").Substring(0, 16);
                await UnityServices.InitializeAsync(
                    new InitializationOptions().SetProfile(profile)
                );
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        // 방장이 나가는 등으로 연결이 끊기면 멈춘 로비에 남지 않게 시작화면으로 돌아간다.
        private static async void ReturnToMenuOnDisconnect(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (clientId != manager.LocalClientId)
            {
                return;
            }

            Debug.LogWarning($"[NetworkSession] 연결이 끊겼습니다: {manager.DisconnectReason}");
            ErrorReporter.ReportDisconnect(
                manager.DisconnectReason,
                SecondsSinceConnected(),
                LastRtt()
            );
            await LeaveAfterConnectionLost();
        }

        private static async Task LeaveAfterConnectionLost()
        {
            try
            {
                await LeaveGame();
            }
            catch (Exception exception)
            {
                // 이미 끊긴 세션은 나가기가 실패할 수 있다. 화면 이동은 LeaveGame이 처리한다.
                Debug.LogException(exception);
            }
        }
    }
}
