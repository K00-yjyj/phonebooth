using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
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
        private UnityEngine.UI.Slider _healthBar;

        [SerializeField]
        private TMPro.TMP_Text _healthLabel;

        [SerializeField]
        private TMPro.TMP_Text _interactionPrompt;

        [SerializeField]
        private TMPro.TMP_Text _alertText;

        [SerializeField]
        private TMPro.TMP_Text _missionProgress;

        [Header("Interaction Prompt")]
        [SerializeField]
        private Vector2 _interactionOffset = new Vector2(0f, 36f);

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
        private const float InteractionFontSize = 38f;
        private const float InteractionOutlineWidth = 0.08f;
        private const string MissionCountLinkId = "hud-completed-count";
        private const float MissionPulseDuration = 0.8f;
        private const float MissionPulseScale = 1.08f;
        private static readonly Color _missionPulseColor = new Color32(255, 244, 212, 255);

        private LocalizeStringEvent _interactionLocalization;
        private LocalizeStringEvent _alertLocalization;
        private LocalizeStringEvent _healthLocalization;
        private Canvas _canvas;
        private Canvas _rootCanvas;
        private RectTransform _interactionParent;
        private readonly IntVariable _interactionFloor = new IntVariable();
        private readonly System.Collections.Generic.Dictionary<
            LocalizeStringEvent,
            UnityEngine.Localization.LocalizedString
        > _promptActionNames = new();
        private TMPro.TMP_Text _equipmentPrompt;
        private LocalizeStringEvent _equipmentLocalization;
        private readonly StringVariable _toggleKey = new StringVariable();
        private readonly StringVariable _reloadKey = new StringVariable();
        private readonly StringVariable _pdaKey = new StringVariable();
        private readonly StringVariable _emoteKey = new StringVariable();
        private readonly System.Collections.Generic.List<TMPro.TMP_Text> _actionPrompts = new();
        private readonly System.Collections.Generic.Dictionary<
            TMPro.TMP_Text,
            UnityEngine.UI.Image
        > _promptBackdrops = new();
        private FirstPersonPlayerController _localPlayer;
        private InteractionAimGraphic _aimGraphic;
        private PlayerHealth _localHealth;
        private bool _deadShown;
        private PdaController _pda;
        private int _completedMissions = -1;
        private int _missionTarget = -1;
        private Locale _missionLocale;
        private MissionDirector _missionDirector;
        private float _missionPulseStartedAt = -1f;
        private int _missionCountStart;
        private int _missionCountLength;
        private Vector2 _statusPosition;

        private void Awake()
        {
            if (_statusGroup != null)
            {
                _statusPosition = ((RectTransform)_statusGroup.transform).anchoredPosition;
            }
            if (_interactionPrompt != null)
            {
                _interactionPrompt.fontSize = InteractionFontSize;
                _interactionLocalization = _interactionPrompt.GetComponent<LocalizeStringEvent>();
                _canvas = _interactionPrompt.GetComponentInParent<Canvas>();
                _interactionParent = _interactionPrompt.rectTransform.parent as RectTransform;
                if (_interactionLocalization != null)
                {
                    _interactionLocalization.StringReference.Add("floor", _interactionFloor);
                }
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
            // 외부 관전자는 캐릭터가 없어 작업자 HUD(시험값)를 보이지 않는다. 관전 화면은 SpectatorObserverHud가 그린다.
            if (_rootCanvas == null)
            {
                _rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            }

            bool observer = SpectatorSlot.IsLocalSpectator;
            if (_rootCanvas != null && _rootCanvas.enabled == observer)
            {
                _rootCanvas.enabled = !observer;
            }

            if (observer)
            {
                return;
            }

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
            UpdateMissionProgress();
            if (_statusGroup != null)
            {
                ((RectTransform)_statusGroup.transform).anchoredPosition =
                    _statusPosition + Vector2.down * RuntimeDiagnostics.HudTopInset;
            }
        }

        private void UpdateMissionProgress()
        {
            if (_missionProgress == null)
            {
                return;
            }

            if (_pda == null)
            {
                _pda = FindFirstObjectByType<PdaController>();
            }

            var director = MissionDirector.Instance;
            var locale = LocalizationSettings.SelectedLocale;
            bool ready = director != null && director.Target > 0;
            bool visible = ready && (_pda == null || !_pda.IsOpen);
            if (!visible)
            {
                CancelMissionPulse();
            }
            if (_missionProgress.gameObject.activeSelf != visible)
            {
                _missionProgress.gameObject.SetActive(visible);
            }

            if (!ready)
            {
                _missionDirector = null;
                _completedMissions = -1;
                _missionTarget = -1;
                _missionLocale = null;
                return;
            }

            if (
                _missionDirector == director
                && _completedMissions == director.Completed
                && _missionTarget == director.Target
                && _missionLocale == locale
            )
            {
                return;
            }

            bool completed =
                visible
                && _missionDirector == director
                && _missionTarget == director.Target
                && _missionLocale == locale
                && _completedMissions >= 0
                && director.Completed > _completedMissions;
            CancelMissionPulse();
            _missionDirector = director;
            _completedMissions = director.Completed;
            _missionTarget = director.Target;
            _missionLocale = locale;
            string progress = LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                "hudMissionProgress"
            );
            progress = progress.Replace("{0}", $"<link=\"{MissionCountLinkId}\">{{0}}</link>");
            _missionProgress.SetText(progress, _completedMissions, _missionTarget);
            if (completed)
            {
                _missionProgress.ForceMeshUpdate();
                var info = _missionProgress.textInfo;
                for (int i = 0; i < info.linkCount; i++)
                {
                    var link = info.linkInfo[i];
                    if (link.GetLinkID() == MissionCountLinkId)
                    {
                        _missionCountStart = link.linkTextfirstCharacterIndex;
                        _missionCountLength = link.linkTextLength;
                        _missionPulseStartedAt = Time.unscaledTime;
                        break;
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (_missionPulseStartedAt < 0f)
            {
                return;
            }

            float progress = (Time.unscaledTime - _missionPulseStartedAt) / MissionPulseDuration;
            if (!_missionProgress.isActiveAndEnabled || progress >= 1f)
            {
                CancelMissionPulse();
                return;
            }

            // 매 프레임 원본 메시에서 시작해 크기와 색상이 누적되지 않게 한다.
            _missionProgress.ForceMeshUpdate();
            var info = _missionProgress.textInfo;
            int end = Mathf.Min(_missionCountStart + _missionCountLength, info.characterCount);
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            bool hasDigits = false;
            for (int i = _missionCountStart; i < end; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }
                min = Vector3.Min(min, character.bottomLeft);
                max = Vector3.Max(max, character.topRight);
                hasDigits = true;
            }
            if (!hasDigits)
            {
                return;
            }

            float scale = 1f;
            float highlight = 1f;
            if (progress < 0.15f)
            {
                highlight = Mathf.SmoothStep(0f, 1f, progress / 0.15f);
                scale = Mathf.Lerp(1f, MissionPulseScale, highlight);
            }
            else if (progress < 0.35f)
            {
                scale = Mathf.Lerp(
                    MissionPulseScale,
                    1f,
                    Mathf.SmoothStep(0f, 1f, (progress - 0.15f) / 0.2f)
                );
            }
            else
            {
                highlight = 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.35f) / 0.65f);
            }

            var center = (min + max) * 0.5f;
            for (int i = _missionCountStart; i < end; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }
                var mesh = info.meshInfo[character.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                {
                    int vertex = character.vertexIndex + corner;
                    mesh.vertices[vertex] = center + (mesh.vertices[vertex] - center) * scale;
                    Color32 original = mesh.colors32[vertex];
                    Color32 color = Color.Lerp(original, _missionPulseColor, highlight);
                    color.a = original.a;
                    mesh.colors32[vertex] = color;
                }
            }
            _missionProgress.UpdateVertexData(
                TMPro.TMP_VertexDataUpdateFlags.Vertices | TMPro.TMP_VertexDataUpdateFlags.Colors32
            );
        }

        private void CancelMissionPulse()
        {
            if (_missionPulseStartedAt >= 0f && _missionProgress != null)
            {
                _missionProgress.ForceMeshUpdate(true);
            }
            _missionPulseStartedAt = -1f;
        }

        private void OnDisable()
        {
            CancelMissionPulse();
            _missionDirector = null;
            _completedMissions = -1;
            _missionTarget = -1;
            _missionLocale = null;
        }

        private void UpdateDeathOpacity()
        {
            float opacity = _localHealth != null && _localHealth.IsDead ? _deadOpacity : 1f;
            if (_localPlayer != null && _localPlayer.IsSpectating)
            {
                opacity = 0f;
            }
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

            bool low =
                charge < flashlights.LowCharge
                && (_localPlayer == null || !_localPlayer.IsSpectating);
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

                SetPromptVisible(_interactionPrompt, _showInteraction);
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

        public void ShowInteractionAt(
            Vector3 worldPosition,
            Camera viewCamera,
            string entryKey = "hudInteract",
            int floor = 0
        )
        {
            _interactionFloor.Value = floor;
            SetPromptEntry(_interactionLocalization, entryKey);
            PositionPrompt(_interactionPrompt, worldPosition, viewCamera);
        }

        // 조준 중인 상호작용 대상의 조준점·테두리. available이면 강조색, 아니면 회백색이다.
        public void SetAimTarget(
            bool visible,
            Collider target = null,
            Camera view = null,
            bool available = false
        )
        {
            if (_aimGraphic == null && visible && _canvas != null)
            {
                var aim = new GameObject("InteractionAim", typeof(RectTransform));
                aim.transform.SetParent(_canvas.transform, false);
                var rect = (RectTransform)aim.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                _aimGraphic = aim.AddComponent<InteractionAimGraphic>();
                _aimGraphic.raycastTarget = false;
            }
            if (_aimGraphic != null)
            {
                _aimGraphic.gameObject.SetActive(visible);
                if (visible)
                {
                    _aimGraphic.SetTarget(target, view, available);
                }
            }
        }

        public void ShowInteractionAt(
            Vector3 worldPosition,
            Camera viewCamera,
            InteractionInstruction instruction
        )
        {
            if (!instruction.IsValid)
            {
                SetInteractionVisible(false);
                return;
            }

            SetInstruction(_interactionLocalization, instruction);
            PositionPrompt(_interactionPrompt, worldPosition, viewCamera);
        }

        private void SetInstruction(
            LocalizeStringEvent localization,
            InteractionInstruction instruction
        )
        {
            if (localization == null || !instruction.IsValid)
            {
                return;
            }

            if (!_promptActionNames.TryGetValue(localization, out var action))
            {
                action = new UnityEngine.Localization.LocalizedString(
                    "Frontend",
                    instruction.ActionEntry
                );
                action.Add("floor", new IntVariable());
                _promptActionNames.Add(localization, action);
                localization.StringReference["action"] = action;
            }

            ((IntVariable)action["floor"]).Value = instruction.Floor;
            action.TableEntryReference = instruction.ActionEntry;
            SetPromptEntry(localization, instruction.TemplateEntry);
        }

        public void ShowEquipmentAt(
            Vector3 worldPosition,
            Camera viewCamera,
            string entryKey,
            GameKeyAction action
        )
        {
            if (_pda != null && _pda.IsOpen)
            {
                SetEquipmentVisible(false);
                return;
            }

            if (_equipmentPrompt == null && _interactionPrompt != null)
            {
                _equipmentPrompt = Instantiate(_interactionPrompt, _interactionParent);
                _equipmentPrompt.name = "EquipmentPrompt";
                _equipmentLocalization = _equipmentPrompt.GetComponent<LocalizeStringEvent>();
                _equipmentLocalization.StringReference.Add("toggleKey", _toggleKey);
                _equipmentLocalization.StringReference.Add("reloadKey", _reloadKey);
                _equipmentLocalization.StringReference.Add("pdaKey", _pdaKey);
                _equipmentLocalization.StringReference.Add("emoteKey", _emoteKey);
            }

            _toggleKey.Value = GameSettings.FormatKey(
                GameSettings.GetKey(GameKeyAction.FlashlightToggle)
            );
            _reloadKey.Value = GameSettings.FormatKey(
                GameSettings.GetKey(GameKeyAction.FlashlightReload)
            );
            _pdaKey.Value = GameSettings.FormatKey(GameSettings.GetKey(GameKeyAction.PdaToggle));
            _emoteKey.Value = GameSettings.FormatKey(GameSettings.GetKey(PlayerEmotes.WheelAction));
            if (_equipmentPrompt != null)
            {
                _equipmentPrompt.GetComponent<KeyBindingHint>().SetAction(action);
            }

            SetPromptEntry(_equipmentLocalization, entryKey);
            PositionPrompt(_equipmentPrompt, worldPosition, viewCamera);
        }

        public void ShowActionAt(int index, KeyInteraction interaction, Camera viewCamera)
        {
            if (_interactionPrompt == null)
            {
                return;
            }

            if (index == _actionPrompts.Count)
            {
                var label = Instantiate(_interactionPrompt, _interactionParent);
                label.name = "KeyActionPrompt";
                _actionPrompts.Add(label);
            }

            var prompt = _actionPrompts[index];
            prompt.GetComponent<KeyBindingHint>().SetAction(interaction.Action);
            SetInstruction(
                prompt.GetComponent<LocalizeStringEvent>(),
                interaction.Action.Instruction
            );
            PositionPrompt(prompt, interaction.WorldPosition, viewCamera);
        }

        public void HideActionHintsFrom(int index)
        {
            for (int i = index; i < _actionPrompts.Count; i++)
            {
                SetPromptVisible(_actionPrompts[i], false);
            }
        }

        private static void SetPromptEntry(LocalizeStringEvent localization, string entryKey)
        {
            if (
                localization != null
                && localization.StringReference.TableEntryReference.Key != entryKey
            )
            {
                localization.StringReference.TableEntryReference = entryKey;
                localization.RefreshString();
            }
        }

        private void PositionPrompt(TMPro.TMP_Text label, Vector3 worldPosition, Camera viewCamera)
        {
            if (label == null || _canvas == null || _interactionParent == null)
            {
                return;
            }

            Vector3 screen = viewCamera.WorldToScreenPoint(worldPosition);
            Camera canvasCamera =
                _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _interactionParent,
                    screen,
                    canvasCamera,
                    out Vector2 point
                )
            )
            {
                SetPromptVisible(label, false);
                return;
            }

            SetPromptVisible(label, true);
            if (
                label.fontSharedMaterial != null
                && label.fontSharedMaterial.HasProperty(TMPro.ShaderUtilities.ID_OutlineWidth)
                && !Mathf.Approximately(label.outlineWidth, InteractionOutlineWidth)
            )
            {
                // 현재 언어의 폰트 재질을 사용해 이전 언어의 아틀라스가 재사용되지 않게 한다.
                var material = label.fontMaterial;
                material.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, Color.black);
                material.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, InteractionOutlineWidth);
                label.UpdateMeshPadding();
                label.havePropertiesChanged = true;
            }

            Rect bounds = _interactionParent.rect;
            float halfWidth = Mathf.Min(label.preferredWidth * 0.5f + 12f, bounds.width * 0.5f);
            float height = Mathf.Min(label.preferredHeight + 12f, bounds.height);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            point += _interactionOffset;
            point.x = Mathf.Clamp(point.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
            point.y = Mathf.Clamp(point.y, bounds.yMin, bounds.yMax - height);
            label.rectTransform.localPosition = new Vector3(point.x, point.y, 0f);
            if (label.havePropertiesChanged)
            {
                label.ForceMeshUpdate();
            }

            if (!_promptBackdrops.TryGetValue(label, out var backdrop))
            {
                var backdropObject = new GameObject(
                    label.name + "Backdrop",
                    typeof(RectTransform),
                    typeof(UnityEngine.UI.Image)
                );
                backdropObject.transform.SetParent(_interactionParent, false);
                backdropObject.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
                backdrop = backdropObject.GetComponent<UnityEngine.UI.Image>();
                backdrop.color = new Color(0f, 0f, 0f, 0.45f);
                backdrop.raycastTarget = false;
                _promptBackdrops.Add(label, backdrop);
            }

            var backdropRect = backdrop.rectTransform;
            backdropRect.anchorMin = label.rectTransform.anchorMin;
            backdropRect.anchorMax = label.rectTransform.anchorMax;
            backdropRect.pivot = new Vector2(0.5f, 0.5f);
            Bounds textBounds = label.textBounds;
            backdropRect.sizeDelta = new Vector2(
                Mathf.Min(textBounds.size.x + 24f, bounds.width),
                Mathf.Min(textBounds.size.y + 12f, bounds.height)
            );
            backdropRect.position = label.rectTransform.TransformPoint(textBounds.center);
            backdrop.gameObject.SetActive(true);
        }

        private void SetPromptVisible(TMPro.TMP_Text label, bool visible)
        {
            if (label == null)
            {
                return;
            }

            if (label.gameObject.activeSelf != visible)
            {
                label.gameObject.SetActive(visible);
            }

            if (_promptBackdrops.TryGetValue(label, out var backdrop))
            {
                backdrop.gameObject.SetActive(visible);
            }
        }

        public void SetEquipmentVisible(bool visible)
        {
            SetPromptVisible(_equipmentPrompt, visible);
        }

        public void SetInteractionVisible(bool visible)
        {
            SetPromptVisible(_interactionPrompt, visible);
        }
    }
}
