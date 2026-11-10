using System.Collections;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Trailer
{
    // 트레일러 촬영 씬(Trailer/Trailer.unity)용. 실제 Bootstrap을 띄운 뒤 로컬 호스트로 Gameplay를 연다.
    // 시드를 고정해 매번 같은 맵이 생성되므로 같은 카메라 동선으로 다시 녹화할 수 있다.
    // 게임 씬을 복사하지 않아 게임 요소가 바뀌어도 늘 최신 화면을 찍는다.
    public sealed class TrailerLauncher : MonoBehaviour
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const string HudName = "HUDCanvas";

        // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 NullReference로 멈춘다(LocalGameplayLauncher와 같다).
        private const float SettleSeconds = 0.5f;

        // 0이 아니면 이 시드로 맵을 만든다. 마음에 드는 맵이 나온 판의 시드를 여기에 적는다.
        [SerializeField]
        private int _seed = 1;

        // 깨끗한 화면이 필요한 컷은 HUD를 숨긴다.
        [SerializeField]
        private bool _hideHud = true;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            MapSeedSync.SeedOverride = _seed;
            SceneManager.LoadScene(BootstrapSceneName);

            yield return new WaitUntil(() =>
                NetworkManager.Singleton != null
                && SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName
            );
            yield return new WaitForSecondsRealtime(SettleSeconds);

            NetworkManager network = NetworkManager.Singleton;
            if (!network.IsListening && !network.StartHost())
            {
                Debug.LogError("[Trailer] 로컬 호스트를 시작하지 못했습니다.");
                yield break;
            }

            yield return null;
            network.SceneManager.LoadScene(NetworkSession.GameSceneName, LoadSceneMode.Single);

            yield return new WaitUntil(() =>
                SceneManager.GetActiveScene().name == NetworkSession.GameSceneName
            );
            Debug.Log($"[Trailer] 시드 {_seed}로 Gameplay를 열었습니다.");
            if (_hideHud)
            {
                var hud = GameObject.Find(HudName);
                if (hud != null)
                {
                    hud.SetActive(false);
                }
            }
        }

        // 에디터에서 Play를 끈 뒤 다른 씬에서 무작위 맵이 다시 나오도록 되돌린다.
        private void OnDestroy()
        {
            MapSeedSync.SeedOverride = 0;
        }
    }
}
