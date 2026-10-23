using System.Collections;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Testing
{
    // 로비·Relay 없이 혼자 최신 게임을 해 보는 LocalGameplay 테스트 씬용.
    // 실제 Bootstrap(NetworkManager)을 띄운 뒤 로컬 호스트로 Gameplay를 연다. 게임 씬을 복사하지 않아 늘 최신이다.
    public sealed class LocalGameplayLauncher : MonoBehaviour
    {
        private const string BootstrapSceneName = "Bootstrap";

        // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 NullReference로 멈춘다. 메뉴가 뜬 뒤 잠깐 쉰다.
        private const float SettleSeconds = 0.5f;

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
            if (!network.IsListening && !network.StartHost())
            {
                Debug.LogError("[LocalGameplay] 로컬 호스트를 시작하지 못했습니다.");
                yield break;
            }

            yield return null;
            network.SceneManager.LoadScene(NetworkSession.GameSceneName, LoadSceneMode.Single);
            Destroy(gameObject);
        }
    }
}
