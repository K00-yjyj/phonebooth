using System.Collections;
using FactoryEscape.Networking;
using Unity.Multiplayer.PlayMode;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Testing
{
    // 사망 점프스케어 Host/Client 확인 전용. 메인 에디터는 로컬 호스트로 Gameplay를 열고,
    // Multiplayer Play Mode 가상 플레이어는 같은 PC의 호스트(127.0.0.1)에 클라이언트로 붙는다.
    // 실제 Bootstrap(NetworkManager)과 Gameplay 씬을 그대로 쓴다.
    public sealed class JumpscareMultiplayerLauncher : MonoBehaviour
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const ushort LocalPort = 7777;
        private const float SettleSeconds = 0.5f;

        // 호스트가 Gameplay를 열기 전에 기다릴 접속 인원(호스트 포함)과 최대 대기 시간.
        // 가상 플레이어가 없으면 시간이 지나 혼자 시작한다.
        private const int ExpectedPlayers = 2;
        private const float ClientWaitSeconds = 30f;

        // 클라이언트가 호스트 시작을 기다렸다가 접속하는 시간.
        [SerializeField, Min(0f)]
        private float _clientDelaySeconds = 6f;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.LoadScene(BootstrapSceneName);
            yield return new WaitUntil(() =>
                NetworkManager.Singleton != null
                && SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName
            );
            yield return new WaitForSecondsRealtime(SettleSeconds);
            NetworkManager network = NetworkManager.Singleton;
            network
                .GetComponent<UnityTransport>()
                .SetConnectionData("127.0.0.1", LocalPort, "127.0.0.1");
            if (CurrentPlayer.IsMainEditor)
            {
                if (!network.StartHost())
                {
                    Debug.LogError("[JumpscareMultiplayer] 로컬 호스트를 시작하지 못했습니다.");
                    yield break;
                }

                // Client가 게임 중에 들어오면 관전자(사망 상태)로 시작해 Client 사망 연출을 볼 수 없다.
                // 테스트 씬에서만 Client 접속을 기다렸다가 Gameplay를 연다(실제 중도 참가 처리는 그대로다).
                float waitUntil = Time.realtimeSinceStartup + ClientWaitSeconds;
                while (
                    network.ConnectedClients.Count < ExpectedPlayers
                    && Time.realtimeSinceStartup < waitUntil
                )
                {
                    yield return null;
                }

                Debug.Log(
                    $"[JumpscareMultiplayer] 접속 {network.ConnectedClients.Count}/{ExpectedPlayers}명으로 Gameplay 시작"
                );
                yield return new WaitForSecondsRealtime(SettleSeconds);
                network.SceneManager.LoadScene(NetworkSession.GameSceneName, LoadSceneMode.Single);
            }
            else
            {
                yield return new WaitForSecondsRealtime(_clientDelaySeconds);
                Debug.Log($"[JumpscareMultiplayer] StartClient {network.StartClient()}");
            }

            Destroy(gameObject);
        }
    }
}
