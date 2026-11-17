using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryEscape.Networking;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Localization.Components;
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

        [SerializeField]
        private TMP_InputField _joinCodePasswordInput;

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

        // 방 만들기 창: 방 이름(기본 닉네임)과 선택 비밀번호를 받는다.
        [SerializeField]
        private GameObject _createRoomPanel;

        [SerializeField]
        private TMP_InputField _roomNameInput;

        [SerializeField]
        private RoomPasswordInputField _roomPasswordInput;

        [SerializeField]
        private RectTransform _createRoomBox;

        [SerializeField]
        private float _roomPasswordRowHeight = 80f;

        [SerializeField]
        private RoomPasswordLockButton _roomPasswordLockButton;

        [SerializeField]
        private UnityEngine.UI.Image _roomPasswordLockIcon;

        [SerializeField]
        private Sprite _roomPasswordOpenIcon;

        [SerializeField]
        private Sprite _roomPasswordClosedIcon;

        [SerializeField]
        private GameObject _createRoomError;

        // 비밀번호 방 참가 창. 목록에서 잠긴 방의 참가를 누르면 연다.
        [SerializeField]
        private GameObject _roomPasswordPanel;

        [SerializeField]
        private TMP_InputField _joinPasswordInput;

        [SerializeField]
        private GameObject _roomPasswordError;

        private const float RoomListRefreshSeconds = 3f;

        private TMP_Text _languageLabel;
        private TMP_Text _accountLabel;
        private RectTransform _accountContainer;
        private readonly List<RoomListRow> _roomRows = new List<RoomListRow>();
        private Coroutine _roomRefreshLoop;
        private bool _refreshingRooms;
        private string _passwordRoomId;

        // 방 목록에서 누른 버튼(JOIN GAME·SPECTATE). 비밀번호 창을 거쳐도 같은 역할로 들어간다(S15P31E107-617).
        private SpectatorAdmission.JoinRole _passwordRoomRole;

        private void OnEnable()
        {
            if (_languageButton != null)
            {
                _languageLabel = _languageButton.GetComponentInChildren<TMP_Text>(true);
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
            FitBlock(_accountLabel, _accountContainer);
        }

        // 계정 버튼은 한영 글자 폭을 따르고 언어 블록은 씬의 고정 너비를 유지한다.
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
            TryGetComponent<FrontendBrandIntro>(out var brandIntro);
            yield return new WaitUntil(() =>
                PlayerAccount.SignInFinished
                && (!hasWarning || FrontendWarning.Acknowledged)
                && (
                    brandIntro == null
                    || !brandIntro.isActiveAndEnabled
                    || FrontendBrandIntro.IsComplete
                )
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
            ShowPanel(_createRoomPanel);
            _createRoomError.SetActive(false);
            _roomNameInput.text = PlayerAccount.Nickname;
            SetRoomPasswordVisible(false);
            _roomNameInput.ActivateInputField();
        }

        public void OnRoomPasswordToggleClicked()
        {
            _createRoomError.SetActive(false);
            SetRoomPasswordVisible(!_roomPasswordInput.gameObject.activeSelf);
        }

        private void SetRoomPasswordVisible(bool visible)
        {
            if (!visible)
            {
                _roomPasswordInput.DeactivateInputField();
                _roomPasswordInput.SetTextWithoutNotify(string.Empty);
            }

            if (_roomPasswordInput.gameObject.activeSelf != visible)
            {
                _roomPasswordInput.gameObject.SetActive(visible);
                float heightChange = visible ? _roomPasswordRowHeight : -_roomPasswordRowHeight;
                _createRoomBox.SetSizeWithCurrentAnchors(
                    RectTransform.Axis.Vertical,
                    _createRoomBox.rect.height + heightChange
                );
                if (visible)
                {
                    _roomPasswordInput.ActivateInputField();
                }
            }

            _roomPasswordLockIcon.sprite = visible
                ? _roomPasswordClosedIcon
                : _roomPasswordOpenIcon;
            _roomPasswordLockButton.SetLocked(visible);
        }

        public void OnCreateConfirmClicked()
        {
            var roomName = _roomNameInput.text;
            bool passwordRequired = _roomPasswordInput.gameObject.activeSelf;
            var password = passwordRequired ? _roomPasswordInput.text : null;
            bool validPassword =
                !passwordRequired
                || (
                    password.Length != 0
                    && NetworkSession.IsValidPassword(password)
                    && _roomPasswordInput.HasValidCharacters()
                );
            if (!NetworkSession.IsValidRoomName(roomName) || !validPassword)
            {
                _createRoomError.SetActive(true);
                if (!validPassword)
                {
                    SetRoomPasswordVisible(true);
                }
                return;
            }

            _createRoomError.SetActive(false);
            Connect(() => NetworkSession.StartHost(roomName, password));
        }

        public void OnCreateCancelClicked()
        {
            HidePanel(_createRoomPanel);
        }

        public void OnPasswordConfirmClicked()
        {
            var password = _joinPasswordInput.text;
            if (password.Length == 0)
            {
                return;
            }

            _roomPasswordError.SetActive(false);
            var roomId = _passwordRoomId;
            var role = _passwordRoomRole;
            Connect(() => NetworkSession.JoinRoom(roomId, password, role));
        }

        public void OnPasswordCancelClicked()
        {
            HidePanel(_roomPasswordPanel);
        }

        private static void ShowPanel(GameObject panel)
        {
            if (panel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Show();
            }
            else
            {
                panel.SetActive(true);
            }
        }

        private static void HidePanel(GameObject panel)
        {
            if (panel.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Hide();
            }
            else
            {
                panel.SetActive(false);
            }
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
            _joinCodePasswordInput.SetTextWithoutNotify(string.Empty);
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
            var password = _joinCodePasswordInput.text;
            Connect(() => NetworkSession.JoinGame(joinCode, password));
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

        // 비밀번호 방은 입력 창을 거치고, 아니면 바로 들어간다.
        private void JoinRoom(ISessionInfo room, SpectatorAdmission.JoinRole role)
        {
            _roomListError.SetActive(false);
            if (room.HasPassword)
            {
                _passwordRoomId = room.Id;
                _passwordRoomRole = role;
                ShowPanel(_roomPasswordPanel);
                _roomPasswordError.SetActive(false);
                _joinPasswordInput.text = "";
                _joinPasswordInput.ActivateInputField();
                return;
            }

            var roomId = room.Id;
            Connect(() => NetworkSession.JoinRoom(roomId, null, role));
        }

        // 서버가 역할·정원 때문에 거부했으면 그 이유를, 아니면 원래 오류 문구를 보인다.
        // 오류 문구의 언어 연결(LocalizeStringEvent)은 켜질 때 원래 문구로 덮어쓰므로, 거부 이유를 보이는 동안만 끈다.
        private static void ShowJoinError(GameObject error, Exception exception)
        {
            var localize = error.GetComponentInChildren<LocalizeStringEvent>(true);
            var rejected = exception as SpectatorAdmission.JoinRejectedException;
            if (localize != null)
            {
                localize.enabled = rejected == null;
            }

            error.SetActive(true);
            var label = error.GetComponentInChildren<TMP_Text>(true);
            if (rejected != null && label != null)
            {
                label.text = Translate(rejected.ReasonEntry);
            }
            else if (localize != null)
            {
                localize.RefreshString();
            }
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
                    ShowJoinError(_joinError, exception);
                    _joinCodeInput.ActivateInputField();
                }
                else if (_createRoomPanel.activeSelf)
                {
                    _createRoomError.SetActive(true);
                }
                else if (_roomPasswordPanel.activeSelf)
                {
                    ShowJoinError(_roomPasswordError, exception);
                    _joinPasswordInput.ActivateInputField();
                }
                else if (_startPanel.activeSelf)
                {
                    ShowJoinError(_roomListError, exception);
                }
            }
        }
    }
}
