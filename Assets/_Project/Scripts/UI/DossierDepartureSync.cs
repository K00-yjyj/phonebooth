using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // Presentation cue only: LobbyRoster retains ownership of readiness and scene loading.
    public sealed class DossierDepartureSync : NetworkBehaviour
    {
        public void StartForClients()
        {
            if (IsSpawned && IsServer && GetComponent<LobbyRoster>().AllSigned)
            {
                BeginDepartureRpc();
            }
        }

        [Rpc(SendTo.NotServer)]
        private void BeginDepartureRpc()
        {
            var dossier = FindFirstObjectByType<LobbyDossier>();
            if (dossier != null)
            {
                dossier.FollowDeparture();
            }
        }
    }
}
