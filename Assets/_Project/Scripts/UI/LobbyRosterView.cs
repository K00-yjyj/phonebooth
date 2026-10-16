using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 계약서 UI가 생기기 전까지 참가자 목록을 확인하는 임시 화면.
    public class LobbyRosterView : MonoBehaviour
    {
        [SerializeField]
        private LobbyRoster _roster;

        private void OnGUI()
        {
            if (!_roster.IsSpawned)
            {
                return;
            }

            var localClientId = NetworkManager.Singleton.LocalClientId;
            GUILayout.BeginArea(new Rect(20, 20, 300, 200), GUI.skin.box);
            // 텍스트 필드라서 참가 코드를 복사할 수 있다.
            GUILayout.TextField($"참가 코드: {NetworkSession.JoinCode}");
            GUILayout.Label($"참가자 {_roster.ClientIds.Count}/{NetworkSession.MaxPlayers}");
            foreach (var clientId in _roster.ClientIds)
            {
                var hostMark = clientId == NetworkManager.ServerClientId ? " (방장)" : "";
                var selfMark = clientId == localClientId ? " (나)" : "";
                GUILayout.Label($"플레이어 {clientId}{hostMark}{selfMark}");
            }
            GUILayout.EndArea();
        }
    }
}
