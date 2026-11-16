#if UNITY_EDITOR
using System.Collections;
using FactoryEscape.Networking;
using Unity.Multiplayer.PlayMode;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Testing
{
    // SpiderCrab 직접 확인용 실행 씬(S15P31E107-582, 에디터 전용). 실제 Bootstrap(NetworkManager)과 Gameplay 씬을 그대로 쓴다.
    // 메인 에디터는 127.0.0.1 로컬 호스트로 Gameplay를 열고, Multiplayer Play Mode 가상 플레이어는 같은 호스트에 클라이언트로 붙는다.
    // 이 씬으로 시작한 판에서만 SpiderCrabPlayTestTool(단축키·상태 표시)이 붙는다. 일반 Gameplay Play에는 붙지 않는다.
    public sealed class SpiderCrabPlayTestLauncher : MonoBehaviour
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const ushort LocalPort = 7777;
        private const float SettleSeconds = 0.5f;
        private const int ExpectedPlayers = 2;

        // 검증에 쓴 고정 맵(door78·사무실 문·door51 좌표가 맞는 맵). 0이면 판마다 무작위 맵.
        [SerializeField]
        private int _mapSeed = 495089796;

        // 가상 플레이어가 없으면 이 시간 뒤 혼자 시작한다. 게임 중에 들어오면 관전자가 되므로 시작 전에 기다린다.
        [SerializeField, Min(0f)]
        private float _clientWaitSeconds = 30f;

        [SerializeField, Min(0f)]
        private float _clientDelaySeconds = 6f;

        public static bool Armed { get; private set; }
        public static int MapSeed { get; private set; }

        private IEnumerator Start()
        {
            Armed = true;
            MapSeed = _mapSeed;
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
                MapSeedSync.SeedOverride = _mapSeed;
                if (!network.StartHost())
                {
                    Debug.LogError("[SpiderCrabPlayTest] 로컬 호스트를 시작하지 못했습니다.");
                    yield break;
                }

                float waitUntil = Time.realtimeSinceStartup + _clientWaitSeconds;
                while (
                    network.ConnectedClients.Count < ExpectedPlayers
                    && Time.realtimeSinceStartup < waitUntil
                )
                {
                    yield return null;
                }

                Debug.Log(
                    $"[SpiderCrabPlayTest] 접속 {network.ConnectedClients.Count}/{ExpectedPlayers}명으로 Gameplay 시작 (맵 시드 {(_mapSeed != 0 ? _mapSeed.ToString() : "무작위")})"
                );
                yield return new WaitForSecondsRealtime(SettleSeconds);
                network.SceneManager.LoadScene(NetworkSession.GameSceneName, LoadSceneMode.Single);
            }
            else
            {
                yield return new WaitForSecondsRealtime(_clientDelaySeconds);
                Debug.Log($"[SpiderCrabPlayTest] StartClient {network.StartClient()}");
            }

            Destroy(gameObject);
        }

        // Play를 멈추면(도메인 리로드를 끈 설정 포함) 다음 일반 Play에 테스트 상태가 남지 않게 지운다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Armed = false;
            MapSeed = 0;
        }
    }
}
#endif
