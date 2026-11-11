using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Audio
{
    // 내 캐릭터에서만 트는 게임 배경음. 평소엔 탐색·긴장 음악, 괴물이 나를 쫓으면 추격 음악으로 서서히 넘어간다.
    // 추격 음악은 쫓기는 사람에게만 튼다(기획서 BGM). 페이드 중에도 설정 변경이 반영되도록 Music 볼륨을 매 프레임 곱한다.
    [RequireComponent(typeof(NetworkObject))]
    public sealed class GameMusic : MonoBehaviour
    {
        [SerializeField]
        private AudioSource _exploreSource;

        [SerializeField]
        private AudioSource _chaseSource;

        [SerializeField]
        private float _exploreVolume = 0.5f;

        [SerializeField]
        private float _chaseVolume = 0.8f;

        // 추격 음악이 0에서 최대 볼륨까지 커지는 시간.
        [SerializeField]
        private float _chaseFadeInSeconds = 5f;

        [SerializeField]
        private float _chaseFadeOutSeconds = 1f;

        [SerializeField]
        private float _exploreFadeSeconds = 3f;

        private NetworkObject _networkObject;
        private float _exploreLevel;
        private float _chaseLevel;

        private void Awake()
        {
            _networkObject = GetComponent<NetworkObject>();
        }

        private void Update()
        {
            if (
                !_networkObject.IsSpawned
                || !_networkObject.IsOwner
                || SceneManager.GetActiveScene().name != NetworkSession.GameSceneName
            )
            {
                return;
            }

            bool chased = MonsterChaseSync.IsChasing(_networkObject.OwnerClientId);
            float deltaTime = Time.deltaTime;
            float chaseFade = chased ? _chaseFadeInSeconds : _chaseFadeOutSeconds;
            _chaseLevel = Mathf.MoveTowards(_chaseLevel, chased ? 1f : 0f, deltaTime / chaseFade);
            _exploreLevel = Mathf.MoveTowards(
                _exploreLevel,
                chased ? 0f : 1f,
                deltaTime / _exploreFadeSeconds
            );

            float music = GameSettings.Current.MusicVolume;
            // 탐색 음악은 추격 중에도 멈추지 않고 소리만 줄여 이어 듣게 한다.
            if (!_exploreSource.isPlaying)
            {
                _exploreSource.Play();
            }

            _exploreSource.volume = _exploreLevel * _exploreVolume * music;

            // 추격 음악은 다 줄어들면 멈춰서 다음 추격 때 처음부터 시작한다.
            if (_chaseLevel <= 0f)
            {
                _chaseSource.Stop();
                return;
            }

            if (!_chaseSource.isPlaying)
            {
                _chaseSource.Play();
            }

            _chaseSource.volume = _chaseLevel * _chaseVolume * music;
        }
    }
}
