using FactoryEscape.Items;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Components;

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
        private UnityEngine.UI.Slider _healthBar;

        [SerializeField]
        private TMPro.TMP_Text _healthLabel;

        [SerializeField]
        private TMPro.TMP_Text _interactionPrompt;

        [SerializeField]
        private TMPro.TMP_Text _alertText;

        [Header("Death Appearance")]
        [SerializeField]
        private CanvasGroup _statusGroup;

        [SerializeField]
        private CanvasGroup _inventoryGroup;

        [SerializeField, Range(0f, 1f)]
        private float _deadOpacity = 0.4f;

        [Header("Test Values")]
        [SerializeField, Range(0f, 100f)]
        private float _flashlightPercent = 100f;

        [SerializeField, Range(0f, 100f)]
        private float _staminaPercent = 100f;

        [SerializeField]
        private bool _showInteraction = true;

        [SerializeField, InspectorName("Interaction Entry Key")]
        private string _interactionMessage = "hudInteract";

        [SerializeField]
        private bool _showAlert;

        [SerializeField, InspectorName("Alert Entry Key")]
        private string _alertMessage = "hudBatteryLow";

        private const string HealthEntryKey = "hudHealth";
        private const string DeadEntryKey = "hudDead";

        private LocalizeStringEvent _interactionLocalization;
        private LocalizeStringEvent _alertLocalization;
        private LocalizeStringEvent _healthLocalization;
        private FirstPersonPlayerController _localPlayer;
        private PlayerHealth _localHealth;
        private bool _deadShown;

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

            if (_healthLabel != null)
            {
                _healthLocalization = _healthLabel.GetComponent<LocalizeStringEvent>();
            }
        }

        private void Start()
        {
            ApplyTestValues();
        }

        // 게임 중에는 내 캐릭터의 스태미너·손전등 잔량을 보여 준다. 캐릭터가 없는 테스트 씬에서는 시험값을 그대로 둔다.
        private void Update()
        {
            UpdateFlashlight();

            if (_localPlayer == null)
            {
                var network = NetworkManager.Singleton;
                var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
                _localPlayer =
                    playerObject != null
                        ? playerObject.GetComponent<FirstPersonPlayerController>()
                        : null;
                _localHealth =
                    playerObject != null ? playerObject.GetComponent<PlayerHealth>() : null;
            }

            if (_localPlayer != null && _staminaBar != null)
            {
                _staminaBar.SetValueWithoutNotify(_localPlayer.StaminaRatio * _staminaBar.maxValue);
            }

            UpdateHealth();
            UpdateDeathOpacity();
        }

        private void UpdateDeathOpacity()
        {
            float opacity = _localHealth != null && _localHealth.IsDead ? _deadOpacity : 1f;
            if (_statusGroup != null && _statusGroup.alpha != opacity)
            {
                _statusGroup.alpha = opacity;
            }

            if (_inventoryGroup != null && _inventoryGroup.alpha != opacity)
            {
                _inventoryGroup.alpha = opacity;
            }
        }

        // 남은 목숨(맞을 수 있는 횟수)을 바로 보여 주고, 죽으면 라벨을 "사망"으로 바꾼다.
        private void UpdateHealth()
        {
            if (_localHealth == null || _healthBar == null)
            {
                return;
            }

            float remaining =
                (float)(_localHealth.MaxHits - _localHealth.Hits) / _localHealth.MaxHits;
            _healthBar.SetValueWithoutNotify(remaining * _healthBar.maxValue);

            bool dead = _localHealth.IsDead;
            if (dead == _deadShown || _healthLocalization == null)
            {
                return;
            }

            _deadShown = dead;
            _healthLocalization.StringReference.TableEntryReference = dead
                ? DeadEntryKey
                : HealthEntryKey;
            _healthLocalization.RefreshString();
        }

        // 잔량이 부족 기준 아래면 "배터리 부족" 알림을 띄운다.
        private void UpdateFlashlight()
        {
            var flashlights = Flashlights.Instance;
            if (flashlights == null)
            {
                return;
            }

            float charge = flashlights.GetCharge(flashlights.NetworkManager.LocalClientId);
            if (_flashlightBar != null)
            {
                _flashlightBar.SetValueWithoutNotify(charge * _flashlightBar.maxValue);
            }

            bool low = charge < flashlights.LowCharge;
            if (_alertText != null && _alertText.gameObject.activeSelf != low)
            {
                _alertText.gameObject.SetActive(low);
            }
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

            if (_interactionPrompt != null)
            {
                if (_interactionLocalization != null)
                {
                    _interactionLocalization.StringReference.TableEntryReference =
                        _interactionMessage;
                    _interactionLocalization.RefreshString();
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
    }
}
