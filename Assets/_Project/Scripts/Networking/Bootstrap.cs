using System.Collections;
using FactoryEscape.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Networking
{
    // NetworkManager를 한 번만 만들기 위한 첫 씬에서 메뉴 씬으로 넘어간다.
    public class Bootstrap : MonoBehaviour
    {
        [SerializeField]
        private string _firstSceneName = "MainMenu";

        // 방 정원. 로비 계약서 도장 자리(4)보다 크면 넘치는 자리는 자동 서명되고 엘리베이터 안 두 열 사이에 스폰된다.
        [SerializeField, Min(1)]
        private int _maxPlayers = 4;

        private void Awake()
        {
            NetworkSession.MaxPlayers = _maxPlayers;
        }

        private IEnumerator Start()
        {
            // 방 목록에서 고른 역할(작업자·외부 관전자)을 서버가 접속 승인 때 확인한다(S15P31E107-617).
            SpectatorAdmission.Configure(Unity.Netcode.NetworkManager.Singleton);
            // 새 버전이 있으면 받아서 새 버전으로 다시 켜므로 메뉴로 넘어가지 않는다.
            yield return VelopackStartup.UpdateBeforePlay();
            SceneManager.LoadScene(_firstSceneName);
            NetworkSession.CheckRelayProtocolInBackground();
        }
    }
}
