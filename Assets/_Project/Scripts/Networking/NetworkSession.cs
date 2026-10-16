using System;
using System.Threading.Tasks;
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
        public const int MaxPlayers = 4;
        public const string LobbySceneName = "Lobby";

        // 다른 플레이어에게 알려 줄 참가 코드. 방에 들어가기 전에는 null이다.
        public static string JoinCode { get; private set; }

        public static async Task StartHost()
        {
            await SignInAsync();
            var options = new SessionOptions { MaxPlayers = MaxPlayers }.WithRelayNetwork();
            var session = await MultiplayerService.Instance.CreateSessionAsync(options);
            JoinCode = session.Code;

            NetworkManager.Singleton.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
        }

        public static async Task JoinGame(string joinCode)
        {
            await SignInAsync();
            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(joinCode);
            JoinCode = session.Code;
            // 잘못된 코드로 실패한 시도마다 구독이 쌓이지 않도록 참가 성공 후에 구독한다.
            NetworkManager.Singleton.OnClientDisconnectCallback += LogDisconnect;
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

        private static void LogDisconnect(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (clientId != manager.LocalClientId)
            {
                return;
            }

            manager.OnClientDisconnectCallback -= LogDisconnect;
            Debug.LogWarning($"[NetworkSession] 연결이 끊겼습니다: {manager.DisconnectReason}");
        }
    }
}
