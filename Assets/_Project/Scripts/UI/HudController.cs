using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.UI
{
    public sealed class HudController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField]
        private UnityEngine.UI.Slider _flashlightBar;

        [SerializeField]
        private UnityEngine.UI.Slider _staminaBar;

        [SerializeField]
        private TMPro.TMP_Text _batteryCountText;

        [SerializeField]
        private TMPro.TMP_Text _interactionPrompt;

        [SerializeField]
        private TMPro.TMP_Text _alertText;

        [Header("Test Values")]
        [SerializeField, Range(0f, 100f)]
        private float _flashlightPercent = 100f;

        [SerializeField, Range(0f, 100f)]
        private float _staminaPercent = 100f;

        [SerializeField]
        private bool _hasBattery;

        [SerializeField]
        private bool _showInteraction = true;

        [SerializeField, InspectorName("Interaction Entry Key")]
        private string _interactionMessage = "hudInteract";

        [SerializeField]
        private bool _showAlert;

        [SerializeField, InspectorName("Alert Entry Key")]
        private string _alertMessage = "hudBatteryLow";

        private LocalizeStringEvent _interactionLocalization;
        private LocalizeStringEvent _alertLocalization;

        private void Awake()
        {
            if (_interactionPrompt != null)
            {
                _interactionLocalization = _interactionPrompt.GetComponent<LocalizeStringEvent>();
            }

            if (_alertText != null)
            {
                _alertLocalization = _alertText.GetComponent<LocalizeStringEvent>();
            }
        }

        private void OnEnable()
        {
            GameSettings.Changed += RefreshInteractionKey;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= RefreshInteractionKey;
        }

        private void Start()
        {
            ApplyTestValues();
        }

        [ContextMenu("Apply Test Values")]
        private void ApplyTestValues()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_flashlightBar != null)
            {
                _flashlightBar.SetValueWithoutNotify(_flashlightPercent);
            }

            if (_staminaBar != null)
            {
                _staminaBar.SetValueWithoutNotify(_staminaPercent);
            }

            if (_batteryCountText != null)
            {
                _batteryCountText.text = _hasBattery ? "1 / 1" : "0 / 1";
            }

            if (_interactionPrompt != null)
            {
                if (_interactionLocalization != null)
                {
                    _interactionLocalization.StringReference.TableEntryReference =
                        _interactionMessage;
                    RefreshInteractionKey();
                }

                _interactionPrompt.gameObject.SetActive(_showInteraction);
            }

            if (_alertText != null)
            {
                if (_alertLocalization != null)
                {
                    _alertLocalization.StringReference.TableEntryReference = _alertMessage;
                    _alertLocalization.RefreshString();
                }

                _alertText.gameObject.SetActive(_showAlert);
            }
        }

        // 바라보는 대상이 있을 때만 "[E] 상호작용"을 띄운다. InteractionPrompt가 매 프레임 부른다.
        public void SetInteractionVisible(bool visible)
        {
            if (_interactionPrompt != null && _interactionPrompt.gameObject.activeSelf != visible)
            {
                _interactionPrompt.gameObject.SetActive(visible);
            }
        }

        private void RefreshInteractionKey()
        {
            if (
                _interactionLocalization != null
                && _interactionLocalization.StringReference.TryGetValue("key", out var variable)
                && variable is StringVariable key
            )
            {
                key.Value = GameSettings.GetKey(GameControlAction.Interact).ToString();
                _interactionLocalization.RefreshString();
            }
        }
    }
}
