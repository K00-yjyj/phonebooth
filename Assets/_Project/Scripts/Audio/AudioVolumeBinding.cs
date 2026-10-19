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

            _source.volume = _baseVolume * volume;
        }
    }
}
