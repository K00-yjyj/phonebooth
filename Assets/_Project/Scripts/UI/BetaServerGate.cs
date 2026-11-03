using System;
using System.Collections;
using FactoryEscape.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace FactoryEscape.UI
{
    // 베타 exe 실행 허용 확인. 시작화면이 처음 열릴 때 한 번만 서버(backend GameController)에 묻고,
    // 응답이 없거나 베타가 닫혀 있으면 화면 전체를 덮어 메뉴를 누를 수 없게 한다. 이미 시작한 판은 확인하지 않는다.
    // 에디터에서는 서버 없이도 개발할 수 있게 건너뛴다.
    public sealed class BetaServerGate : MonoBehaviour
    {
        private const string StatusUrl = "https://k15e107.p.ssafy.io/api/game/status";
        private const int TimeoutSeconds = 5;

        // 메뉴 위, 화면 밝기 보정(32000)과 로딩 화면(32001) 아래.
        private const int SortingOrder = 31500;

        private static bool _passed;

        [SerializeField]
        private TMP_Text _message;

        [SerializeField]
        private GameObject _buttons;

        [SerializeField]
        private UnityEngine.UI.Button _retry;

        [SerializeField]
        private UnityEngine.UI.Button _quit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoads()
        {
            if (Application.isEditor)
            {
                return;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!_passed && scene.name == NetworkSession.MenuSceneName)
            {
                Open();
            }
        }

        internal static void Open()
        {
            if (FindFirstObjectByType<BetaServerGate>() != null)
            {
                return;
            }

            var prefab = Resources.Load<BetaServerGate>("Frontend/ServerNotice");
            if (prefab == null)
            {
                throw new MissingReferenceException("Frontend/ServerNotice prefab is missing.");
            }

            var gate = Instantiate(prefab);
            gate.name = "[BetaServerGate]";
            gate.Build();
        }

        private void Build()
        {
            var canvas = GetComponent<Canvas>();
            if (
                canvas == null
                || _message == null
                || _buttons == null
                || _retry == null
                || _quit == null
            )
            {
                throw new MissingReferenceException(
                    "ServerNotice prefab UI references are missing."
                );
            }

            canvas.sortingOrder = SortingOrder;
            _retry.GetComponentInChildren<TMP_Text>(true).text = Korean ? "다시 시도" : "RETRY";
            _quit.GetComponentInChildren<TMP_Text>(true).text = Korean ? "게임 종료" : "QUIT";
            _retry.onClick.AddListener(Check);
            _quit.onClick.AddListener(Application.Quit);

            Check();
        }

        private void Check()
        {
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _buttons.SetActive(false);
            _message.text = Korean ? "서버 확인 중..." : "Checking server...";

            bool open;
            using (var request = UnityWebRequest.Get(StatusUrl))
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();
                // 응답은 {"open":true} 한 줄이다. 그 외(404·HTML 오류 페이지·false)는 모두 막는다.
                open =
                    request.result == UnityWebRequest.Result.Success
                    && request.downloadHandler.text.Replace(" ", "").Contains("\"open\":true");
            }

            if (open)
            {
                _passed = true;
                Destroy(gameObject);
                yield break;
            }

            _message.text = Korean
                ? "게임 서버에 연결할 수 없습니다.\n베타 테스트 기간이 끝났거나 서버가 점검 중입니다."
                : "Cannot connect to the game server.\nThe beta test has ended or the server is under maintenance.";
            _buttons.SetActive(true);
        }

        private static bool Korean
        {
            get
            {
                var locale = LocalizationSettings.SelectedLocale;
                return locale == null
                    || locale.Identifier.Code.StartsWith("ko", StringComparison.Ordinal);
            }
        }
    }
}
