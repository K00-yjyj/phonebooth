using System;
using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Networking;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 로비 화면. 왼쪽은 참가 코드·닉네임·음성 볼륨, 오른쪽은 계약서와 인원수만큼의 도장 칸이다.
    public sealed class LobbyView : MonoBehaviour
    {
        private const string SettingsSceneName = "Settings";

        // 설정 씬 캔버스를 로비 화면 위에 그린다.
        private const int SettingsSortingOrder = 100;
        private const float CopyUnderlineHeight = 3f;

        [SerializeField]
        private LobbyRoster _roster;

        // 설정 씬은 자기 EventSystem을 가져서, 설정이 열린 동안에는 로비 것을 꺼 둔다.
        [SerializeField]
        private GameObject _eventSystem;

        [Header("Players")]
        [SerializeField]
        private TMP_Text _joinCode;

        [SerializeField]
        private Button _copyButton;

        [SerializeField]
        private TMP_Text _playerCount;

        [SerializeField]
        private Transform _playerList;

        [SerializeField]
        private LobbyPlayerRow _playerRowPrefab;

        [SerializeField]
        private Button _leaveButton;

        [SerializeField]
        private Button _settingsButton;

        [Header("Contract")]
        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _body;

        // 왼쪽부터 참가자 목록 순서대로 쓴다. 칸 수가 최대 인원이다.
        [SerializeField]
        private ContractStampSlot[] _stampSlots;

        [SerializeField]
        private Button _startButton;

        private readonly List<LobbyPlayerRow> _rows = new List<LobbyPlayerRow>();
        private bool _settingsOpen;
        private TMP_Text _startLabel;
        private FrontendButtonFeedback _startFeedback;
        private TMP_Text _hostWaiting;
        private TMP_Text _codeCopyLink;
        private TMP_Text _passwordCopyLink;
        private Coroutine _passwordCopied;

        [SerializeField]
        private LobbyDossier _dossier;

        private void Start()
        {
            // 게임 씬에서 잠근 커서가 남아 있어도 로비 버튼을 누를 수 있게 푼다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _startLabel = _startButton.GetComponentInChildren<TMP_Text>(true);
            _startFeedback = _startButton.GetComponent<FrontendButtonFeedback>();
            var startRect = (RectTransform)_startButton.transform;
            _hostWaiting = DossierUi.Text(
                startRect.parent,
                "HostWaiting",
                "",
                _startLabel.font,
                0,
                0,
                0,
                0,
                _startLabel.fontSize,
                _startLabel.color,
                true
            );
            _hostWaiting.fontStyle = _startLabel.fontStyle;
            _hostWaiting.enableAutoSizing = true;
            _hostWaiting.fontSizeMin = 34;
            _hostWaiting.fontSizeMax = _startLabel.fontSize;
            var waitingRect = _hostWaiting.rectTransform;
            waitingRect.anchorMin = startRect.anchorMin;
            waitingRect.anchorMax = startRect.anchorMax;
            waitingRect.pivot = startRect.pivot;
            waitingRect.sizeDelta = startRect.sizeDelta;
            waitingRect.anchoredPosition = startRect.anchoredPosition;
            _roster.Changed += Refresh;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            PlayerAccount.Changed += Refresh;
            NetworkSession.JoinCodeChanged += RefreshJoinCode;
            _copyButton.onClick.AddListener(CopyJoinCode);
            if (_dossier != null && !string.IsNullOrEmpty(NetworkSession.HostRoomPassword))
            {
                var sourceLabel = _copyButton.GetComponentInChildren<TMP_Text>();
                _copyButton.gameObject.SetActive(false);
                _joinCode.rectTransform.anchoredPosition += Vector2.up * 22f;
                _codeCopyLink = CreateCopyLink(
                    "CopyCodeLink",
                    .091f,
                    .151f,
                    sourceLabel,
                    CopyJoinCode
                );
                _passwordCopyLink = CreateCopyLink(
                    "CopyPasswordLink",
                    .158f,
                    .223f,
                    sourceLabel,
                    CopyRoomPassword
                );
            }
            _leaveButton.onClick.AddListener(() => RequestAction(Leave));
            _settingsButton.onClick.AddListener(() => RequestAction(OpenSettings));
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            for (var i = 0; i < _stampSlots.Length; i++)
            {
                var index = i;
                _stampSlots[i].Clicked += () => OnStampSlotClicked(index);
            }

            _startButton.onClick.AddListener(() =>
            {
                if (!_roster.IsServer || !_roster.AllSigned)
                {
                    return;
                }
                if (_dossier != null)
                {
                    _dossier.Depart(() => _roster.StartWorkRpc());
                }
                else
                {
                    _roster.StartWorkRpc();
                }
            });
            Refresh();
        }

        private void OnDestroy()
        {
            if (_roster != null)
            {
                _roster.Changed -= Refresh;
            }

            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            PlayerAccount.Changed -= Refresh;
            NetworkSession.JoinCodeChanged -= RefreshJoinCode;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void RequestAction(Action action)
        {
            if (_dossier != null)
            {
                _dossier.BeforeLeaving(action);
            }
            else
            {
                action();
            }
        }

        // 로비는 네트워크 세션 중이라 씬을 바꾸면 안 된다. 설정 씬을 로비 위에 겹쳐 연다.
        private void OpenSettings()
        {
            if (_settingsOpen)
            {
                return;
            }

            _settingsOpen = true;
            _eventSystem.SetActive(false);
            SceneManager.LoadSceneAsync(SettingsSceneName, LoadSceneMode.Additive);
        }

        // 설정 씬 카메라의 AudioListener가 로비 카메라 것과 겹치지 않게 끈다.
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
        }

        private void OnLocaleChanged(Locale locale)
        {
            Refresh();
        }

        // 나가는 동안 다시 누르지 못하게 막고, 실패해도 LeaveGame이 시작화면으로 보낸다.
        private async void Leave()
        {
            _leaveButton.interactable = false;
            try
            {
                await NetworkSession.LeaveGame();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void CopyJoinCode()
        {
            if (!string.IsNullOrEmpty(NetworkSession.JoinCode))
            {
                GUIUtility.systemCopyBuffer = NetworkSession.JoinCode;
            }
        }

        private void RefreshJoinCode()
        {
            var code = NetworkSession.JoinCode;
            _joinCode.text =
                _dossier != null ? code : string.Format(Translate("contractJoinCode"), code);
            _copyButton.interactable = !string.IsNullOrEmpty(code);
        }

        private TMP_Text CreateCopyLink(
            string name,
            float left,
            float right,
            TMP_Text source,
            UnityAction copy
        )
        {
            var rect = DossierUi.Rect(_copyButton.transform.parent, name, 0, 0, 0, 0);
            rect.anchorMin = new Vector2(left, .734f);
            rect.anchorMax = new Vector2(right, .770f);
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;

            var label = DossierUi.Text(
                rect,
                "Label",
                "",
                source.font,
                0,
                0,
                0,
                0,
                27,
                source.color,
                true
            );
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.margin = source.margin;
            label.enableAutoSizing = true;
            label.fontSizeMin = 21;
            label.fontSizeMax = 27;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            var underline = DossierUi.Fill(
                label.transform,
                "Underline",
                0,
                0,
                0,
                CopyUnderlineHeight,
                label.color
            );
            var line = underline.rectTransform;
            line.anchorMin = line.anchorMax = label.rectTransform.pivot;
            line.pivot = new Vector2(.5f, .5f);
            label.OnPreRenderText += _ =>
            {
                var bounds = label.textBounds;
                line.anchoredPosition = new Vector2(bounds.center.x, bounds.min.y - 7f);
                line.sizeDelta = new Vector2(bounds.size.x + 3f, CopyUnderlineHeight);
            };

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            button.colors = _copyButton.colors;
            button.onClick.AddListener(copy);
            return label;
        }

        private void CopyRoomPassword()
        {
            var password = NetworkSession.HostRoomPassword;
            if (string.IsNullOrEmpty(password))
            {
                return;
            }

            GUIUtility.systemCopyBuffer = password;
            if (_passwordCopied != null)
            {
                StopCoroutine(_passwordCopied);
            }
            _passwordCopied = StartCoroutine(ShowPasswordCopied());
        }

        private IEnumerator ShowPasswordCopied()
        {
            _passwordCopyLink.text = Translate("contractCopyCopied");
            yield return new WaitForSecondsRealtime(1.5f);
            _passwordCopyLink.text = Translate("contractCopyPassword");
            _passwordCopied = null;
        }

        // 서버도 보낸 사람 자신의 서명만 바꾸지만, 화면에서도 내 칸이 아니면 무시한다.
        private void OnStampSlotClicked(int seat)
        {
            if (
                !_roster.IsSpawned
                || !TryGetMemberAtSeat(seat, out var member)
                || member.ClientId != NetworkManager.Singleton.LocalClientId
            )
            {
                return;
            }

            _roster.SetSignedRpc(!member.Signed);
        }

        private void Refresh()
        {
            var localClientId = NetworkManager.Singleton.LocalClientId;

            RefreshJoinCode();
            var copyLabel = _copyButton.GetComponentInChildren<TMP_Text>(true);
            copyLabel.text = Translate("contractCopy");
            if (_passwordCopyLink != null)
            {
                CenterButtonLabel(_codeCopyLink);
                CenterButtonLabel(_passwordCopyLink);
                _codeCopyLink.text = Translate("contractCopyCode");
                _passwordCopyLink.text = Translate(
                    _passwordCopied == null ? "contractCopyPassword" : "contractCopyCopied"
                );
            }
            _leaveButton.GetComponentInChildren<TMP_Text>().text = Translate("lobbyLeave");
            _settingsButton.GetComponentInChildren<TMP_Text>().text = Translate("settings");
            _playerCount.text = string.Format(
                Translate("contractPlayers"),
                _roster.Members.Count,
                NetworkSession.MaxPlayers
            );

            _title.text = Translate("contractTitle");
            _body.text = string.Format(Translate("contractBody"), _roster.RepairTarget);
            if (_dossier != null)
            {
                CenterButtonLabel(copyLabel);
                CenterButtonLabel(_startLabel);
                _title.text = DossierText.Korean ? "" : "EMPLOYMENT CONTRACT";
                _playerCount.text =
                    (DossierText.Korean ? "작업자 " : "Workers ")
                    + _roster.Members.Count
                    + "/"
                    + NetworkSession.MaxPlayers;
                _dossier.SetContract(_body.text);
            }

            // 칸과 왼쪽 목록 모두 서버가 정한 자리 순서로 그려서 모든 화면에서 같은 자리에 보인다.
            var rowCount = 0;
            for (var seat = 0; seat < _stampSlots.Length; seat++)
            {
                if (!TryGetMemberAtSeat(seat, out var member))
                {
                    _stampSlots[seat].Hide();
                    continue;
                }

                var isLocal = member.ClientId == localClientId;

                // 로그인 계정 이름 또는 게스트가 정한 이름을 로스터에 동기화한다.
                var nickname = PlayerAccount.Nickname;
                if (
                    isLocal
                    && _roster.IsSpawned
                    && member.Nickname.ToString() != nickname
                    && LobbyRoster.IsValidNickname(nickname)
                )
                {
                    _roster.SetNicknameRpc(new FixedString64Bytes(nickname));
                    // 호스트 RPC가 즉시 Refresh를 다시 불러도, 바깥 호출이 예전 이름을 그리지 않게 한다.
                    member.Nickname = new FixedString64Bytes(nickname);
                }

                var name = DescribePlayer(member);
                _stampSlots[seat].Show(name, member.Signed, _roster.IsSpawned && isLocal);
                ShowPlayerRow(rowCount++, member, name, isLocal);
            }

            for (var i = rowCount; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }

            var spawned = _roster.IsSpawned;

            // 기획서: 전원 서명해야 방장의 작업 시작 버튼이 켜진다.
            // 참가자는 버튼 대신 방장의 시작을 기다리는 상태를 읽는다.
            _startButton.gameObject.SetActive(spawned && _roster.IsServer);
            _hostWaiting.gameObject.SetActive(spawned && !_roster.IsServer);
            _hostWaiting.text = Translate("contractWaitingHost");
            bool canStart = spawned && _roster.IsServer && _roster.AllSigned;
            _startButton.interactable = canStart;
            _startFeedback?.SetPrompt(canStart);
            _startLabel.text = Translate("contractStart");
        }

        private static void CenterButtonLabel(TMP_Text label)
        {
            label.fontStyle = DossierText.Korean ? FontStyles.Bold : FontStyles.Normal;
            label.verticalAlignment = DossierText.Korean
                ? VerticalAlignmentOptions.Middle
                : VerticalAlignmentOptions.Geometry;
        }

        private void ShowPlayerRow(int index, LobbyMember member, string name, bool isLocal)
        {
            if (index == _rows.Count)
            {
                var row = Instantiate(_playerRowPrefab, _playerList);
                row.NicknameSubmitted += SetNickname;
                _rows.Add(row);
            }

            _rows[index].gameObject.SetActive(true);
            _rows[index].Show(member.ClientId, name, isLocal);
        }

        private void SetNickname(string nickname)
        {
            if (_roster.IsSpawned)
            {
                PlayerAccount.TrySetGuestNickname(nickname);
            }
        }

        private bool TryGetMemberAtSeat(int seat, out LobbyMember member)
        {
            foreach (var candidate in _roster.Members)
            {
                if (candidate.Seat == seat)
                {
                    member = candidate;
                    return true;
                }
            }

            member = default;
            return false;
        }

        // 닉네임이 없으면 서버가 정한 자리 번호로 표시한다.
        private static string DescribePlayer(LobbyMember member)
        {
            return PlayerNames.FromMember(member);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
