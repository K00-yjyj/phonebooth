using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Testing
{
    public sealed class PlayerControllerNetworkTestBootstrap : MonoBehaviour
    {
        private void Start()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsListening)
            {
                return;
            }

            bool started = Application.isEditor
                ? networkManager.StartHost()
                : networkManager.StartClient();

            Debug.Log(
                $"[PlayerControllerTest] Started {(Application.isEditor ? "Host" : "Client")}: {started}"
            );
        }
    }
}
