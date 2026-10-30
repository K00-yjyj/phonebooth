using UnityEngine;

namespace FactoryEscape.Audio
{
    // 메뉴 배경음(MenuMusic)과 메뉴 버튼 효과음(MenuButtonSounds) 설정. Resources/MenuAudio 에셋 하나만 읽는다.
    [CreateAssetMenu(menuName = "Factory Escape/Menu Audio Settings", fileName = "MenuAudio")]
    public sealed class MenuAudioSettings : ScriptableObject
    {
        [Header("Music")]
        [SerializeField]
        private AudioClip _music;

        [SerializeField, Range(0f, 1f)]
        private float _musicVolume = 1f;

        [SerializeField, Min(0.01f)]
        private float _fadeInSeconds = 2f;

        [SerializeField, Min(0.01f)]
        private float _fadeOutSeconds = 1.5f;

        [Header("Buttons")]
        [SerializeField]
        private AudioClip _hover;

        [SerializeField, Range(0f, 1f)]
        private float _hoverVolume = 0.3f;

        [SerializeField]
        private AudioClip _click;

        [SerializeField, Range(0f, 1f)]
        private float _clickVolume = 0.5f;

        // 1보다 크면 소리가 높고 짧아져 덜 둔탁하게 들린다.
        [SerializeField, Range(0.5f, 2f)]
        private float _hoverPitch = 1.7f;

        [SerializeField, Range(0.5f, 2f)]
        private float _clickPitch = 1.8f;

        public AudioClip Music => _music;
        public float MusicVolume => _musicVolume;
        public float FadeInSeconds => _fadeInSeconds;
        public float FadeOutSeconds => _fadeOutSeconds;
        public AudioClip Hover => _hover;
        public float HoverVolume => _hoverVolume;
        public AudioClip Click => _click;
        public float ClickVolume => _clickVolume;
        public float HoverPitch => _hoverPitch;
        public float ClickPitch => _clickPitch;
    }
}
