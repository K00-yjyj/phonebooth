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

        // 호스트가 Gameplay를 연 뒤 클라이언트가 붙을 때까지 기다리는 시간.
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

                yield return null;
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
