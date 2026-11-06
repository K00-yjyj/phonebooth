using System;
using FactoryEscape.Networking;
using FactoryEscape.Voice;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 로비 왼쪽 참가자 한 줄. 모양은 프리팹에서 바꾸고 코드는 내용만 채운다.
    public sealed class LobbyPlayerRow : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private Image _background;

        // 내 줄 왼쪽의 세로 줄. 글자 없이 내 줄을 구분한다.
        [SerializeField]
        private GameObject _localMark;

        [SerializeField]
        private Color _localBackground = new Color(1f, 1f, 1f, 0.12f);

        [SerializeField]
        private Color _otherBackground = new Color(1f, 1f, 1f, 0.05f);

        [SerializeField]
        private Button _muteButton;

        [SerializeField]
        private Image _muteIcon;

        [SerializeField]
        private Sprite _voiceOnSprite;

        [SerializeField]
        private Sprite _voiceOffSprite;

        [SerializeField]
        private Slider _voiceVolume;

        [SerializeField]
        private TMP_InputField _nickname;

        [SerializeField]
        private Button _applyNickname;

        [SerializeField]
        private bool _showMuteButton = true;

        [SerializeField]
        private bool _showNicknameEditor;

        public event Action<string> NicknameSubmitted;

        private ulong _clientId;
        private bool _isLocal;
        private string _playerName;

        // 음소거를 풀 때 돌아갈 볼륨.
        private float _volumeBeforeMute = PlayerVoiceVolumes.DefaultVolume;

        private void Awake()
        {
            _voiceVolume.onValueChanged.AddListener(SetVolume);
            _muteButton.onClick.AddListener(ToggleMute);
            _nickname.characterLimit = LobbyRoster.MaxNicknameLength;
            _nickname.onValueChanged.AddListener(OnNicknameEdited);
            _nickname.onSubmit.AddListener(SubmitNickname);
            _applyNickname.onClick.AddListener(() => SubmitNickname(_nickname.text));
        }

        public void Show(ulong clientId, string playerName, bool isLocal)
        {
            if (clientId != _clientId || isLocal != _isLocal || _nickname.text == _playerName)
            {
                _nickname.SetTextWithoutNotify(playerName);
            }

            if (clientId != _clientId)
            {
                _clientId = clientId;
                _volumeBeforeMute = PlayerVoiceVolumes.DefaultVolume;
            }

            _isLocal = isLocal;
            _playerName = playerName;
            _name.text = playerName;
            _name.fontStyle = isLocal ? FontStyles.Bold : FontStyles.Normal;
            _background.color = isLocal ? _localBackground : _otherBackground;
            _localMark.SetActive(isLocal);

            // 계정 닉네임은 고정한다. 서류철의 게스트만 이름을 바꾸고, 다른 작업자는 듣기 볼륨을 조절한다.
            _muteButton.gameObject.SetActive(!isLocal && _showMuteButton);
            _voiceVolume.gameObject.SetActive(!isLocal);
            var canEditNickname = isLocal && _showNicknameEditor && PlayerAccount.IsGuest;
            _name.gameObject.SetActive(!canEditNickname);
            _nickname.gameObject.SetActive(canEditNickname);
            _applyNickname.gameObject.SetActive(canEditNickname);
            _nickname.placeholder.GetComponent<TMP_Text>().text = Translate("lobbyNickname");
            _applyNickname.GetComponentInChildren<TMP_Text>().text = Translate(
                "lobbyNicknameApply"
            );
            OnNicknameEdited(_nickname.text);
            var volume = PlayerVoiceVolumes.Get(clientId);
            _voiceVolume.SetValueWithoutNotify(volume);
            RefreshMuteIcon(volume);
        }

        private void OnNicknameEdited(string nickname)
        {
            var value = nickname.Trim();
            _applyNickname.interactable =
                _isLocal
                && _showNicknameEditor
                && PlayerAccount.IsGuest
                && LobbyRoster.IsValidNickname(value)
                && value != _playerName;
        }

        private void SubmitNickname(string nickname)
        {
            OnNicknameEdited(nickname);
            if (!_applyNickname.interactable)
            {
                return;
            }

            var value = nickname.Trim();
            _nickname.SetTextWithoutNotify(value);
            NicknameSubmitted?.Invoke(value);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }

        private void ToggleMute()
        {
            var volume = PlayerVoiceVolumes.Get(_clientId);
            if (volume > 0f)
            {
                _volumeBeforeMute = volume;
                volume = 0f;
            }
            else
            {
                volume = _volumeBeforeMute;
            }

            _voiceVolume.SetValueWithoutNotify(volume);
            SetVolume(volume);
        }

        private void SetVolume(float volume)
        {
            PlayerVoiceVolumes.Set(_clientId, volume);
            RefreshMuteIcon(volume);
        }

        private void RefreshMuteIcon(float volume)
        {
            _muteIcon.sprite = volume > 0f ? _voiceOnSprite : _voiceOffSprite;
        }
    }
}
