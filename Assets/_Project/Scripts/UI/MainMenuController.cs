using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class MainMenuController : MonoBehaviour
    {
        public void OnCreateRoomClicked()
        {
            Debug.Log("CREATE ROOM clicked", this);
        }

        public void OnJoinRoomClicked()
        {
            Debug.Log("JOIN ROOM clicked", this);
        }

        public void OnSettingsClicked()
        {
            Debug.Log("SETTINGS clicked", this);
        }

        public void OnExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
