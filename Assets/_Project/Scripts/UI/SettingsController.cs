using System;
using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace FactoryEscape.UI
{
    public sealed class SettingsController : MonoBehaviour
    {
        [SerializeField]
        private GameObject[] _pages;

        [SerializeField]
        private UnityEngine.UI.Button[] _tabs;

        [SerializeField]
        private UnityEngine.UI.Slider[] _sliders;

        [SerializeField]
        private TMP_Text[] _values;

        [SerializeField]
        private UnityEngine.UI.Button[] _keyButtons;

        [SerializeField]
        private TMP_Dropdown _language;

        [SerializeField]
        private TMP_Dropdown _microphone;

        [SerializeField]
        private TMP_Dropdown _frameRate;

        [SerializeField]
        private TMP_Dropdown _graphicsQuality;

        [SerializeField]
        private TMP_Dropdown _graphicsApi;

        [SerializeField]
        private TMP_Dropdown _crouchMode;

        [SerializeField]
        private TMP_Dropdown _displayMode;

        [SerializeField]
        private TMP_Dropdown _resolution;

        [SerializeField]
        private TMP_Dropdown _diagnosticsDisplay;

        [SerializeField]
        private TMP_Dropdown[] _diagnosticMetrics;

        [SerializeField]
        private UnityEngine.UI.Button _apply;

        [SerializeField]
        private UnityEngine.UI.Button _microphoneTest;

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private TMP_Text _keyHint;

        [SerializeField]
        private TMP_Text _microphoneHint;

        [SerializeField]
        private UnityEngine.UI.Image _microphoneMeter;

        [SerializeField]
        private GameObject _unsavedDialog;

        private static readonly int[] _frameRates = { 30, 60, 120, 144, -1 };
        private static readonly string[] _displayModeKeys =
        {
            "displayBorderless",
            "displayFullscreen",
            "displayWindowed",
        };

        // 모니터가 지원하는 해상도(가로×세로, 중복 없이 큰 순). 드롭다운 0번은 "모니터 기본"이다.
        private readonly List<Vector2Int> _resolutions = new();
        private static readonly KeyCode[] _availableKeys = (KeyCode[])
            Enum.GetValues(typeof(KeyCode));
        private readonly float[] _microphoneSamples = new float[128];
        private GameSettingsData _draft;
        private string[] _devices = Array.Empty<string>();
        private string _recordingDevice;
        private AudioClip _microphoneClip;
        private int _page;
        private int _waitingKey = -1;
        private bool _ready;
        private bool _closing;
        private bool _requestingMicrophone;
        private float _nextMicrophoneRefresh;
        private float _microphoneStartedAt;
        private string _microphoneMessage = "";
        private string _keyMessage = "";
        private readonly List<GameKeyAction> _keyActions = new();
        private readonly List<UnityEngine.UI.Button> _actionButtons = new();
        private readonly List<TMP_Text> _actionLabels = new();

        private IEnumerator Start()
        {
            yield return LocalizationSettings.InitializationOperation;
            _draft = GameSettings.GetSaved();
            BuildActionBindings();
            _devices = Microphone.devices;
            for (var i = 0; i < _sliders.Length; i++)
            {
                var index = i;
                _sliders[i].onValueChanged.AddListener(value => ChangeSlider(index, value));
            }

            _language.onValueChanged.AddListener(ChangeLanguage);
            _microphone.onValueChanged.AddListener(ChangeMicrophone);
            _frameRate.onValueChanged.AddListener(ChangeFrameRate);
            _graphicsQuality.onValueChanged.AddListener(ChangeGraphicsQuality);
            _graphicsApi.onValueChanged.AddListener(ChangeGraphicsApi);
            _crouchMode.onValueChanged.AddListener(ChangeCrouchMode);
            _displayMode.onValueChanged.AddListener(ChangeDisplayMode);
            _resolution.onValueChanged.AddListener(ChangeResolution);
            _diagnosticsDisplay.onValueChanged.AddListener(ChangeDiagnosticsDisplay);
            for (int i = 0; i < _diagnosticMetrics.Length; i++)
            {
                int index = i;
                _diagnosticMetrics[i]
                    .onValueChanged.AddListener(value => ChangeDiagnosticMetric(index, value));
            }
            CollectResolutions();
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            // 게임 중에는 음성 채팅이 마이크를 쓰고 있어서 테스트 녹음이 그 녹음을 끊는다.
            _microphoneTest.gameObject.SetActive(!OpenedOverGame);
            _ready = true;
            GameSettings.Preview(_draft);
            ShowPage(0);
            Refresh();
        }

        private void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            StopMicrophone();

            // 적용하지 않은 미리보기가 판 종료·연결 끊김으로 화면째 닫혀도 남지 않게 저장값으로 되돌린다.
            if (_ready && GameSettings.HasUnsavedChanges(GameSettings.Current))
            {
                GameSettings.Preview(GameSettings.GetSaved());
            }
        }

        private void Update()
        {
            if (!_ready || _closing)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
                return;
            }

            if (_waitingKey >= 0 && Input.anyKeyDown)
            {
                CaptureKey();
            }

            if (_page == 1 && Time.unscaledTime >= _nextMicrophoneRefresh)
            {
                _nextMicrophoneRefresh = Time.unscaledTime + 1f;
                RefreshMicrophones();
            }

            if (_microphoneClip != null)
            {
                if (
                    Time.unscaledTime - _microphoneStartedAt > 1f
                    && !Microphone.IsRecording(_recordingDevice)
                )
                {
                    StopMicrophone();
                    _microphoneMessage = "micUnavailable";
                    Refresh();
                    return;
                }

                var position = Microphone.GetPosition(_recordingDevice);
                if (position >= _microphoneSamples.Length)
                {
                    _microphoneClip.GetData(
                        _microphoneSamples,
                        position - _microphoneSamples.Length
                    );
                    var sum = 0f;
                    foreach (var sample in _microphoneSamples)
                    {
                        sum += sample * sample;
                    }

                    _microphoneMeter.fillAmount = Mathf.Clamp01(
                        Mathf.Sqrt(sum / _microphoneSamples.Length) * _draft.MicrophoneVolume * 6f
                    );
                }
            }
        }

        private void HandleEscape()
        {
            if (_waitingKey >= 0)
            {
                TryAssignKey(KeyCode.Escape);
            }
            else if (_unsavedDialog.activeSelf)
            {
                CancelBack();
            }
            else if (
                !_language.IsExpanded
                && !_microphone.IsExpanded
                && !_frameRate.IsExpanded
                && !_graphicsQuality.IsExpanded
                && !_graphicsApi.IsExpanded
                && !_crouchMode.IsExpanded
                && !_displayMode.IsExpanded
                && !_resolution.IsExpanded
                && !_diagnosticsDisplay.IsExpanded
                && !Array.Exists(_diagnosticMetrics, dropdown => dropdown.IsExpanded)
            )
            {
                // 펼친 드롭다운은 자체 Cancel로 닫고 다음 ESC에서 설정을 나간다.
                Back();
            }
        }

        public void ShowPage(int page)
        {
            _page = page;
            if (page != 1)
            {
                StopMicrophone();
            }
            _waitingKey = -1;
            _keyMessage = "";
            for (var i = 0; i < _pages.Length; i++)
            {
                _pages[i].SetActive(i == page);
                var colors = _tabs[i].colors;
                colors.normalColor = Color.white;
                _tabs[i].colors = colors;
                _tabs[i].GetComponent<UnityEngine.UI.Image>().color = Color.clear;
                if (_tabs[i].TryGetComponent<FrontendButtonFeedback>(out var feedback))
                {
                    feedback.SetActiveTab(i == page);
                }
                _tabs[i].GetComponentInChildren<TMP_Text>().color =
                    i == page ? new Color(0.87f, 0.85f, 0.79f) : new Color(0.59f, 0.58f, 0.53f);
            }

            if (_ready)
            {
                Refresh();
            }
        }

        public void BeginRebind(int index)
        {
            if (
                !_ready
                || index < 0
                || index >= _keyButtons.Length + _keyActions.Count
                || (
                    index < _keyButtons.Length
                    && !GameSettings.IsConfigurableAction((GameControlAction)index)
                )
            )
            {
                return;
            }

            _waitingKey = index;
            _keyMessage = "pressKeyHint";
            Refresh();
        }

        public void Apply()
        {
            if (_ready)
            {
                _waitingKey = -1;
                _keyMessage = "";
                GameSettings.Save(_draft);
                Refresh();
            }
        }

        public void Back()
        {
            if (!_ready)
            {
                return;
            }

            StopMicrophone();
            _waitingKey = -1;
            _keyMessage = "";
            Refresh();
            if (GameSettings.HasUnsavedChanges(_draft))
            {
                _unsavedDialog.SetActive(true);
            }
            else
            {
                Close();
            }
        }

        public void SaveAndBack()
        {
            Apply();
            Close();
        }

        public void DiscardAndBack()
        {
            GameSettings.Preview(GameSettings.GetSaved());
            Close();
        }

        // 게임 중 ESC 메뉴(PauseMenu)는 이 씬을 게임 위에 겹쳐 연다. 그때는 이 씬만 닫고 게임으로 돌아간다.
        private bool OpenedOverGame => gameObject.scene != SceneManager.GetActiveScene();

        private void Close()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            if (OpenedOverGame)
            {
                SceneManager.UnloadSceneAsync(gameObject.scene);
            }
            else
            {
                SceneManager.LoadScene("opening");
            }
        }

        public void CancelBack()
        {
            if (_unsavedDialog.TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Hide();
            }
            else
            {
                _unsavedDialog.SetActive(false);
            }
        }

        public void ResetTab()
        {
            if (!_ready)
            {
                return;
            }

            var defaults = new GameSettingsData();
            if (_page == 0)
            {
                _draft.MouseSensitivity = defaults.MouseSensitivity;
                _draft.Keys = defaults.Keys;
                _draft.ActionKeys = defaults.ActionKeys;
                _draft.ToggleCrouch = defaults.ToggleCrouch;
            }
            else if (_page == 1)
            {
                StopMicrophone();
                _draft.MasterVolume = defaults.MasterVolume;
                _draft.MusicVolume = defaults.MusicVolume;
                _draft.EffectsVolume = defaults.EffectsVolume;
                _draft.VoiceVolume = defaults.VoiceVolume;
                _draft.MicrophoneVolume = defaults.MicrophoneVolume;
                _draft.MicrophoneDevice = defaults.MicrophoneDevice;
            }
            else if (_page == 2)
            {
                _draft.Brightness = defaults.Brightness;
                _draft.FrameRate = defaults.FrameRate;
                _draft.DisplayMode = defaults.DisplayMode;
                if (_resolution.interactable)
                {
                    _draft.ResolutionWidth = defaults.ResolutionWidth;
                    _draft.ResolutionHeight = defaults.ResolutionHeight;
                }
                if (_graphicsQuality.interactable)
                {
                    _draft.Quality = defaults.Quality;
                }
                if (_graphicsApi.interactable)
                {
                    _draft.GraphicsApi = defaults.GraphicsApi;
                }
            }
            else
            {
                _draft.DiagnosticsDisplay = defaults.DiagnosticsDisplay;
                _draft.DiagnosticsMetrics = defaults.DiagnosticsMetrics;
            }

            _waitingKey = -1;
            _keyMessage = "";
            GameSettings.Preview(_draft);
            Refresh();
        }

        public void ToggleMicrophoneTest()
        {
            if (!_ready || _requestingMicrophone)
            {
                return;
            }

            if (_microphoneClip != null)
            {
                StopMicrophone();
                Refresh();
            }
            else
            {
                StartCoroutine(StartMicrophone());
            }
        }

        private IEnumerator StartMicrophone()
        {
            _requestingMicrophone = true;
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            }

            _requestingMicrophone = false;
            if (_page != 1 || _unsavedDialog.activeSelf)
            {
                yield break;
            }

            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                _microphoneMessage = "micPermission";
                Refresh();
                yield break;
            }

            RefreshMicrophones();
            if (_devices.Length == 0)
            {
                Refresh();
                yield break;
            }

            _recordingDevice =
                Array.IndexOf(_devices, _draft.MicrophoneDevice) >= 0
                    ? _draft.MicrophoneDevice
                    : null;
            _microphoneClip = Microphone.Start(_recordingDevice, true, 1, 16000);
            _microphoneStartedAt = Time.unscaledTime;
            _microphoneMessage = _microphoneClip == null ? "micUnavailable" : "speakToTest";
            Refresh();
        }

        private void RefreshMicrophones()
        {
            var devices = Microphone.devices;
            var changed = devices.Length != _devices.Length;
            if (!changed)
            {
                for (var i = 0; i < devices.Length; i++)
                {
                    if (devices[i] != _devices[i])
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return;
            }

            StopMicrophone();
            _devices = devices;
            _microphone.Hide();
            Refresh();
        }

        private void StopMicrophone()
        {
            if (_microphoneClip != null)
            {
                Microphone.End(_recordingDevice);
                Destroy(_microphoneClip);
                _microphoneClip = null;
            }

            _microphoneMessage = "";
            if (_microphoneMeter != null)
            {
                _microphoneMeter.fillAmount = 0f;
            }
        }

        private void ChangeSlider(int index, float value)
        {
            switch (index)
            {
                case 0:
                    _draft.MouseSensitivity = value;
                    break;
                case 1:
                    _draft.MasterVolume = value;
                    break;
                case 2:
                    _draft.MusicVolume = value;
                    break;
                case 3:
                    _draft.EffectsVolume = value;
                    break;
                case 4:
                    _draft.VoiceVolume = value;
                    break;
                case 5:
                    _draft.Brightness = value;
                    break;
                case 6:
                    _draft.MicrophoneVolume = value;
                    break;
            }

            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeLanguage(int index)
        {
            _draft.Language = index == 0 ? "ko" : "en";
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeMicrophone(int index)
        {
            if (!_microphone.interactable || index < 0 || index > _devices.Length)
            {
                return;
            }

            StopMicrophone();
            _draft.MicrophoneDevice = index == 0 ? "" : _devices[index - 1];
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeGraphicsQuality(int index)
        {
            _draft.Quality = (GraphicsQuality)index;
            GameSettings.Preview(_draft);
            Refresh();
        }

        // 실행할 때만 바뀌므로 저장만 하고 다음 실행에 적용된다(GraphicsApiLauncher).
        private void ChangeGraphicsApi(int index)
        {
            _draft.GraphicsApi = index;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeFrameRate(int index)
        {
            _draft.FrameRate = _frameRates[index];
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeCrouchMode(int index)
        {
            _draft.ToggleCrouch = index == 1;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeDiagnosticsDisplay(int index)
        {
            _draft.DiagnosticsDisplay = index;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeDiagnosticMetric(int index, int value)
        {
            var metrics = _draft.VisibleDiagnostics;
            var metric = (DiagnosticMetric)(1 << index);
            _draft.DiagnosticsMetrics = value == 1 ? metrics | metric : metrics & ~metric;
            _draft.DiagnosticsDisplay = 3;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeDisplayMode(int index)
        {
            _draft.DisplayMode = index;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void ChangeResolution(int index)
        {
            var size =
                index > 0 && index <= _resolutions.Count
                    ? _resolutions[index - 1]
                    : Vector2Int.zero;
            _draft.ResolutionWidth = size.x;
            _draft.ResolutionHeight = size.y;
            GameSettings.Preview(_draft);
            Refresh();
        }

        private void CollectResolutions()
        {
            _resolutions.Clear();
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!_resolutions.Contains(size))
                {
                    _resolutions.Add(size);
                }
            }

            if (_resolutions.Count == 0)
            {
                return;
            }

            var saved = new Vector2Int(_draft.ResolutionWidth, _draft.ResolutionHeight);
            if (saved.x > 0 && saved.y > 0 && !_resolutions.Contains(saved))
            {
                _resolutions.Add(saved);
            }

            _resolutions.Sort((a, b) => b.x != a.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
        }

        private void OnLocaleChanged(Locale locale)
        {
            if (_ready)
            {
                Refresh();
            }
        }

        private void CaptureKey()
        {
            foreach (var key in _availableKeys)
            {
                if (
                    key >= KeyCode.JoystickButton0
                    || (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
                    || !Input.GetKeyDown(key)
                )
                {
                    continue;
                }

                TryAssignKey(key);
                return;
            }
        }

        public bool TryAssignKey(KeyCode key)
        {
            if (
                !_ready
                || _waitingKey < 0
                || key == KeyCode.None
                || key >= KeyCode.Mouse0
                || !Enum.IsDefined(typeof(KeyCode), key)
            )
            {
                return false;
            }

            if (key == KeyCode.Escape)
            {
                _waitingKey = -1;
                _keyMessage = "";
                Refresh();
                return false;
            }

            var action =
                _waitingKey >= _keyButtons.Length
                    ? _keyActions[_waitingKey - _keyButtons.Length]
                    : null;
            if (GameSettings.HasKeyConflict(_draft, key, _waitingKey, action))
            {
                _keyMessage = "keyConflict";
                Refresh();
                return false;
            }

            if (action != null)
            {
                _draft.SetKey(action, key);
            }
            else
            {
                _draft.Keys[_waitingKey] = key;
            }
            _waitingKey = -1;
            _keyMessage = "";
            GameSettings.Preview(_draft);
            Refresh();
            return true;
        }

        private void Refresh()
        {
            var values = new[]
            {
                _draft.MouseSensitivity,
                _draft.MasterVolume,
                _draft.MusicVolume,
                _draft.EffectsVolume,
                _draft.VoiceVolume,
                _draft.Brightness,
                _draft.MicrophoneVolume,
            };
            for (var i = 0; i < values.Length; i++)
            {
                _sliders[i].SetValueWithoutNotify(values[i]);
                _values[i].text =
                    i == 0
                        ? values[i].ToString("0.0") + "×"
                        : Mathf.RoundToInt(values[i] * 100f) + "%";
            }

            for (var i = 0; i < _keyButtons.Length; i++)
            {
                _keyButtons[i].GetComponentInChildren<TMP_Text>().text =
                    i == _waitingKey
                        ? Translate("pressKey")
                        : GameSettings.FormatKey(_draft.Keys[i]);
            }

            for (int i = 0; i < _keyActions.Count; i++)
            {
                _actionLabels[i].text = Translate(_keyActions[i].SettingsEntry);
                _actionButtons[i].GetComponentInChildren<TMP_Text>().text =
                    _waitingKey == _keyButtons.Length + i
                        ? Translate("pressKey")
                        : GameSettings.FormatKey(_draft.GetKey(_keyActions[i]));
            }

            _language.SetValueWithoutNotify(_draft.Language == "ko" ? 0 : 1);
            _crouchMode.ClearOptions();
            _crouchMode.AddOptions(
                new List<string> { Translate("crouchHold"), Translate("crouchToggle") }
            );
            _crouchMode.SetValueWithoutNotify(_draft.ToggleCrouch ? 1 : 0);
            bool hasMicrophone = _devices.Length > 0;
            var options = new List<string>
            {
                Translate(hasMicrophone ? "systemDefault" : "microphoneNone"),
            };
            options.AddRange(_devices);
            _microphone.ClearOptions();
            _microphone.AddOptions(options);
            var microphoneIndex = Array.IndexOf(_devices, _draft.MicrophoneDevice);
            _microphone.SetValueWithoutNotify(microphoneIndex + 1);
            SetDropdownAvailability(_microphone, hasMicrophone);
            _microphoneTest.interactable = hasMicrophone;
            _microphoneTest.GetComponentInChildren<TMP_Text>().text = Translate(
                _microphoneClip != null ? "stopTest" : "testMic"
            );
            var microphoneMessage = _microphoneMessage;
            if (!hasMicrophone)
            {
                microphoneMessage = "noMicrophone";
            }
            else if (string.IsNullOrEmpty(microphoneMessage))
            {
                microphoneMessage = _microphoneTest.gameObject.activeSelf
                    ? "micLocalTest"
                    : "micTestMainMenuOnly";
            }

            _microphoneHint.text = Translate(microphoneMessage);

            var frames = new List<string>();
            foreach (var rate in _frameRates)
            {
                frames.Add(rate == -1 ? Translate("unlimited") : rate + " FPS");
            }

            _frameRate.ClearOptions();
            _frameRate.AddOptions(frames);
            _frameRate.SetValueWithoutNotify(Array.IndexOf(_frameRates, _draft.FrameRate));

            bool hasQualityPresets = GameSettingsRuntime.TryGetQualityLevels(out _);
            _graphicsQuality.ClearOptions();
            SetDropdownAvailability(_graphicsQuality, hasQualityPresets);
            if (hasQualityPresets)
            {
                _graphicsQuality.AddOptions(
                    new List<string>
                    {
                        Translate("graphicsLow"),
                        Translate("graphicsMedium"),
                        Translate("graphicsHigh"),
                    }
                );
                _graphicsQuality.SetValueWithoutNotify((int)_draft.Quality);
            }
            else
            {
                _graphicsQuality.AddOptions(new List<string> { Translate("graphicsUnavailable") });
            }

            bool hasGraphicsApiChoice = GraphicsApiLauncher.IsSupported;
            _graphicsApi.ClearOptions();
            SetDropdownAvailability(_graphicsApi, hasGraphicsApiChoice);
            _graphicsApi.AddOptions(
                hasGraphicsApiChoice
                    ? new List<string>
                    {
                        Translate("graphicsApiD3D11"),
                        Translate("graphicsApiD3D12"),
                    }
                    : new List<string> { Translate("graphicsApiWindowsOnly") }
            );
            if (hasGraphicsApiChoice)
            {
                _graphicsApi.SetValueWithoutNotify(_draft.GraphicsApi);
            }

            var diagnosticOptions = new List<string>
            {
                Translate("diagnosticsOff"),
                Translate("diagnosticsBasic"),
                Translate("diagnosticsDetailed"),
                Translate("diagnosticsCustom"),
            };
            _diagnosticsDisplay.ClearOptions();
            _diagnosticsDisplay.AddOptions(diagnosticOptions);
            _diagnosticsDisplay.SetValueWithoutNotify(_draft.DiagnosticsDisplay);
            var visibilityOptions = new List<string>
            {
                Translate("diagnosticsOff"),
                Translate("diagnosticsOn"),
            };
            for (int i = 0; i < _diagnosticMetrics.Length; i++)
            {
                var dropdown = _diagnosticMetrics[i];
                dropdown.ClearOptions();
                dropdown.AddOptions(visibilityOptions);
                dropdown.SetValueWithoutNotify(
                    (_draft.VisibleDiagnostics & (DiagnosticMetric)(1 << i)) != 0 ? 1 : 0
                );
            }

            var modes = new List<string>();
            foreach (var key in _displayModeKeys)
            {
                modes.Add(Translate(key));
            }

            _displayMode.ClearOptions();
            _displayMode.AddOptions(modes);
            _displayMode.SetValueWithoutNotify(_draft.DisplayMode);

            bool hasResolutions = _resolutions.Count > 0;
            var sizes = new List<string>
            {
                Translate(hasResolutions ? "resolutionDefault" : "resolutionUnavailable"),
            };
            foreach (var size in _resolutions)
            {
                sizes.Add(size.x + " × " + size.y);
            }

            _resolution.ClearOptions();
            _resolution.AddOptions(sizes);
            SetDropdownAvailability(_resolution, hasResolutions);
            _resolution.SetValueWithoutNotify(
                _resolutions.IndexOf(
                    new Vector2Int(_draft.ResolutionWidth, _draft.ResolutionHeight)
                ) + 1
            );
            var dirty = GameSettings.HasUnsavedChanges(_draft);
            _apply.interactable = dirty;
            _status.text = Translate(dirty ? "unsaved" : "saved");
            _keyHint.text = string.IsNullOrEmpty(_keyMessage)
                ? Translate("bindingHint")
                : Translate(_keyMessage);
        }

        private static void SetDropdownAvailability(TMP_Dropdown dropdown, bool available)
        {
            dropdown.interactable = available;
            dropdown.captionText.alpha = available ? 1f : 0.75f;
            dropdown.transform.Find("Chevron").gameObject.SetActive(available);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }

        private void BuildActionBindings()
        {
            var page = _pages[0].transform;
            var labelTemplate = page.Find("interactLabel").GetComponent<TMP_Text>();
            var buttonTemplate = _keyButtons[(int)GameControlAction.Interact];
            var viewportObject = new GameObject(
                "ActionBindings",
                typeof(RectTransform),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.RectMask2D),
                typeof(UnityEngine.UI.ScrollRect)
            );
            var viewport = (RectTransform)viewportObject.transform;
            viewport.SetParent(page, false);
            viewport.anchorMin = new Vector2(.52f, .30f);
            viewport.anchorMax = new Vector2(.98f, .75f);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewportObject.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 45f * (1 + GameKeyAction.All.Count));
            var scroll = viewportObject.GetComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;

            labelTemplate.transform.SetParent(content, false);
            buttonTemplate.transform.SetParent(content, false);
            PlaceBinding(labelTemplate.rectTransform, .02f, .73f, 0);
            PlaceBinding((RectTransform)buttonTemplate.transform, .78f, .99f, 0);
            foreach (var action in GameKeyAction.All)
            {
                int index = _keyActions.Count;
                var label = Instantiate(labelTemplate, content);
                label.name = action.Id + "Label";
                var localization =
                    label.GetComponent<UnityEngine.Localization.Components.LocalizeStringEvent>();
                if (localization != null)
                {
                    localization.enabled = false;
                }

                var button = Instantiate(buttonTemplate, content);
                button.name = action.Id + "Key";
                button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                button.onClick.AddListener(() => BeginRebind(_keyButtons.Length + index));
                PlaceBinding(label.rectTransform, .02f, .73f, index + 1);
                PlaceBinding((RectTransform)button.transform, .78f, .99f, index + 1);
                _keyActions.Add(action);
                _actionLabels.Add(label);
                _actionButtons.Add(button);
            }
        }

        private static void PlaceBinding(RectTransform rect, float left, float right, int row)
        {
            rect.anchorMin = new Vector2(left, 1f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.sizeDelta = new Vector2(0f, 45f);
            rect.anchoredPosition = new Vector2(0f, -22.5f - 45f * row);
        }
    }
}
