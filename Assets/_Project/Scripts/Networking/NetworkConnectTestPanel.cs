using System;
using System.Threading.Tasks;
using UnityEngine;

namespace FactoryEscape.Networking
{
    // 메인 메뉴가 연결되기 전까지 방 생성·참가를 시험하는 임시 화면. Sandbox 씬에서만 사용한다.
    public class NetworkConnectTestPanel : MonoBehaviour
    {
        private string _joinCode = "";
        private bool _isConnecting;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(20, 20, 240, 120), GUI.skin.box);
            GUI.enabled = !_isConnecting;
            if (GUILayout.Button("방 만들기"))
            {
                Connect(NetworkSession.StartHost());
            }

            _joinCode = GUILayout.TextField(_joinCode);
            if (GUILayout.Button("참가"))
            {
                Connect(NetworkSession.JoinGame(_joinCode.Trim()));
            }
            GUI.enabled = true;
            GUILayout.EndArea();
        }

        private async void Connect(Task connecting)
        {
            _isConnecting = true;
            try
            {
                await connecting;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _isConnecting = false;
            }
        }
    }
}
