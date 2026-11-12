using FactoryEscape.Player;
using UnityEngine;

namespace FactoryEscape.Testing
{
    // 네트워크 없이 괴물 7종의 사망 점프스케어를 눌러 보는 테스트 씬 조작. 실제 게임과 같은 DeathJumpscarePresenter를 쓴다.
    public sealed class MonsterDeathJumpscarePreview : MonoBehaviour
    {
        [SerializeField]
        private MonsterJumpscareProfile[] _profiles = System.Array.Empty<MonsterJumpscareProfile>();

        [SerializeField]
        private Camera _viewCamera;

        private DeathJumpscarePresenter _playing;
        private string _lastPlayed = string.Empty;

        public int ProfileCount => _profiles.Length;

        public DeathJumpscarePresenter Playing => _playing;

        public void PlayForValidation(int index)
        {
            if (index < 0 || index >= _profiles.Length || _profiles[index] == null)
            {
                return;
            }

            if (_playing != null)
            {
                // Destroy는 프레임 끝에 지워지므로 같은 레이어의 새 연출에 섞이지 않게 바로 끈다.
                _playing.gameObject.SetActive(false);
                Destroy(_playing.gameObject);
            }

            _lastPlayed = _profiles[index].name;
            _playing = DeathJumpscarePresenter.Play(
                _profiles[index],
                _viewCamera,
                _viewCamera.transform.position,
                _viewCamera.transform.rotation
            );
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16f, 16f, 280f, Screen.height - 32f), GUI.skin.box);
            GUILayout.Label("사망 점프스케어 미리보기");
            for (int i = 0; i < _profiles.Length; i++)
            {
                if (_profiles[i] != null && GUILayout.Button(_profiles[i].name))
                {
                    PlayForValidation(i);
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label(
                _playing != null && _playing.IsPlaying ? $"재생 중: {_lastPlayed}" : "대기"
            );
            GUILayout.EndArea();
        }
    }
}
