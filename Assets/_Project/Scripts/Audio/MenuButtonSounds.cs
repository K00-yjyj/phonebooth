using FactoryEscape.UI;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Audio
{
    // 메뉴 버튼(시작 화면·설정·로비·일시정지 메뉴)에 마우스를 올리거나 누르면 효과음을 낸다.
    // 버튼마다 손으로 달지 않도록, 실행 중에 주기적으로 훑어 아직 없는 버튼에 MenuButtonSoundHook을 붙인다.
    // 로비 참가자 줄처럼 나중에 생기는 버튼도 다음 훑기에 잡힌다. 게임 안의 다른 버튼(전화기·PDA 등)은 건드리지 않는다.
    public sealed class MenuButtonSounds : MonoBehaviour
    {
        private const float ScanSeconds = 0.5f;

        // 음원 앞쪽의 이 크기보다 작은 소리는 무음으로 보고 잘라 낸다. 누르는 순간 바로 들리게 하기 위해서다.
        private const float SilenceThreshold = 0.02f;

        private static MenuButtonSounds _instance;

        private MenuAudioSettings _settings;
        private AudioSource _hoverSource;
        private AudioSource _clickSource;
        private AudioClip _hover;
        private AudioClip _click;
        private float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var settings = Resources.Load<MenuAudioSettings>("MenuAudio");
            if (settings == null || (settings.Hover == null && settings.Click == null))
            {
                return;
            }

            var root = new GameObject("MenuButtonSounds");
            DontDestroyOnLoad(root);
            _instance = root.AddComponent<MenuButtonSounds>();
            _instance.Init(settings);
        }

        internal static void PlayHover()
        {
            if (_instance != null)
            {
                _instance.Play(
                    _instance._hoverSource,
                    _instance._hover,
                    _instance._settings.HoverVolume
                );
            }
        }

        internal static void PlayClick()
        {
            if (_instance != null)
            {
                _instance.Play(
                    _instance._clickSource,
                    _instance._click,
                    _instance._settings.ClickVolume
                );
            }
        }

        private void Init(MenuAudioSettings settings)
        {
            _settings = settings;
            _hover = TrimLeadingSilence(settings.Hover);
            _click = TrimLeadingSilence(settings.Click);

            // 음 높이가 서로 달라 소리마다 따로 둔다(PlayOneShot은 소스의 pitch를 따른다).
            _hoverSource = CreateSource(settings.HoverPitch);
            _clickSource = CreateSource(settings.ClickPitch);
        }

        private AudioSource CreateSource(float pitch)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.pitch = pitch;
            return source;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + ScanSeconds;
            var buttons = FindObjectsByType<Button>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );
            foreach (var button in buttons)
            {
                if (!button.TryGetComponent<MenuButtonSoundHook>(out _) && IsMenuButton(button))
                {
                    button.gameObject.AddComponent<MenuButtonSoundHook>();
                }
            }
        }

        private static bool IsMenuButton(Button button)
        {
            return MenuMusic.IsMenuScene(button.gameObject.scene.name)
                || button.GetComponentInParent<PauseMenu>(true) != null;
        }

        private void Play(AudioSource source, AudioClip clip, float volume)
        {
            if (clip != null)
            {
                source.PlayOneShot(clip, volume * GameSettings.Current.EffectsVolume);
            }
        }

        // 음원 데이터를 읽을 수 없거나(스트리밍) 앞이 비어 있지 않으면 원본을 그대로 쓴다.
        private static AudioClip TrimLeadingSilence(AudioClip clip)
        {
            if (clip == null || !clip.LoadAudioData())
            {
                return clip;
            }

            int channels = clip.channels;
            var data = new float[clip.samples * channels];
            if (!clip.GetData(data, 0))
            {
                return clip;
            }

            int first = 0;
            while (first < data.Length && Mathf.Abs(data[first]) < SilenceThreshold)
            {
                first++;
            }

            int startFrame = first / channels;
            if (startFrame == 0 || startFrame >= clip.samples)
            {
                return clip;
            }

            int frames = clip.samples - startFrame;
            var trimmed = new float[frames * channels];
            System.Array.Copy(data, startFrame * channels, trimmed, 0, trimmed.Length);
            var result = AudioClip.Create(clip.name, frames, channels, clip.frequency, false);
            result.SetData(trimmed, 0);
            return result;
        }
    }
}
