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
    // 컷은 하나씩 따로 녹화해서 편집 프로그램에서 이어 붙인다. _shot에 고른 컷만 켠다(콘티 번호와 같게 이름 붙인다).
    public sealed class TrailerLauncher : MonoBehaviour
    {
        private const string BootstrapSceneName = "Bootstrap";

        // 깨끗한 화면을 위해 숨기는 화면 UI: HUD, 안내 방송 자막, 우상단 FPS·핑 표시.
        private static readonly string[] _overlayNames =
        {
            "HUDCanvas",
            "NarrationSubtitle",
            "RuntimeDiagnostics",
        };
        private const string MapReadyMarkerName = "SpawnMarkers";

        // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 NullReference로 멈춘다(LocalGameplayLauncher와 같다).
        private const float SettleSeconds = 0.5f;

        // 0이 아니면 이 시드로 맵을 만든다. 마음에 드는 맵이 나온 판의 시드를 여기에 적는다.
        [SerializeField]
        private int _seed = 1;

        // 깨끗한 화면이 필요한 컷은 HUD를 숨긴다.
        [SerializeField]
        private bool _hideHud = true;

        // 이 오브젝트 아래의 컷들. 촬영할 컷 하나만 고른다. 비우면 게임만 열고 컷은 재생하지 않는다.
        [SerializeField]
        private TrailerShot _shot;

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
            // 맵은 시드 동기화 오브젝트가 스폰된 뒤 만들어진다. 컷 카메라 위치가 맵 기준이라 다 만들어진 뒤 켠다.
            yield return new WaitUntil(() => GameObject.Find(MapReadyMarkerName) != null);
            if (_hideHud)
            {
                foreach (var overlayName in _overlayNames)
                {
                    var overlay = GameObject.Find(overlayName);
                    if (overlay != null)
                    {
                        overlay.SetActive(false);
                    }
                }
            }

            if (_shot != null)
            {
                _shot.Begin();
            }
        }

        // 에디터에서 Play를 끈 뒤 다른 씬에서 무작위 맵이 다시 나오도록 되돌린다.
        private void OnDestroy()
        {
            MapSeedSync.SeedOverride = 0;
        }
    }
}
