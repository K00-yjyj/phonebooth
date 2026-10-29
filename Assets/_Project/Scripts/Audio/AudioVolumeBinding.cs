using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Audio
{
    public enum SettingsAudioChannel
    {
        Music,
        Effects,
        Voice,
    }

    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioVolumeBinding : MonoBehaviour
    {
        [SerializeField]
        private SettingsAudioChannel _channel = SettingsAudioChannel.Effects;

        private AudioSource _source;
        private float _baseVolume;
        private float _externalMultiplier = 1f;

        // 설정 볼륨 위에 더 곱하고 싶은 쪽이 쓴다. 볼륨을 직접 쓰면 설정 슬라이더가
        // 덮여 버리므로, 이 배율만 바꾸고 실제 적용은 여기서 한다.
        public float ExternalMultiplier
        {
            get => _externalMultiplier;
            set
            {
                if (Mathf.Approximately(_externalMultiplier, value))
                {
                    return;
                }

                _externalMultiplier = value;
                ApplyVolume();
            }
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _baseVolume = _source.volume;
        }

        private void OnEnable()
        {
            GameSettings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            var settings = GameSettings.Current;
            var volume = settings.EffectsVolume;
            if (_channel == SettingsAudioChannel.Music)
            {
                volume = settings.MusicVolume;
            }
            else if (_channel == SettingsAudioChannel.Voice)
            {
                volume = settings.VoiceVolume;
            }

            _source.volume = _baseVolume * volume * _externalMultiplier;
        }
    }
}
