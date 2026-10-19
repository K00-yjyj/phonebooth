using FactoryEscape.Voice;
using TMPro;
using UnityEngine;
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

        private ulong _clientId;

        // 음소거를 풀 때 돌아갈 볼륨.
        private float _volumeBeforeMute = 1f;

        private void Awake()
        {
            _voiceVolume.onValueChanged.AddListener(SetVolume);
            _muteButton.onClick.AddListener(ToggleMute);
        }

        public void Show(ulong clientId, string playerName, bool isLocal)
        {
            if (clientId != _clientId)
            {
                _clientId = clientId;
                _volumeBeforeMute = 1f;
            }

            _name.text = playerName;
            _name.fontStyle = isLocal ? FontStyles.Bold : FontStyles.Normal;
            _background.color = isLocal ? _localBackground : _otherBackground;
            _localMark.SetActive(isLocal);

            // 내 목소리는 내가 듣지 않으므로 볼륨 조절을 숨긴다.
            _muteButton.gameObject.SetActive(!isLocal);
            _voiceVolume.gameObject.SetActive(!isLocal);
            var volume = PlayerVoiceVolumes.Get(clientId);
            _voiceVolume.SetValueWithoutNotify(volume);
            RefreshMuteIcon(volume);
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
