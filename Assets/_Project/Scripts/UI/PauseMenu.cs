using System;
using System.Collections.Generic;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 게임 중 ESC 메뉴. 멀티플레이라 게임은 멈추지 않고, 열려 있는 동안 내 캐릭터 조작만 막는다.
    // 다른 참가자 음성 음량과 내 마이크 음량을 바로 조절하고, 나머지는 설정 씬을 게임 위에 겹쳐 연다.
    public sealed class PauseMenu : MonoBehaviour
    {
        private const string SettingsSceneName = "Settings";

        // 설정 씬 캔버스를 HUD와 이 메뉴 위에 그린다.
        private const int SettingsSortingOrder = 100;

        [SerializeField]
        private GameObject _panel;

        // 설정 씬은 자기 EventSystem을 가져서, 설정이 열린 동안에는 이 메뉴 것을 꺼 둔다.
        [SerializeField]
        private GameObject _eventSystem;

        [Header("Voice")]
        [SerializeField]
        private TMP_Text _playersTitle;

        [SerializeField]
        private Transform _playerList;

        [SerializeField]
        private LobbyPlayerRow _playerRowPrefab;

        [SerializeField]
        private TMP_Text _microphoneTitle;

        [SerializeField]
        private Slider _microphoneVolume;

        [Header("Buttons")]
        [SerializeField]
        private Button _resumeButton;

        [SerializeField]
        private Button _settingsButton;

        [SerializeField]
        private Button _leaveButton;

        [Header("Leave Dialog")]
        [SerializeField]
        private GameObject _leaveDialog;

        [SerializeField]
        private TMP_Text _leaveTitle;

        [SerializeField]
        private TMP_Text _leaveBody;

        [SerializeField]
        private Button _leaveConfirmButton;

        [SerializeField]
        private Button _leaveCancelButton;

        private readonly List<LobbyPlayerRow> _rows = new List<LobbyPlayerRow>();
        private readonly List<NetworkObject> _players = new List<NetworkObject>();
        private GameSettingsData _draft;
        private float _nextRowsRefresh;
        private bool _settingsOpen;
        private int _ignoreEscapeThroughFrame = -1;

        private bool IsOpen => _panel.activeSelf;

        public bool CapturesInput => IsOpen || _settingsOpen;

        private void Start()
        {
            _microphoneVolume.onValueChanged.AddListener(ChangeMicrophoneVolume);
            _resumeButton.onClick.AddListener(Close);
            _settingsButton.onClick.AddListener(OpenSettings);
            _leaveButton.onClick.AddListener(() => _leaveDialog.SetActive(true));
            _leaveCancelButton.onClick.AddListener(() => _leaveDialog.SetActive(false));
            _leaveConfirmButton.onClick.AddListener(Leave);
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _panel.SetActive(false);
            _leaveDialog.SetActive(false);
        }

        private void OnDestroy()
        {
            // 마이크 슬라이더는 메뉴를 닫을 때 저장하는 방식이라, 판이 끝나 메뉴째 사라질 때도 저장한다.
            // 초안은 메뉴를 열 때 복사한 값이라 다른 설정은 덮지 않게 마이크 값만 합친다.
            if (_draft != null)
            {
                var saved = GameSettings.GetSaved();
                if (!Mathf.Approximately(saved.MicrophoneVolume, _draft.MicrophoneVolume))
                {
                    saved.MicrophoneVolume = _draft.MicrophoneVolume;
                    GameSettings.Save(saved);
                }
            }
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            FirstPersonPlayerController.InputBlocked = false;
        }

        private void Update()
        {
            if (FactoryEscape.Escape.EscapeResultScreen.IsShowing)
            {
                return;
            }

            // 설정 씬이 열려 있으면 ESC는 설정 화면(키 변경 취소 등)이 쓴다.
            if (
                !_settingsOpen
                && Time.frameCount > _ignoreEscapeThroughFrame
                && Input.GetKeyDown(KeyCode.Escape)
            )
            {
                if (_leaveDialog.activeSelf)
                {
                    _leaveDialog.SetActive(false);
                }
                else if (IsOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }

            // 열려 있는 동안 들어오고 나간 참가자를 반영한다.
            if (IsOpen && Time.unscaledTime >= _nextRowsRefresh)
            {
                _nextRowsRefresh = Time.unscaledTime + 1f;
                RefreshRows();
            }
        }

        private void Open()
        {
            GetComponentInChildren<PdaController>()?.Close();
            _draft = GameSettings.GetSaved();
            _microphoneVolume.SetValueWithoutNotify(_draft.MicrophoneVolume);
            _panel.SetActive(true);
            _leaveDialog.SetActive(false);
            FirstPersonPlayerController.InputBlocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RefreshTexts();
            RefreshRows();
        }

        private void Close()
        {
            SaveMicrophoneVolume();
            _panel.SetActive(false);
            _leaveDialog.SetActive(false);
            if (FactoryEscape.Escape.EscapeResultScreen.IsShowing)
            {
                return;
            }

            FirstPersonPlayerController.InputBlocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // 드래그 중에는 바로 들리게 미리 적용만 하고, 저장은 메뉴를 닫거나 다른 화면으로 갈 때 한 번 한다.
        private void ChangeMicrophoneVolume(float volume)
        {
            _draft.MicrophoneVolume = volume;
            GameSettings.Preview(_draft);
        }

        private void SaveMicrophoneVolume()
        {
            if (_draft != null && GameSettings.HasUnsavedChanges(_draft))
            {
                GameSettings.Save(_draft);
            }
        }

        private void OpenSettings()
        {
            if (_settingsOpen)
            {
                return;
            }

            SaveMicrophoneVolume();
            _settingsOpen = true;
            _panel.SetActive(false);
            _eventSystem.SetActive(false);
            SceneManager.LoadSceneAsync(SettingsSceneName, LoadSceneMode.Additive);
        }

        // 설정 씬은 시작화면용이라 자기 카메라에 AudioListener를 가진다. 게임 캐릭터의 것과 겹치지 않게 끈다.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SettingsSceneName || mode != LoadSceneMode.Additive)
            {
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var listener in root.GetComponentsInChildren<AudioListener>())
                {
                    listener.enabled = false;
                }

                foreach (var canvas in root.GetComponentsInChildren<Canvas>())
                {
                    if (canvas.isRootCanvas)
                    {
                        canvas.sortingOrder = SettingsSortingOrder;
                    }
                }
            }
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name != SettingsSceneName || !_settingsOpen)
            {
                return;
            }

            _settingsOpen = false;
            _eventSystem.SetActive(true);
            // 설정에서 저장한 값을 이전 마이크 초안으로 덮어쓰지 않고 게임으로 바로 돌아간다.
            _draft = GameSettings.GetSaved();
            // 설정을 닫은 ESC를 같은 프레임에 다시 읽어 메뉴를 열지 않는다.
            _ignoreEscapeThroughFrame = Time.frameCount;
            Close();
        }

        // 나가는 동안 다시 누르지 못하게 막고, 실패해도 LeaveGame이 시작화면으로 보낸다.
        private async void Leave()
        {
            _leaveConfirmButton.interactable = false;
            SaveMicrophoneVolume();
            FirstPersonPlayerController.InputBlocked = false;
            try
            {
                await NetworkSession.LeaveGame();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void OnLocaleChanged(Locale locale)
        {
            if (IsOpen)
            {
                RefreshTexts();
                RefreshRows();
            }
        }

        private void RefreshTexts()
        {
            _playersTitle.text = Translate("voice");
            _microphoneTitle.text = Translate("microphoneVolume");
            SetButtonText(_resumeButton, "pauseResume");
            SetButtonText(_settingsButton, "pauseSettings");
            SetButtonText(_leaveButton, "pauseLeave");
            _leaveTitle.text = Translate("pauseLeaveTitle");
            _leaveBody.text = Translate(
                NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost
                    ? "pauseLeaveHostBody"
                    : "pauseLeaveBody"
            );
            SetButtonText(_leaveConfirmButton, "lobbyLeave");
            SetButtonText(_leaveCancelButton, "pauseStay");
        }

        // 내 목소리는 내가 듣지 않으므로 다른 참가자만 자리 번호 순서로 보여 준다.
        private void RefreshRows()
        {
            _players.Clear();
            var network = NetworkManager.Singleton;
            if (network != null && network.IsListening)
            {
                foreach (var networkObject in network.SpawnManager.SpawnedObjectsList)
                {
                    if (
                        networkObject.IsPlayerObject
                        && networkObject.OwnerClientId != network.LocalClientId
                    )
                    {
                        _players.Add(networkObject);
                    }
                }
            }

            _players.Sort((a, b) => SeatOf(a.OwnerClientId).CompareTo(SeatOf(b.OwnerClientId)));
            for (var i = 0; i < _players.Count; i++)
            {
                if (i == _rows.Count)
                {
                    _rows.Add(Instantiate(_playerRowPrefab, _playerList));
                }

                var clientId = _players[i].OwnerClientId;
                _rows[i].gameObject.SetActive(true);
                _rows[i].Show(clientId, PlayerNames.InGame(clientId), false);
            }

            for (var i = _players.Count; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }
        }

        private static int SeatOf(ulong clientId)
        {
            return PlayerSpawner.TryGetSeat(clientId, out var seat)
                ? seat
                : NetworkSession.MaxPlayers;
        }

        private static void SetButtonText(Button button, string key)
        {
            button.GetComponentInChildren<TMP_Text>().text = Translate(key);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
