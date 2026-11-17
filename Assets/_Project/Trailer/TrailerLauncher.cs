using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using FactoryEscape.Escape;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Trailer
{
    // 트레일러 촬영 씬(Trailer/Trailer.unity)용. 실제 Bootstrap을 띄운 뒤 로컬 호스트로 Gameplay를 연다.
    // 시드를 고정해 매번 같은 맵이 생성되므로 같은 카메라 동선으로 다시 녹화할 수 있다.
    // 게임 씬을 복사하지 않아 게임 요소가 바뀌어도 늘 최신 화면을 찍는다.
    // 찍을 컷은 Hierarchy에서 고른다. 이 오브젝트 아래에서 켜 둔 컷만 위에서부터 순서대로 재생한다.
    // 로고 컷(TrailerLogoShot)을 켜 두면 게임 대신 시작화면 로고 연출만 띄운다.
    // 컷 안의 스크립트가 맵보다 먼저 돌지 않도록 다른 스크립트보다 먼저 컷을 모아 끈다.
    [DefaultExecutionOrder(-1000)]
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

        // 시작화면 경고문 패널(opening 씬). 끄면 경고 코루틴이 멈춰 로고가 안 나오므로 투명하게만 만든다.
        private const string OpeningWarningName = "FrontendWarning";

        // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 NullReference로 멈춘다(LocalGameplayLauncher와 같다).
        private const float SettleSeconds = 0.5f;

        // 0이 아니면 이 시드로 맵을 만든다. 마음에 드는 맵이 나온 판의 시드를 여기에 적는다.
        [SerializeField]
        private int _seed = 1;

        // 깨끗한 화면이 필요한 컷은 HUD를 숨긴다.
        [SerializeField]
        private bool _hideHud = true;

        private readonly List<TrailerShot> _shots = new List<TrailerShot>();

        // 로고 컷이 켜져 있으면 게임을 열지 않고 시작화면 로고 연출(폰부스 로고 지지직 후 사라짐)만 띄운다.
        // 경고문·로그인 창은 숨겨 약 3초 검은 화면 뒤 로고가 나오고, 연출이 끝나면 메뉴가 보인다.
        private bool _openingLogo;
        private bool _entryDoorOpened;

        private void Awake()
        {
            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                if (child.TryGetComponent<TrailerLogoShot>(out _))
                {
                    _openingLogo = true;
                }
                else if (child.TryGetComponent<TrailerShot>(out var shot))
                {
                    _shots.Add(shot);
                }

                child.gameObject.SetActive(false);
            }

            if (_openingLogo && _shots.Count > 0)
            {
                Debug.LogWarning("[Trailer] 로고 컷이 켜져 있어 다른 컷은 재생하지 않습니다.");
            }

            foreach (var shot in _shots)
            {
                if (shot.Seed == 0)
                {
                    continue;
                }

                if (_shots.Exists(other => other.Seed != shot.Seed))
                {
                    Debug.LogWarning(
                        $"[Trailer] {shot.name}은 시드 {shot.Seed} 맵이 배경이라 다른 컷과 같이 찍을 수 없습니다. 따로 켜서 찍으세요."
                    );
                }

                _seed = shot.Seed;
                break;
            }
        }

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            ElevatorEntrySequence.EntryDoorOpened += OnEntryDoorOpened;
            MapSeedSync.SeedOverride = _seed;
            SceneManager.LoadScene(BootstrapSceneName);

            yield return new WaitUntil(() =>
                NetworkManager.Singleton != null
                && SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName
            );
            StartCoroutine(HideOpeningScreens());
            if (_openingLogo)
            {
                HideOverlays();
                yield return new WaitUntil(() => FrontendBrandIntro.IsComplete);
                Debug.Log("[Trailer] 시작화면 로고 연출이 끝났습니다.");
                yield break;
            }

            yield return new WaitForSecondsRealtime(SettleSeconds);

            NetworkManager network = NetworkManager.Singleton;
            UseFreeLocalPort(network);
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
            HideOverlays();

            // 마지막 컷은 끝 장면에 멈춰 둔다.
            for (int i = 0; i < _shots.Count; i++)
            {
                yield return _shots[i].Run(() => _entryDoorOpened);
                if (i < _shots.Count - 1)
                {
                    _shots[i].End();
                }
            }
        }

        // 시작화면에 있는 동안 심약자 경고문과 로그인 창을 숨긴다. 게임으로 넘어가는 컷에서도 잠깐 비치지 않게 한다.
        // 다른 에디터(워크트리 등)가 Play 중이면 기본 포트 7777이 잡혀 호스트가 실패한다.
        // 트레일러는 혼자 여는 판이라 루프백의 빈 포트로 연다. 03 계약서 컷(TrailerContract)도 같이 쓴다.
        internal static void UseFreeLocalPort(NetworkManager network)
        {
            if (network.IsListening)
            {
                return;
            }

            ushort port;
            using (var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                port = (ushort)((IPEndPoint)probe.Client.LocalEndPoint).Port;
            }

            network
                .GetComponent<UnityTransport>()
                .SetConnectionData("127.0.0.1", port, "127.0.0.1");
        }

        // 03 계약서 컷(TrailerContract)도 같은 시작화면을 지나므로 같이 쓴다.
        internal static IEnumerator HideOpeningScreens()
        {
            var warningObject = GameObject.Find(OpeningWarningName);
            var warning = warningObject != null ? warningObject.GetComponent<CanvasGroup>() : null;
            // 로그인 창은 시작화면이 조금 뒤에 켜므로 매 프레임 찾아 끈다.
            while (SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName)
            {
                if (warning != null)
                {
                    warning.alpha = 0f;
                }

                var login = FindFirstObjectByType<LoginPanel>();
                if (login != null)
                {
                    login.gameObject.SetActive(false);
                }

                yield return null;
            }
        }

        private void HideOverlays()
        {
            if (!_hideHud)
            {
                return;
            }

            foreach (var overlayName in _overlayNames)
            {
                var overlay = GameObject.Find(overlayName);
                if (overlay != null)
                {
                    overlay.SetActive(false);
                }
            }
        }

        private void OnEntryDoorOpened()
        {
            _entryDoorOpened = true;
        }

        // 에디터에서 Play를 끈 뒤 다른 씬에서 무작위 맵이 다시 나오도록 되돌린다.
        private void OnDestroy()
        {
            ElevatorEntrySequence.EntryDoorOpened -= OnEntryDoorOpened;
            MapSeedSync.SeedOverride = 0;
        }
    }
}
