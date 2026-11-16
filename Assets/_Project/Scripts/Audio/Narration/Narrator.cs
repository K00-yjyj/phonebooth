using System;
using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Missions;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.Audio.Narration
{
    // 시설 자동 안내 방송. Gameplay 씬이 열리면 피어마다 하나씩 만들어지고, 모든 피어가 동기화된 같은 상태 변화를
    // 보고 각자 재생한다(네트워크 메시지를 따로 보내지 않는다). 안내음 → 녹음(있으면) 순서로 틀고 화면 아래에 자막을 띄운다.
    // 대사·녹음·수치는 Resources/Narration 대본 에셋과 거기 연결된 성우 에셋에서만 바꾼다.
    public sealed class Narrator : MonoBehaviour
    {
        // 결과 화면(30500)보다 위, 로딩 화면(31000)보다 아래.
        private const int SortingOrder = 30600;
        private const float SubtitleWidth = 1100f;
        private const float SubtitleFontSize = 30f;
        private const float SubtitlePadding = 28f;

        // The health and stamina labels start 520 units from the right edge of the HUD.
        private const float PhoneSubtitleSideInset = 544f;
        private const float DeathPollSeconds = 0.5f;
        private const int MaxQueued = 4;

        private struct Request
        {
            public NarrationCue Cue;
            public int Completed;
            public int Target;
        }

        private enum SubtitleLayout
        {
            Gameplay,
            Pda,
            Telephone,
            Emote,
            Hidden,
        }

        private readonly List<Request> _queue = new List<Request>();
        private readonly Dictionary<PlayerHealth, bool> _alive =
            new Dictionary<PlayerHealth, bool>();

        private NarrationScript _script;
        private AudioSource _source;
        private GameObject _panel;
        private RectTransform _canvasRect;
        private RectTransform _panelRect;
        private TextMeshProUGUI _text;
        private Coroutine _running;
        private PauseMenu _pause;
        private PdaController _pda;
        private bool _hasSubtitle;
        private SubtitleLayout _subtitleLayout;
        private Vector2 _subtitleViewport;

        private MissionDirector _director;
        private ElevatorSync _elevator;
        private int _lastCompleted;
        private bool _announcedStart;
        private bool _announcedLastSurvivor;
        private bool _roundOver;
        private bool _localDead;
        private int _aliveCount;
        private float _nextWrongInputAt;
        private float _nextDeathPoll;
        private float _nextAliveCountAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookSceneLoads()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != NetworkSession.GameSceneName)
            {
                return;
            }

            var script = NarrationScript.Load();
            if (script == null || !script.Enabled)
            {
                return;
            }

            var narrator = new GameObject("[Narrator]");
            SceneManager.MoveGameObjectToScene(narrator, scene);
            narrator.AddComponent<Narrator>().Initialize(script);
        }

        private void Initialize(NarrationScript script)
        {
            _script = script;

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 1f;
            gameObject.AddComponent<AudioVolumeBinding>();

            CreateSubtitle();
            _pause = FindFirstObjectByType<PauseMenu>();
            _pda = FindFirstObjectByType<PdaController>();
            ElevatorEntrySequence.EntryDoorOpened += OnEntryDoorOpened;
            InfoExchangeMission.WrongInputAlarmed += OnWrongInput;
        }

        private void OnDestroy()
        {
            ElevatorEntrySequence.EntryDoorOpened -= OnEntryDoorOpened;
            InfoExchangeMission.WrongInputAlarmed -= OnWrongInput;
            if (_director != null)
            {
                _director.CompletedChanged -= OnCompletedChanged;
                _director.EscapeUnlocked -= OnEscapeUnlocked;
            }

            if (_elevator != null)
            {
                _elevator.ResultsDisplayed -= OnResultsDisplayed;
            }
        }

        // 미션 감독·엘리베이터 동기화는 씬보다 늦게 스폰되므로 생길 때 한 번 연결한다.
        private void Update()
        {
            if (_director == null && MissionDirector.Instance != null)
            {
                _director = MissionDirector.Instance;
                _lastCompleted = _director.Completed;
                _director.CompletedChanged += OnCompletedChanged;
                _director.EscapeUnlocked += OnEscapeUnlocked;
            }

            if (_elevator == null && ElevatorSync.Instance != null)
            {
                _elevator = ElevatorSync.Instance;
                _elevator.ResultsDisplayed += OnResultsDisplayed;
            }

            if (Time.time >= _nextDeathPoll)
            {
                _nextDeathPoll = Time.time + DeathPollSeconds;
                PollDeaths();
            }

            float interval = _script.AliveCountIntervalSeconds;
            if (_announcedStart && !_roundOver && interval > 0f && Time.time >= _nextAliveCountAt)
            {
                _nextAliveCountAt = Time.time + interval;
                if (_aliveCount > 0)
                {
                    Enqueue(NarrationCue.AliveCount, _aliveCount);
                }
            }
        }

        private void OnEntryDoorOpened()
        {
            if (_announcedStart)
            {
                return;
            }

            _announcedStart = true;
            _nextAliveCountAt = Time.time + _script.AliveCountIntervalSeconds;
            var director = MissionDirector.Instance;
            bool nextZone =
                director != null && director.Difficulty > director.Settings.DifficultyForRound(0);
            Enqueue(nextZone ? NarrationCue.NextZoneStart : NarrationCue.RoundStart);
        }

        // 완료 수가 늘었을 때만 본다. 마지막 작업은 탈출 개방 안내가 대신한다.
        private void OnCompletedChanged()
        {
            int completed = _director.Completed;
            int target = _director.Target;
            bool increased = completed > _lastCompleted;
            _lastCompleted = completed;
            if (
                !increased
                || target <= 0
                || completed >= target
                || completed % _script.ProgressEvery != 0
            )
            {
                return;
            }

            Enqueue(NarrationCue.MissionProgress, completed, target);
        }

        private void OnEscapeUnlocked()
        {
            _queue.RemoveAll(request => request.Cue == NarrationCue.MissionProgress);
            Enqueue(NarrationCue.EscapeUnlocked);
        }

        private void OnWrongInput()
        {
            if (Time.time < _nextWrongInputAt || _roundOver)
            {
                return;
            }

            _nextWrongInputAt = Time.time + _script.WrongInputCooldownSeconds;
            Enqueue(NarrationCue.WrongInput);
        }

        private void OnResultsDisplayed(bool succeeded)
        {
            _roundOver = true;
            Interrupt();
            Enqueue(succeeded ? NarrationCue.EscapeSucceeded : NarrationCue.EscapeFailed);
        }

        // 살아 있는 것을 본 적이 있는 플레이어가 죽었을 때만 안내한다. 게임 중 들어와 바로 시체가 된 사람은 세지 않는다.
        // 전원이 죽으면 결과 안내가 대신하므로 여기서는 말하지 않는다.
        private void PollDeaths()
        {
            if (_roundOver)
            {
                return;
            }

            // 내가 죽으면 하던 안내를 끊고, 이후로는 결과 안내만 듣는다.
            bool localDead = IsLocalPlayerDead();
            if (localDead && !_localDead)
            {
                Interrupt();
            }

            _localDead = localDead;

            var players = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);
            int alive = 0;
            bool lost = false;
            foreach (var player in players)
            {
                if (!player.IsSpawned)
                {
                    continue;
                }

                bool isAlive = !player.IsDead;
                if (isAlive)
                {
                    alive++;
                }

                if (_alive.TryGetValue(player, out bool wasAlive) && wasAlive && !isAlive)
                {
                    lost = true;
                }

                _alive[player] = isAlive;
            }

            _aliveCount = alive;
            if (!lost || alive == 0)
            {
                return;
            }

            if (alive == 1 && players.Length > 1 && !_announcedLastSurvivor)
            {
                _announcedLastSurvivor = true;
                Enqueue(NarrationCue.LastSurvivor);
                return;
            }

            Enqueue(NarrationCue.WorkerLost);
        }

        private static bool IsLocalPlayerDead()
        {
            var network = NetworkManager.Singleton;
            var player = network != null ? network.LocalClient?.PlayerObject : null;
            return player != null
                && player.TryGetComponent(out PlayerHealth health)
                && health.IsDead;
        }

        // 생존 인원 안내는 completed 자리에 생존 인원을 넣는다(대사 {0}, 녹음 Count).
        private void Enqueue(NarrationCue cue, int completed = 0, int target = 0)
        {
            bool result = cue == NarrationCue.EscapeSucceeded || cue == NarrationCue.EscapeFailed;
            if (_localDead && !result)
            {
                return;
            }

            // 같은 안내가 밀려 있으면 최신 값으로 바꾼다.
            _queue.RemoveAll(request => request.Cue == cue);
            if (_queue.Count >= MaxQueued)
            {
                _queue.RemoveAt(0);
            }

            _queue.Add(
                new Request
                {
                    Cue = cue,
                    Completed = completed,
                    Target = target,
                }
            );
            if (_running == null)
            {
                _running = StartCoroutine(Run());
            }
        }

        private void Interrupt()
        {
            _queue.Clear();
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            _source.Stop();
            HideSubtitle();
        }

        private IEnumerator Run()
        {
            while (_queue.Count > 0)
            {
                var request = _queue[0];
                _queue.RemoveAt(0);
                yield return Play(request);
                yield return new WaitForSeconds(_script.GapSeconds);
            }

            _running = null;
        }

        private IEnumerator Play(Request request)
        {
            bool korean = IsKorean();
            string text = Format(_script.Text(request.Cue, korean), request);
            if (string.IsNullOrEmpty(text))
            {
                yield break;
            }

            var chime = _script.Chime != null ? _script.Chime : NarrationTones.Chime;
            ShowSubtitle(text, korean);
            _source.PlayOneShot(chime, _script.Volume);
            yield return new WaitForSeconds(chime.length + _script.ChimeToVoiceSeconds);

            var voice =
                _script.Voice != null
                    ? _script.Voice.Find(request.Cue, korean, request.Completed)
                    : null;
            float hold;
            if (voice != null)
            {
                _source.PlayOneShot(voice, _script.Volume);
                hold = voice.length;
            }
            else
            {
                hold = _script.SubtitleSeconds(text);
            }

            yield return new WaitForSeconds(hold);
            HideSubtitle();
        }

        private static string Format(string text, Request request)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            try
            {
                int remaining = Mathf.Max(0, request.Target - request.Completed);
                return string.Format(text, request.Completed, request.Target, remaining);
            }
            catch (FormatException)
            {
                Debug.LogWarning($"[Narrator] 대사 형식이 잘못되었습니다({request.Cue}): {text}");
                return text;
            }
        }

        private static bool IsKorean()
        {
            var locale = LocalizationSettings.SelectedLocale;
            return locale != null
                && locale.Identifier.Code.StartsWith("ko", StringComparison.Ordinal);
        }

        private void ShowSubtitle(string text, bool korean)
        {
            string speaker = korean ? _script.SpeakerKorean : _script.SpeakerEnglish;
            _text.text = string.IsNullOrEmpty(speaker) ? text : $"[{speaker}]\n{text}";
            ApplyShadow();
            _hasSubtitle = true;
            _subtitleViewport = Vector2.zero;
            LateUpdate();
        }

        private void HideSubtitle()
        {
            _hasSubtitle = false;
            _panel.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!_hasSubtitle)
            {
                return;
            }

            SubtitleLayout layout = GetSubtitleLayout();
            Vector2 viewport = _canvasRect.rect.size;
            if (viewport.x <= 0f || viewport.y <= 0f)
            {
                return;
            }

            if (layout == _subtitleLayout && viewport == _subtitleViewport)
            {
                return;
            }

            _subtitleLayout = layout;
            _subtitleViewport = viewport;
            if (layout == SubtitleLayout.Hidden)
            {
                _panel.SetActive(false);
                return;
            }

            Vector2 anchor = new Vector2(0.5f, 0f);
            Vector2 position = new Vector2(0f, 172f);
            float width = Mathf.Min(SubtitleWidth, viewport.x - 2f * SubtitlePadding);
            _text.enableAutoSizing = false;
            _text.fontSize = SubtitleFontSize;
            if (layout == SubtitleLayout.Pda)
            {
                anchor.x = 0.71f;
                width = Mathf.Min(width, viewport.x * 0.52f - 2f * SubtitlePadding);
            }
            else if (layout == SubtitleLayout.Emote)
            {
                float left = viewport.x * 0.5f + EmoteWheel.RightEdgeFromCenter + 12f;
                float right = viewport.x - 12f;
                anchor = new Vector2((left + right) * 0.5f / viewport.x, 0.5f);
                position = Vector2.zero;
                width = Mathf.Min(width, right - left - 2f * SubtitlePadding);
            }
            else if (layout == SubtitleLayout.Telephone)
            {
                anchor.y = 1f;
                position.y = -16f;
                width = Mathf.Min(
                    width,
                    viewport.x - 2f * (PhoneSubtitleSideInset + SubtitlePadding)
                );
                _text.enableAutoSizing = true;
            }

            if (width < 160f)
            {
                _panel.SetActive(false);
                return;
            }

            _panelRect.anchorMin = _panelRect.anchorMax = anchor;
            _panelRect.pivot = new Vector2(0.5f, anchor.y);
            _panelRect.anchoredPosition = position;
            Vector2 size = _text.GetPreferredValues(_text.text, width, 0f);
            float height = size.y + 32f;
            if (layout == SubtitleLayout.Telephone)
            {
                // 전화기의 화면 상단과 HUD 양끝 사이로만 자막을 배치한다.
                height = Mathf.Min(height, viewport.y * 0.15f);
            }

            _panelRect.sizeDelta = new Vector2(
                Mathf.Min(size.x + 8f, width) + 2f * SubtitlePadding,
                height
            );
            _panel.SetActive(true);
        }

        private SubtitleLayout GetSubtitleLayout()
        {
            if (_pause != null && _pause.isActiveAndEnabled && _pause.CapturesInput)
            {
                return SubtitleLayout.Hidden;
            }

            if (EmoteWheel.Active != null)
            {
                return SubtitleLayout.Emote;
            }

            if (_pda != null && _pda.isActiveAndEnabled && _pda.IsOpen)
            {
                return SubtitleLayout.Pda;
            }

            var network = NetworkManager.Singleton;
            if (network != null && network.IsListening)
            {
                foreach (var booth in TelephoneBooth.All)
                {
                    if (booth != null && booth.IsSpawned && booth.Holder == network.LocalClientId)
                    {
                        return SubtitleLayout.Telephone;
                    }
                }
            }

            return SubtitleLayout.Gameplay;
        }

        // 손전등에 비친 밝은 벽 위에서도 읽히도록 번진 검은 외곽선을 그림자처럼 두른다(타자기 셰이더엔 Underlay가 없다).
        // 언어별 폰트가 바뀌면 머티리얼이 기본값으로 돌아가므로 띄울 때마다 다시 넣는다.
        // TMP의 outlineWidth 속성은 이전 값과 같으면 머티리얼에 다시 쓰지 않으므로 머티리얼에 직접 넣는다.
        private void ApplyShadow()
        {
            var material = _text.fontMaterial;
            material.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            material.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.3f);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.15f);
            _text.UpdateMeshPadding();
        }

        private void CreateSubtitle()
        {
            var root = new GameObject("NarrationSubtitle");
            root.transform.SetParent(transform, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            _canvasRect = (RectTransform)root.transform;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panel = new GameObject("Panel");
            _panelRect = _panel.AddComponent<RectTransform>();
            _panelRect.SetParent(root.transform, false);

            var label = new GameObject("Text");
            var labelRect = label.AddComponent<RectTransform>();
            labelRect.SetParent(_panelRect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(SubtitlePadding, 16f);
            labelRect.offsetMax = new Vector2(-SubtitlePadding, -16f);
            _text = label.AddComponent<TextMeshProUGUI>();
            _text.font = TMP_Settings.defaultFontAsset;
            _text.fontSize = SubtitleFontSize;
            _text.fontSizeMin = 18f;
            _text.fontSizeMax = SubtitleFontSize;
            _text.alignment = TextAlignmentOptions.MidlineGeoAligned;
            // 배경 상자 없이 어두운 화면 위에 바로 띄우므로 흰 글자 하나로 쓴다.
            _text.color = Color.white;
            _text.textWrappingMode = TextWrappingModes.Normal;
            _text.raycastTarget = false;
            label.AddComponent<LocalizedFontBinding>();

            _panel.SetActive(false);
        }
    }
}
