using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryEscape.Networking;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace FactoryEscape.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField]
        private GameObject _joinCodePanel;

        [SerializeField]
        private TMP_InputField _joinCodeInput;

        // 접속하는 동안 메뉴의 모든 버튼과 입력칸을 비활성화한다.
        [SerializeField]
        private CanvasGroup _menuGroup;

        [SerializeField]
        private UnityEngine.UI.Button _languageButton;

        [SerializeField]
        private TMP_Text _versionLabel;

        // 참가 실패 안내. 잘못된 코드·꽉 찬 방·연결 실패를 구분하지 않고 한 문구로 알린다(원인은 Player.log).
        [SerializeField]
        private GameObject _joinError;

        [SerializeField]
        private LoginPanel _loginPanel;

        // 계정 버튼: 게스트면 로그인 창을 열고, 로그인 상태면 로그아웃한다. 옆 라벨이 계정 이름이나 게스트를 보인다.
        [SerializeField]
        private UnityEngine.UI.Button _accountButton;

        [SerializeField]
        private TMP_Text _accountStatusLabel;

        // 에디터는 늘 게스트라 로그인 창이 자동으로 뜨지 않는다. 로그인 창을 에디터에서 확인할 때만 켠다.
        [SerializeField]
        private bool _promptLoginInEditor;

        // 작업 시작 창: 방 만들기·코드로 입장 버튼과 채널 1 공개 방 목록. 열려 있는 동안 목록을 주기적으로 다시 조회한다.
        [SerializeField]
        private GameObject _startPanel;

        [SerializeField]
        private Transform _roomListContent;

        [SerializeField]
        private RoomListRow _roomRowPrefab;

        [SerializeField]
        private GameObject _roomListEmpty;

        [SerializeField]
        private GameObject _roomListError;

        private const float RoomListRefreshSeconds = 3f;

        private TMP_Text _languageLabel;
        private RectTransform _languageContainer;
        private TMP_Text _accountLabel;
        private RectTransform _accountContainer;
        private readonly List<RoomListRow> _roomRows = new List<RoomListRow>();
        private Coroutine _roomRefreshLoop;
        private bool _refreshingRooms;

        private void OnEnable()
        {
            if (_languageButton != null)
            {
                _languageLabel = _languageButton.GetComponentInChildren<TMP_Text>(true);
                _languageContainer = (RectTransform)_languageButton.transform.parent;
            }

            if (_accountButton != null)
            {
                _accountLabel = _accountButton.GetComponentInChildren<TMP_Text>(true);
                _accountContainer = (RectTransform)_accountButton.transform.parent;
            }

            // 게임 중 연결이 끊겨 돌아왔을 때 잠긴 커서가 남아 있어도 메뉴를 누를 수 있게 푼다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var coreVersion = Application.version.Split('-', '+')[0];
            _versionLabel.text = Version.TryParse(coreVersion, out var version)
                ? $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}"
                : coreVersion;
            GameSettings.Changed += RefreshLanguageButton;
            GameSettings.Changed += RefreshAccount;
            PlayerAccount.Changed += RefreshAccount;
            RefreshLanguageButton();
            RefreshAccount();
            StartCoroutine(PromptLogin());
        }

        private void OnDisable()
        {
            GameSettings.Changed -= RefreshLanguageButton;
            GameSettings.Changed -= RefreshAccount;
            PlayerAccount.Changed -= RefreshAccount;
            StopAllCoroutines();
            _roomRefreshLoop = null;
        }

        private void LateUpdate()
        {
            FitBlock(_languageLabel, _languageContainer);
            FitBlock(_accountLabel, _accountContainer);
        }

        // 글자 폭에 맞춘 짧은 사각 블록. 한영 폰트가 바뀌어도 블록이 글자를 따라간다.
        private static void FitBlock(TMP_Text label, RectTransform container)
        {
            if (label == null)
            {
                return;
            }

            var labelRect = label.rectTransform;
            float width = label.preferredWidth + labelRect.offsetMin.x - labelRect.offsetMax.x;
            if (!Mathf.Approximately(container.rect.width, width))
            {
                container.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
        }

        public void OnLanguageClicked()
        {
            GameSettings.SaveLanguage(GameSettings.Current.Language == "ko" ? "en" : "ko");
        }

        private void RefreshLanguageButton()
        {
            if (_languageButton == null)
            {
                return;
            }

            _languageLabel.text = GameSettings.Current.Language == "ko" ? "한국어" : "English";
        }

        private void RefreshAccount()
        {
            if (_accountLabel != null)
            {
                _accountLabel.text = Translate(
                    PlayerAccount.IsGuest ? "accountLogin" : "accountLogout"
                );
            }

            if (_accountStatusLabel != null)
            {
                _accountStatusLabel.text = PlayerAccount.IsGuest
                    ? Translate("accountGuest")
                    : PlayerAccount.Nickname;
            }
        }

        public void OnAccountClicked()
        {
            if (!_menuGroup.interactable)
            {
                return;
            }

            if (PlayerAccount.IsGuest)
            {
                _loginPanel.Show();
            }
            else
            {
                StartCoroutine(PlayerAccount.Logout());
            }
        }

        // 실행 코드·저장 토큰 확인이 끝났는데도 게스트면 경고·인트로가 지나간 뒤 로그인 창을 띄운다.
        private IEnumerator PromptLogin()
        {
            if (_loginPanel == null || (Application.isEditor && !_promptLoginInEditor))
            {
                yield break;
            }

            bool hasWarning =
                FindFirstObjectByType<FrontendWarning>(FindObjectsInactive.Include) != null;
            // Transitioning은 경고가 사라진 뒤에도 true로 남으므로 Acknowledged(사라짐 완료)만 본다.
            yield return new WaitUntil(() =>
                PlayerAccount.SignInFinished && (!hasWarning || FrontendWarning.Acknowledged)
            );
            if (PlayerAccount.NeedsLoginPrompt && !_joinCodePanel.activeSelf)
            {
                _loginPanel.Show();
            }
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }

        public void OnStartWorkClicked()
        {
            if (_startPanel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Show();
            }
            else
            {
                _startPanel.SetActive(true);
            }
            _roomListError.SetActive(false);
            if (_roomRefreshLoop == null)
            {
                _roomRefreshLoop = StartCoroutine(RefreshRoomsWhileOpen());
            }
        }

        public void OnStartCloseClicked()
        {
            // 로그인 안내 코루틴은 남겨야 하므로 목록 갱신 코루틴만 멈춘다.
            if (_roomRefreshLoop != null)
            {
                StopCoroutine(_roomRefreshLoop);
                _roomRefreshLoop = null;
            }

            if (_startPanel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Hide();
            }
            else
            {
                _startPanel.SetActive(false);
            }
        }

        public void OnCreateRoomClicked()
        {
            Connect(NetworkSession.StartHost);
        }

        public void OnTutorialClicked()
        {
            Connect(FactoryEscape.Tutorial.TutorialSession.Start);
        }

        public void OnJoinRoomClicked()
        {
            if (_joinCodePanel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Show();
            }
            else
            {
                _joinCodePanel.SetActive(true);
            }
            _joinError.SetActive(false);
            _joinCodeInput.text = "";
            _joinCodeInput.ActivateInputField();
        }

        public void OnJoinConfirmClicked()
        {
            var joinCode = _joinCodeInput.text.Trim();
            if (joinCode.Length == 0)
            {
                return;
            }

            _joinError.SetActive(false);
            Connect(() => NetworkSession.JoinGame(joinCode));
        }

        public void OnJoinCancelClicked()
        {
            if (_joinCodePanel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Hide();
            }
            else
            {
                _joinCodePanel.SetActive(false);
            }
        }

        public void OnRoomListRefreshClicked()
        {
            RefreshRooms();
        }

        private IEnumerator RefreshRoomsWhileOpen()
        {
            while (_startPanel.activeSelf)
            {
                RefreshRooms();
                yield return new WaitForSecondsRealtime(RoomListRefreshSeconds);
            }

            _roomRefreshLoop = null;
        }

        // 접속 중이거나 이전 조회가 끝나지 않았으면 건너뛴다. 조회 실패는 목록을 그대로 두고 로그만 남긴다.
        private async void RefreshRooms()
        {
            if (_refreshingRooms || !_menuGroup.interactable)
            {
                return;
            }

            _refreshingRooms = true;
            try
            {
                var rooms = await NetworkSession.QueryRooms();
                if (this != null && _startPanel.activeSelf)
                {
                    ShowRooms(rooms);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            finally
            {
                _refreshingRooms = false;
            }
        }

        private void ShowRooms(IList<ISessionInfo> rooms)
        {
            for (var i = 0; i < rooms.Count; i++)
            {
                if (i == _roomRows.Count)
                {
                    _roomRows.Add(Instantiate(_roomRowPrefab, _roomListContent));
                }

                _roomRows[i].Show(rooms[i], JoinRoom);
            }

            for (var i = rooms.Count; i < _roomRows.Count; i++)
            {
                _roomRows[i].gameObject.SetActive(false);
            }

            _roomListEmpty.SetActive(rooms.Count == 0);
        }

        private void JoinRoom(string sessionId)
        {
            _roomListError.SetActive(false);
            Connect(() => NetworkSession.JoinRoom(sessionId));
        }

        public void OnSettingsClicked()
        {
            SceneManager.LoadScene("Settings");
        }

        public void OnExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // 접속 중에 버튼을 다시 눌러 세션이 중복 생성되지 않게 막는다.
        private async void Connect(Func<Task> connect)
        {
            if (!_menuGroup.interactable)
            {
                return;
            }

            _menuGroup.interactable = false;
            LoadingScreen.BeginConnection();
            try
            {
                await connect();
                LoadingScreen.CompleteConnection();
            }
            catch (Exception exception)
            {
                LoadingScreen.CancelConnection();
                Debug.LogException(exception, this);
                // 성공하면 Lobby로 넘어갈 때까지 비활성 상태를 유지해야 중복 생성이 없어서 실패 시에만 되돌린다.
                _menuGroup.interactable = true;
                if (_joinCodePanel.activeSelf)
                {
                    _joinError.SetActive(true);
                    _joinCodeInput.ActivateInputField();
                }
                else if (_startPanel.activeSelf)
                {
                    _roomListError.SetActive(true);
                }
            }
        }
    }
}
