using FactoryEscape.Missions;
using FactoryEscape.Player;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneDeviceFocus : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _toggle;

        [SerializeField]
        private TMP_Text _label;
        private RestartDevice _device;
        private FirstPersonPlayerController _player;
        private bool _walking;
        private static TelephoneDeviceFocus _active;
        private TelephoneBoothDoor _door;
        public bool Walking => _walking;

        public static bool IsWalking(FirstPersonPlayerController player) =>
            _active != null && _active._walking && _active._player == player;

        public void OpenPhone(TelephoneBooth booth, FirstPersonPlayerController player)
        {
            _device = null;
            foreach (var device in RestartDevice.All)
            {
                if (device.BelongsTo(booth))
                {
                    _device = device;
                    break;
                }
            }
            _player = player;
            _walking = false;
            _toggle.gameObject.SetActive(true);
            _door = booth.GetComponentInChildren<TelephoneBoothDoor>();
            gameObject.SetActive(_device != null);
            _active = _device != null ? this : null;
        }

        public void ClosePhone()
        {
            if (_active == this)
            {
                _active = null;
            }
            _walking = false;
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_active == this)
            {
                _active = null;
            }
        }

        public bool HandleInput()
        {
            if (_device == null || !gameObject.activeSelf)
            {
                return false;
            }
            if (_walking)
            {
                return true;
            }
            _label.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                "restartLookDevice"
            );
            if (
                Input.GetMouseButtonDown(0)
                && RectTransformUtility.RectangleContainsScreenPoint(_toggle, Input.mousePosition)
            )
            {
                StartWalking();
                return true;
            }
            return false;
        }

        public void StartWalking()
        {
            if (_device == null || _walking)
            {
                return;
            }
            _walking = true;
            _toggle.gameObject.SetActive(false);
            if (_door != null && !_door.IsOpen)
            {
                _door.Interact(_player);
            }
        }
    }
}
