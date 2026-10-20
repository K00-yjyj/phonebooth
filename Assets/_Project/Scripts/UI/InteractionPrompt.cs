using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 게임 씬의 HUD에 붙인다. 내 캐릭터가 상호작용할 수 있는 대상을 바라보는 동안만 "[E] 상호작용"을 띄운다.
    // 판정은 E키와 같은 FirstPersonPlayerController.FindInteractable을 쓴다.
    [RequireComponent(typeof(HudController))]
    public sealed class InteractionPrompt : MonoBehaviour
    {
        private HudController _hud;
        private FirstPersonPlayerController _player;

        private void Awake()
        {
            _hud = GetComponent<HudController>();
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                var network = NetworkManager.Singleton;
                var playerObject =
                    network != null && network.LocalClient != null
                        ? network.LocalClient.PlayerObject
                        : null;
                _player =
                    playerObject != null
                        ? playerObject.GetComponent<FirstPersonPlayerController>()
                        : null;
            }

            _hud.SetInteractionVisible(_player != null && _player.FindInteractable() != null);
        }
    }
}
