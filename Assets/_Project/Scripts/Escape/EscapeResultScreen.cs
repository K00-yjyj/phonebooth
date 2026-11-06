using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Escape
{
    // Gameplay의 각 피어에 하나씩 만들고, 서버가 확정해 보낸 결과만 표시한다.
    public sealed class EscapeResultScreen : MonoBehaviour
    {
        private const float EscapeNoticeSeconds = 3f;

        public enum Outcome
        {
            Escaped,
            LeftBehind,
            Dead,
        }

        [SerializeField]
        private CanvasGroup _result;

        [SerializeField]
        private TMP_Text _returnTime;

        [SerializeField]
        private TMP_Text _heading;

        [SerializeField]
        private TMP_Text _summary;

        [SerializeField]
        private TMP_Text _stage;

        [SerializeField]
        private TMP_Text _elapsed;

        [SerializeField]
        private UnityEngine.UI.Button _nextRound;

        [SerializeField]
        private TMP_Text _nextRoundText;

        [SerializeField]
        private Transform _players;

        [SerializeField]
        private RoundResultPlayerRow _rowPrefab;

        [SerializeField]
        private GameObject _warning;

        [SerializeField]
        private TMP_Text _warningText;

        private readonly List<RoundResultPlayerRow> _rows = new List<RoundResultPlayerRow>();
        private FrontendButtonFeedback _nextRoundFeedback;
        private ElevatorSync _elevator;
        private ElevatorEntrySequence _entry;
        private PdaController _pda;
        private RoundPlayerResult[] _results;
        private double _returnAt;
        private int _lastReturnSecond = -1;
        private int _lastWarningSecond = int.MinValue;
        private float _escapeNoticeUntil;
        private bool _escapeNoticeShown;
        private bool _showing;
        private bool _succeeded;
        private int _stageNumber;
        private int _elapsedSeconds;
        private Coroutine _resultsReveal;

        public static bool IsShowing { get; private set; }
        public static bool IsSuccessfulResultShowing { get; private set; }

        private void Awake()
        {
            _result.gameObject.SetActive(false);
            _warning.SetActive(false);
            _nextRoundFeedback = _nextRound.GetComponent<FrontendButtonFeedback>();
            _nextRound.onClick.AddListener(ContinueToNextRound);
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }

        private void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            _nextRound.onClick.RemoveListener(ContinueToNextRound);
            if (_showing)
            {
                IsShowing = false;
                IsSuccessfulResultShowing = false;
                FirstPersonPlayerController.InputBlocked = false;
            }
        }

        public void Initialize(ElevatorSync elevator)
        {
            _elevator = elevator;
        }

        public void Show(
            RoundPlayerResult[] results,
            double returnAt,
            bool succeeded,
            int stage,
            int elapsedSeconds
        )
        {
            if (_showing)
            {
                return;
            }

            _results = results;
            _returnAt = returnAt;
            _succeeded = succeeded;
            _stageNumber = stage;
            _elapsedSeconds = elapsedSeconds;
            _showing = true;
            IsShowing = true;
            IsSuccessfulResultShowing = succeeded;
            _warning.SetActive(false);
            _result.gameObject.SetActive(true);
            _result.alpha = 0f;
            _result.blocksRaycasts = true;
            FirstPersonPlayerController.InputBlocked = true;
            Cursor.lockState = succeeded ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = succeeded;
            RefreshResults(true);
            RefreshNavigation();
            StartCoroutine(FadeIn());
        }

        private void RefreshNavigation()
        {
            bool canContinue = _succeeded && NetworkManager.Singleton.IsHost;
            _heading.text = Translate("roundReport");
            _summary.text = Translate(_succeeded ? "roundEscapeSucceeded" : "roundEscapeFailed");
            _summary.color = _succeeded
                ? new Color(0.81f, 0.79f, 0.75f)
                : OutcomeColor(Outcome.Dead);
            _stage.text = Translate("roundStage", _stageNumber);
            _elapsed.text = Translate(
                _succeeded ? "roundEscapeTime" : "roundElapsedTime",
                _elapsedSeconds / 60,
                _elapsedSeconds % 60
            );
            _nextRound.gameObject.SetActive(canContinue);
            _nextRoundFeedback?.SetPrompt(canContinue);
            if (canContinue)
            {
                _nextRound.Select();
            }

            _nextRoundText.text = Translate("roundContinue");
            if (_succeeded)
            {
                _returnTime.text = Translate(
                    canContinue ? "roundContinuePrompt" : "roundContinueWait"
                );
            }
        }

        private void ContinueToNextRound()
        {
            if (!_succeeded || !NetworkManager.Singleton.IsHost || _elevator == null)
            {
                return;
            }

            _nextRound.interactable = false;
            _elevator.RequestNextRound();
        }

        private void Update()
        {
            if (_showing)
            {
                if (_succeeded)
                {
                    return;
                }

                int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(_returnAt - NetworkTime)));
                if (remaining != _lastReturnSecond)
                {
                    _lastReturnSecond = remaining;
                    _returnTime.text = Translate("roundReturn", remaining);
                }

                return;
            }

            RefreshWarning();
        }

        private void LateUpdate()
        {
            if (_showing)
            {
                FirstPersonPlayerController.InputBlocked = true;
                Cursor.lockState = _succeeded ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = _succeeded;
                return;
            }

            if (!_warning.activeInHierarchy)
            {
                return;
            }

            if (_pda == null)
            {
                _pda = FindFirstObjectByType<PdaController>();
            }

            bool pdaOpen = _pda != null && _pda.IsOpen;
            var warningRect = (RectTransform)_warning.transform;
            warningRect.anchorMin = pdaOpen ? new Vector2(0.43f, 0.70f) : new Vector2(0.2f, 0.89f);
            warningRect.anchorMax = pdaOpen ? new Vector2(0.84f, 0.78f) : new Vector2(0.8f, 0.97f);
        }

        private void OnLocaleChanged(Locale locale)
        {
            _lastReturnSecond = -1;
            _lastWarningSecond = int.MinValue;
            if (_showing)
            {
                RefreshResults();
                RefreshNavigation();
            }
        }

        private void RefreshResults(bool animate = false)
        {
            if (_resultsReveal != null)
            {
                StopCoroutine(_resultsReveal);
                _resultsReveal = null;
            }

            foreach (var row in _rows)
            {
                Destroy(row.gameObject);
            }

            _rows.Clear();
            var titles = RoundTitles.Compute(_results);
            for (int index = 0; index < _results.Length; index++)
            {
                var row = Instantiate(_rowPrefab, _players);
                row.Show(_results[index], titles, index);
                if (animate)
                {
                    row.PrepareReveal();
                }
                _rows.Add(row);
            }

            if (animate)
            {
                _resultsReveal = StartCoroutine(RevealResults());
            }
        }

        private IEnumerator RevealResults()
        {
            yield return new WaitForSecondsRealtime(0.24f);
            foreach (var row in _rows)
            {
                yield return row.Reveal();
                yield return new WaitForSecondsRealtime(0.12f);
            }

            _resultsReveal = null;
        }

        private void RefreshWarning()
        {
            var network = NetworkManager.Singleton;
            var player =
                network != null && network.IsListening ? network.LocalClient?.PlayerObject : null;
            if (
                _elevator == null
                || player == null
                || !player.TryGetComponent<PlayerHealth>(out var health)
                || health.IsDead
                || MissionDirector.Instance == null
                || !MissionDirector.Instance.GoalReached
            )
            {
                _warning.SetActive(false);
                return;
            }

            if (!_escapeNoticeShown)
            {
                _escapeNoticeShown = true;
                _escapeNoticeUntil = Time.unscaledTime + EscapeNoticeSeconds;
            }

            int remaining =
                _elevator.DepartureAt > 0d
                    ? Mathf.Max(0, Mathf.CeilToInt((float)(_elevator.DepartureAt - NetworkTime)))
                    : -1;
            bool openingNotice = remaining < 0 && Time.unscaledTime < _escapeNoticeUntil;
            if (!openingNotice)
            {
                if (_entry == null)
                {
                    _entry = FindFirstObjectByType<ElevatorEntrySequence>();
                }

                if (remaining < 0 || _entry == null || _entry.IsInside(player.transform.position))
                {
                    _warning.SetActive(false);
                    return;
                }
            }

            _warning.SetActive(true);
            if (remaining == _lastWarningSecond)
            {
                return;
            }

            _lastWarningSecond = remaining;
            _warningText.text =
                remaining < 0
                    ? Translate("escapeAvailable")
                    : Translate("escapeClosing", remaining);
        }

        private IEnumerator FadeIn()
        {
            const float FadeSeconds = 0.4f;
            for (float elapsed = 0f; elapsed < FadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                _result.alpha = elapsed / FadeSeconds;
                yield return null;
            }

            _result.alpha = 1f;
        }

        public static string OutcomeEntry(Outcome outcome)
        {
            return outcome switch
            {
                Outcome.Escaped => "roundEscaped",
                Outcome.Dead => "roundDead",
                _ => "roundLeftBehind",
            };
        }

        public static Color OutcomeColor(Outcome outcome)
        {
            return outcome switch
            {
                Outcome.Escaped => new Color(0.81f, 0.79f, 0.75f),
                Outcome.Dead => new Color(0.79f, 0.54f, 0.46f),
                _ => new Color(0.69f, 0.60f, 0.49f),
            };
        }

        private static double NetworkTime => NetworkManager.Singleton.ServerTime.Time;

        private static string Translate(string entry, params object[] arguments)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                entry,
                arguments
            );
        }
    }
}
