using System;
using System.Threading.Tasks;
using FactoryEscape.Networking;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Tutorial
{
    // 메뉴의 튜토리얼 버튼이 부른다. Relay·로비 없이 이 PC에서만 호스트를 열고 Tutorial 씬으로 간다.
    // 끝나거나 일시정지 메뉴로 나가면 NetworkSession.LeaveGame이 호스트를 닫고 시작화면으로 돌린다.
    public static class TutorialSession
    {
        public const string SceneName = "Tutorial";
        private const ushort LocalPort = 7777;

        public static async Task Start()
        {
            var network = NetworkManager.Singleton;
            if (network.IsListening)
            {
                throw new InvalidOperationException("이미 다른 게임에 연결되어 있습니다.");
            }

            // 직전 방이 Relay를 썼어도 로컬 주소로 되돌린다. 바깥에서 들어올 수 없게 루프백만 듣는다.
            network
                .GetComponent<UnityTransport>()
                .SetConnectionData("127.0.0.1", LocalPort, "127.0.0.1");
            PlayerSpawner.ClearRememberedMembers();
            if (!network.StartHost())
            {
                throw new InvalidOperationException(
                    "튜토리얼용 로컬 호스트를 시작하지 못했습니다."
                );
            }

            // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 멈춘다(LocalGameplayLauncher와 같은 이유).
            await Task.Yield();
            network.SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
        }
    }
}
