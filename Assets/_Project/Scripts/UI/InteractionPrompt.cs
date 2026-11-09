using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 가까운 상호작용 물체 옆에 안내를 띄운다. 바라보는 대상이 있으면 그 대상을 우선한다.
    [RequireComponent(typeof(HudController))]
    public sealed class InteractionPrompt : MonoBehaviour
    {
        private HudController _hud;
        private FirstPersonPlayerController _player;
        private Camera _camera;
        private FlashlightModel _flashlight;
        private ElevatorDoor _startDoor;
        private BoxCollider _startArea;
        private PauseMenu _pause;
        private readonly System.Collections.Generic.HashSet<GameKeyAction> _shownActions = new();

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
                _camera = _player != null ? _player.GetComponentInChildren<Camera>(true) : null;
                _flashlight = null;
                _startDoor = null;
                _startArea = null;
                if (_player != null)
                {
                    _pause = FindFirstObjectByType<PauseMenu>();
                    FindStartElevator();
                }
            }

            if (
                _player == null
                || _player.IsDead
                || _camera == null
                || !_camera.isActiveAndEnabled
                || (_pause != null && _pause.CapturesInput)
            )
            {
                _hud.SetInteractionVisible(false);
                _hud.SetEquipmentVisible(false);
                _hud.HideActionHintsFrom(0);
                _hud.SetAimTarget(false);
                return;
            }

            // 전화 화면을 조작하는 동안 이동이 막히고 커서가 풀려도 내려놓기 안내는 남긴다.
            foreach (var booth in TelephoneBooth.All)
            {
                if (booth != null && booth.IsSpawned && booth.Holder == _player.OwnerClientId)
                {
                    _hud.SetEquipmentVisible(false);
                    _hud.HideActionHintsFrom(0);
                    _hud.SetAimTarget(false);
                    _hud.ShowInteractionAt(
                        _camera.ViewportToWorldPoint(new Vector3(0.16f, 0.035f, 1f)),
                        _camera,
                        "hudBoothHangUp"
                    );
                    return;
                }
            }

            if (
                FirstPersonPlayerController.InputBlocked
                || Cursor.lockState != CursorLockMode.Locked
            )
            {
                _hud.SetInteractionVisible(false);
                _hud.SetEquipmentVisible(false);
                _hud.HideActionHintsFrom(0);
                _hud.SetAimTarget(false);
                return;
            }

            UpdateEquipmentPrompt();
            UpdateActionPrompts();
            var heldPanel = SwitchboardPanel.FindHeldPanel(_player);
            if (heldPanel != null)
            {
                var socket = heldPanel.FindConnectionTarget(_player);
                var collider = socket != null ? socket.GetComponent<Collider>() : null;
                _hud.SetAimTarget(true, collider, _camera, available: socket != null);
                _hud.ShowInteractionAt(
                    collider != null
                        ? collider.bounds.center
                        : _camera.ViewportToWorldPoint(new Vector3(0.5f, 0.42f, 1f)),
                    _camera,
                    socket != null
                        ? socket.Instruction
                        : new InteractionInstruction("interactionWireReturn")
                );
                return;
            }
            var target = _player.FindInteractionCollider();
            if (target == null)
            {
                _hud.SetAimTarget(false);
                _hud.SetInteractionVisible(false);
                return;
            }

            var interactable = target.GetComponentInParent<IInteractable>();
            var instruction = interactable.Instruction;
            bool available = interactable.CanInteract(_player);
            // 모든 상호작용 대상에 조준점·테두리를 띄운다. 쓸 수 있으면 강조색, 정보 안내만이면 회백색이다.
            _hud.SetAimTarget(true, target, _camera, available);
            var hint = (interactable as Component)?.GetComponent<InteractionHint>();
            Vector3 position = hint != null ? hint.GetWorldPosition(target) : target.bounds.center;
            position += instruction.HintOffset;
            if (!available)
            {
                _hud.ShowInteractionAt(
                    position,
                    _camera,
                    instruction.UnavailableEntry,
                    instruction.Floor
                );
            }
            else if (hint != null && hint.HasCustomEntry)
            {
                _hud.ShowInteractionAt(position, _camera, hint.EntryKey, instruction.Floor);
            }
            else
            {
                _hud.ShowInteractionAt(position, _camera, instruction);
            }
        }

        private void FindStartElevator()
        {
            foreach (var door in FindObjectsByType<ElevatorDoor>(FindObjectsSortMode.None))
            {
                for (var room = door.transform.parent; room != null; room = room.parent)
                {
                    if (!room.name.Contains("ElevatorEntry_A"))
                    {
                        continue;
                    }

                    _startDoor = door;
                    foreach (var area in room.GetComponentsInChildren<BoxCollider>(true))
                    {
                        if (area.name == "BoardingArea")
                        {
                            _startArea = area;
                            return;
                        }
                    }
                }
            }
        }

        private void UpdateActionPrompts()
        {
            _shownActions.Clear();
            int count = 0;
            foreach (var interaction in KeyInteraction.Active)
            {
                if (interaction.Action == null || !_shownActions.Add(interaction.Action))
                {
                    continue;
                }

                var target = KeyInteraction.FindTarget(interaction.Action, _player, _camera);
                if (target != null && target.ShowHint)
                {
                    Vector3 viewport = _camera.WorldToViewportPoint(target.WorldPosition);
                    if (
                        viewport.z > 0f
                        && viewport.x >= 0f
                        && viewport.x <= 1f
                        && viewport.y >= 0f
                        && viewport.y <= 1f
                    )
                    {
                        _hud.ShowActionAt(count++, target, _camera);
                    }
                }
            }

            _hud.HideActionHintsFrom(count);
        }

        private void UpdateEquipmentPrompt()
        {
            var flashlights = Flashlights.Instance;
            if (flashlights == null || !flashlights.IsSpawned)
            {
                _hud.SetEquipmentVisible(false);
                return;
            }

            if (_flashlight == null)
            {
                _flashlight = _player.GetComponentInChildren<FlashlightModel>();
            }

            if (_flashlight == null)
            {
                _hud.SetEquipmentVisible(false);
                return;
            }

            bool showToggle = false;
            if (_startDoor != null && _startDoor.IsOpen && _startArea != null)
            {
                var area = new Bounds(_startArea.center, _startArea.size);
                showToggle = area.Contains(
                    _startArea.transform.InverseTransformPoint(_player.transform.position)
                );
            }

            // 숫자 키로 배터리 칸을 골랐을 때만 재장전을 안내한다. 입력 판정(Flashlights)과 같은 조건이다.
            ulong clientId = _player.OwnerClientId;
            bool showReload =
                flashlights.GetCharge(clientId) < 1f
                && Flashlights.IsBatterySlot(clientId, HotbarView.SelectedSlot);

            string entry = showToggle ? "hudStartEquipment" : "hudFlashlightReload";
            if (showToggle && showReload)
            {
                entry = "hudStartEquipmentControls";
            }

            Vector3 point = showToggle
                ? _camera.ViewportToWorldPoint(new Vector3(0.31f, 0.45f, 1f))
                : _flashlight.transform.position;
            Vector3 viewport = _camera.WorldToViewportPoint(point);
            if (
                (!showToggle && !showReload)
                || viewport.z <= 0f
                || viewport.x < 0f
                || viewport.x > 1f
                || viewport.y < 0f
                || viewport.y > 1f
            )
            {
                _hud.SetEquipmentVisible(false);
                return;
            }

            _hud.ShowEquipmentAt(
                point,
                _camera,
                entry,
                GameKeyAction.Find(
                    showToggle ? GameKeyAction.FlashlightToggle : GameKeyAction.FlashlightReload
                )
            );
        }

        private void OnDisable()
        {
            _hud.SetAimTarget(false);
            _hud.SetInteractionVisible(false);
            _hud.SetEquipmentVisible(false);
            _hud.HideActionHintsFrom(0);
        }
    }
}
