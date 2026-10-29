using FactoryEscape.Networking;
using FactoryEscape.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Audio
{
    // 시작 화면·설정·로비에서 끊기지 않고 이어 트는 메뉴 배경음. 게임 씬에 들어가면 서서히 끄고, 메뉴로 돌아오면 처음부터 다시 튼다.
    // 씬마다 두면 바뀔 때마다 처음부터 다시 나오므로 LoadingScreen처럼 실행 시 한 번만 만든다.
    // 게임 중 일시정지 메뉴가 설정 씬을 Additive로 열어도 활성 씬은 게임 씬이라 다시 켜지지 않는다.
    public sealed class MenuMusic : MonoBehaviour
    {
        private const string SettingsSceneName = "Settings";

        private MenuAudioSettings _settings;
        private AudioSource _source;
        private float _level;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var settings = Resources.Load<MenuAudioSettings>("MenuAudio");
            if (settings == null || settings.Music == null)
            {
                return;
            }

            var root = new GameObject("MenuMusic");
            DontDestroyOnLoad(root);
            root.AddComponent<MenuMusic>().Init(settings);
        }

        public static bool IsMenuScene(string sceneName)
        {
            return sceneName == NetworkSession.MenuSceneName
                || sceneName == NetworkSession.LobbySceneName
                || sceneName == SettingsSceneName;
        }

        private void Init(MenuAudioSettings settings)
        {
            _settings = settings;
            _source = gameObject.AddComponent<AudioSource>();
            _source.clip = settings.Music;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0f;
        }

        private void Update()
        {
            bool wanted = IsMenuScene(SceneManager.GetActiveScene().name);
            float fadeSeconds = wanted ? _settings.FadeInSeconds : _settings.FadeOutSeconds;
            _level = Mathf.MoveTowards(
                _level,
                wanted ? 1f : 0f,
                Time.unscaledDeltaTime / fadeSeconds
            );

            if (_level <= 0f)
            {
                if (_source.isPlaying)
                {
                    _source.Stop();
                }

                return;
            }

            if (!_source.isPlaying)
            {
                _source.Play();
            }

            // 설정에서 음악 볼륨을 바꾸면 바로 들리도록 매 프레임 곱한다.
            _source.volume = _level * _settings.MusicVolume * GameSettings.Current.MusicVolume;
        }
    }
}
