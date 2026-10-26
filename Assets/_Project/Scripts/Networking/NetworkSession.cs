using System;
using System.Threading.Tasks;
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

        // 다른 플레이어에게 알려 줄 참가 코드. 방에 들어가기 전에는 null이다.
        public static string JoinCode { get; private set; }

        private static ISession _session;

        public static async Task StartHost()
        {
            await SignInAsync();
            var options = new SessionOptions { MaxPlayers = MaxPlayers }.WithRelayNetwork();
            var session = await MultiplayerService.Instance.CreateSessionAsync(options);
            _session = session;
            JoinCode = session.Code;

            PlayerSpawner.ClearRememberedMembers();

            NetworkManager.Singleton.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
        }

        public static async Task JoinGame(string joinCode)
        {
            await SignInAsync();
            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(joinCode);
            _session = session;
            JoinCode = session.Code;
            // 잘못된 코드로 실패한 시도마다 구독이 쌓이지 않도록 참가 성공 후에 구독한다.
            NetworkManager.Singleton.OnClientDisconnectCallback += ReturnToMenuOnDisconnect;
        }

        // 방에서 나가 시작화면으로 돌아간다. 방장이 나가면 다른 참가자도 연결이 끊긴다.
        public static async Task LeaveGame()
        {
            var manager = NetworkManager.Singleton;
            // 직접 나갈 때는 아래 끊김 처리가 다시 나가기를 부르지 않게 먼저 해제한다.
            manager.OnClientDisconnectCallback -= ReturnToMenuOnDisconnect;
            var session = _session;
            _session = null;
            JoinCode = null;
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
                if (manager.IsListening)
                {
                    manager.Shutdown();
                }

                PlayerVoiceVolumes.Clear();
                SceneManager.LoadScene(MenuSceneName);
            }
        }

        private static async Task SignInAsync()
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
