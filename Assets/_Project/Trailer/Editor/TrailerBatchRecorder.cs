using System;
using System.Linq;
using System.Reflection;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.UI;
using FactoryEscape.Voice;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Trailer.Editor
{
    // 모든 컷을 하나씩 따로 MP4(1920×1080, 60fps, 게임 소리 포함)로 녹화한다. 결과는 프로젝트 폴더의 Recordings/Trailer/컷이름.mp4.
    // 컷마다 그 컷만 켜고 Play를 새로 시작해야 해서(맵 시드·로고 컷 분기), Play 진입 때 도메인이 다시 로드돼도
    // 진행 상황을 SessionState에 두고 이어 간다. 끝나면 원래 켜 두었던 컷만 다시 켠다.
    // 녹화 중에는 내 마이크 음량을 0으로 눌러 음성 채팅(ProximityVoice)으로 마이크 소리가 섞이지 않게 한다.
    [InitializeOnLoad]
    public static class TrailerBatchRecorder
    {
        private const string TrailerScenePath = "Assets/_Project/Trailer/Trailer.unity";
        private const string ContractScenePath = "Assets/_Project/Trailer/Trailer03_Contract.unity";
        private const string ContractName = "Shot03_Contract";
        private const string QueueKey = "TrailerBatchRecorder.Queue";
        private const string IndexKey = "TrailerBatchRecorder.Index";
        private const string RestoreKey = "TrailerBatchRecorder.Restore";
        private const string MutedKey = "TrailerBatchRecorder.Muted";
        private const string OutputFolder = "Recordings/Trailer";

        // 컷 시작 조건을 이 시간(실제 초) 안에 못 만나면 그 컷을 건너뛴다.
        private const float StartTimeoutSeconds = 150f;

        // 컷이 끝난 뒤 더 찍는 시간. 편집할 때 끝을 자를 여유다.
        private const float TailSeconds = 0.3f;

        // 로고 컷은 시작화면이 뜬 뒤 로고 연출이 끝날 때까지, 계약서 컷은 출발 연출이 끝날 때까지 찍는다.
        private const float LogoMaxSeconds = 20f;
        private const float ContractSeconds = 6f;

        private static RecorderController _controller;
        private static double _waitStartedAt;
        private static float _recordStartedAt;
        private static float _recordSeconds;
        private static float _logoDoneAt;
        private static double _resumeAt;
        private static bool _inPlay;
        private static bool _leaving;
        private static double _recordRealStart;
        private static int _slowedFrame;

        static TrailerBatchRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Pump;
        }

        // Play 상태 이벤트는 컴파일·도메인 로드 시점에 따라 놓칠 수 있어, 매 갱신마다 상태를 보고 녹화를 진행한다.
        // Play 중이면 컷 녹화를, 편집 모드에서 녹화가 남아 있으면 다음 컷 Play를 이어서 시작한다.
        private static void Pump()
        {
            if (!Running)
            {
                return;
            }

            if (EditorApplication.isPlaying)
            {
                if (!_inPlay)
                {
                    _inPlay = true;
                    _controller = null;
                    _waitStartedAt = EditorApplication.timeSinceStartup;
                    _logoDoneAt = 0f;
                }

                if (!_leaving)
                {
                    Tick();
                }

                return;
            }

            _inPlay = false;
            _leaving = false;
            if (
                EditorApplication.isPlayingOrWillChangePlaymode
                || EditorApplication.isCompiling
                || EditorApplication.timeSinceStartup < _resumeAt
            )
            {
                return;
            }

            _resumeAt = EditorApplication.timeSinceStartup + 5.0;
            Next();
        }

        private static bool Running => !string.IsNullOrEmpty(SessionState.GetString(QueueKey, ""));

        private static string[] Queue => SessionState.GetString(QueueKey, "").Split('|');

        [MenuItem("Factory Escape/Trailer/Record All Shots")]
        private static void RecordAll()
        {
            var scene = EditorSceneManager.OpenScene(TrailerScenePath, OpenSceneMode.Single);
            var launcher = Launcher(scene);
            var shots = launcher.transform.Cast<Transform>().Select(t => t.name).ToList();
            var restore = launcher
                .transform.Cast<Transform>()
                .Where(t => t.gameObject.activeSelf)
                .Select(t => t.name);
            shots.Insert(Math.Min(2, shots.Count), ContractName);
            SessionState.SetString(QueueKey, string.Join("|", shots));
            SessionState.SetString(RestoreKey, string.Join("|", restore));
            SessionState.SetInt(IndexKey, 0);
            // Game 창 음소거(Mute Audio)는 녹화 소리까지 지운다. 녹화하는 동안만 풀고 끝나면 되돌린다.
            SessionState.SetBool(MutedKey, EditorUtility.audioMasterMute);
            EditorUtility.audioMasterMute = false;
            Debug.Log($"[Trailer] 컷 {shots.Count}개를 {OutputFolder}에 녹화합니다.");
            Next();
        }

        [MenuItem("Factory Escape/Trailer/Record All Shots", true)]
        private static bool CanRecordAll()
        {
            return !EditorApplication.isPlaying && !Running;
        }

        [MenuItem("Factory Escape/Trailer/Stop Recording All Shots")]
        private static void Cancel()
        {
            SessionState.SetInt(IndexKey, int.MaxValue);
            if (EditorApplication.isPlaying)
            {
                _leaving = true;
                StopRecording();
                EditorApplication.isPlaying = false;
            }
            else
            {
                Next();
            }
        }

        [MenuItem("Factory Escape/Trailer/Stop Recording All Shots", true)]
        private static bool CanCancel()
        {
            return Running;
        }

        private static void Next()
        {
            var queue = Queue;
            int index = SessionState.GetInt(IndexKey, 0);
            if (index >= queue.Length)
            {
                Finish();
                return;
            }

            string name = queue[index];
            if (name == ContractName)
            {
                EditorSceneManager.OpenScene(ContractScenePath, OpenSceneMode.Single);
            }
            else
            {
                var scene = EditorSceneManager.OpenScene(TrailerScenePath, OpenSceneMode.Single);
                SetActiveShots(scene, new[] { name });
            }

            Debug.Log($"[Trailer] 녹화 {index + 1}/{queue.Length}: {name}");
            _resumeAt = EditorApplication.timeSinceStartup + 5.0;
            EditorApplication.isPlaying = true;
            // 에디터 창이 뒤에 있으면 Play 요청이 다음 갱신까지 미뤄진다. 갱신을 바로 요청한다.
            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void Finish()
        {
            var restore = SessionState.GetString(RestoreKey, "").Split('|');
            SessionState.EraseString(QueueKey);
            SessionState.EraseString(RestoreKey);
            SessionState.EraseInt(IndexKey);
            EditorUtility.audioMasterMute = SessionState.GetBool(MutedKey, false);
            SessionState.EraseBool(MutedKey);
            var scene = EditorSceneManager.OpenScene(TrailerScenePath, OpenSceneMode.Single);
            SetActiveShots(scene, restore);
            Debug.Log($"[Trailer] 녹화를 마쳤습니다. {System.IO.Path.GetFullPath(OutputFolder)}");
        }

        // 켜고 끈 상태를 저장해야 Play가 그 상태로 시작한다. 끝나면 원래 상태로 다시 저장한다.
        private static void SetActiveShots(Scene scene, string[] names)
        {
            foreach (Transform shot in Launcher(scene).transform)
            {
                shot.gameObject.SetActive(names.Contains(shot.name));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static TrailerLauncher Launcher(Scene scene)
        {
            return scene
                .GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<TrailerLauncher>(true))
                .First(launcher => launcher != null);
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!Running)
            {
                return;
            }

            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                StopRecording();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                _resumeAt = EditorApplication.timeSinceStartup + 1.0;
            }
        }

        private static void Tick()
        {
            MuteMicrophone();
            // Game 창은 Play를 시작할 때 자기 음소거 상태를 다시 적용하므로 매 프레임 푼다.
            EditorUtility.audioMasterMute = false;
            string name = Queue[SessionState.GetInt(IndexKey, 0)];
            if (_controller == null)
            {
                if (TryGetStart(name, out _recordSeconds))
                {
                    StartRecording(name);
                }
                else if (EditorApplication.timeSinceStartup - _waitStartedAt > StartTimeoutSeconds)
                {
                    Debug.LogWarning($"[Trailer] {name} 컷이 시작되지 않아 건너뜁니다.");
                    Advance();
                }

                return;
            }

            SlowJumpscares();
            float elapsed = Time.time - _recordStartedAt;
            if (name == "Shot02_Logo" && FrontendBrandIntro.IsComplete && _logoDoneAt <= 0f)
            {
                _logoDoneAt = elapsed;
                _recordSeconds = elapsed + 0.5f;
            }

            if (elapsed >= _recordSeconds + TailSeconds)
            {
                // 영상 길이(게임 시간)가 실제 걸린 시간보다 짧으면 60fps를 못 냈다는 뜻이다.
                // 이때 실제 시간으로 움직이는 연출(점프스케어·계약서 도장)은 영상에서 빨라진다.
                double real = EditorApplication.timeSinceStartup - _recordRealStart;
                Debug.Log($"[Trailer] {name} 녹화: 영상 {elapsed:0.0}초, 실제 {real:0.0}초");
                StopRecording();
                Advance();
            }
        }

        private static void Advance()
        {
            SessionState.SetInt(IndexKey, SessionState.GetInt(IndexKey, 0) + 1);
            // Play가 실제로 꺼질 때까지 몇 프레임 더 돌므로 그동안 다음 컷 판정을 막는다.
            _leaving = true;
            EditorApplication.isPlaying = false;
        }

        // 컷이 화면에 나오기 시작했는지와 찍을 길이(초).
        private static bool TryGetStart(string name, out float seconds)
        {
            seconds = 0f;
            if (name == ContractName)
            {
                // 계약서 컷은 실제 시간(unscaledTime)으로 도장을 찍는데 녹화 준비에 1~2초가 걸려,
                // 로스터가 생긴 뒤 시작하면 앞 도장이 빠진다. Lobby 씬이 뜨는 순간부터 찍는다.
                seconds = ContractSeconds;
                return SceneManager.GetActiveScene().name == NetworkSession.LobbySceneName;
            }

            var launcher = UnityEngine.Object.FindFirstObjectByType<TrailerLauncher>(
                FindObjectsInactive.Include
            );
            var shotTransform = launcher != null ? launcher.transform.Find(name) : null;
            if (shotTransform == null)
            {
                return false;
            }

            if (shotTransform.TryGetComponent<TrailerLogoShot>(out _))
            {
                seconds = LogoMaxSeconds;
                return SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName;
            }

            if (!shotTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            var director = shotTransform.GetComponentInChildren<PlayableDirector>();
            // Timeline 없이 스크립트만 쓰는 컷은 Director가 재생 상태가 되지 않으므로 켜진 순간을 시작으로 본다.
            bool hasTimeline = director != null && director.playableAsset != null;
            if (hasTimeline && director.state != PlayState.Playing)
            {
                return false;
            }

            var shot = shotTransform.GetComponent<TrailerShot>();
            float fixedSeconds = new SerializedObject(shot).FindProperty("_seconds").floatValue;
            seconds = fixedSeconds > 0f || !hasTimeline ? fixedSeconds : (float)director.duration;
            return true;
        }

        private static void StartRecording(string name)
        {
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = name;
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
            };
            movie.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = 1920,
                OutputHeight = 1080,
            };
            movie.AudioInputSettings.PreserveAudio = true;
            movie.OutputFile = $"{OutputFolder}/{name}";

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.FrameRate = 60f;
            settings.CapFrameRate = true;

            _controller = new RecorderController(settings);
            _controller.PrepareRecording();
            _controller.StartRecording();
            _recordStartedAt = Time.time;
            _recordRealStart = EditorApplication.timeSinceStartup;
        }

        private static void StopRecording()
        {
            if (_controller != null && _controller.IsRecording())
            {
                _controller.StopRecording();
            }

            _controller = null;
        }

        // 녹화기는 60fps가 안 나오면 게임 시간(Time.time)을 늦춰 프레임마다 1/60초씩 찍는다.
        // 사망 점프스케어는 실제 시간(unscaledTime)으로 움직여 그대로 두면 영상에서 몇 배 빨라지므로,
        // 이번 프레임에 실제 시간이 게임 시간보다 더 흐른 만큼 시작 시각을 뒤로 밀어 게임 시간에 맞춘다.
        private static readonly FieldInfo _jumpscareStartedAt =
            typeof(DeathJumpscarePresenter).GetField(
                "_startedAt",
                BindingFlags.Instance | BindingFlags.NonPublic
            );

        private static void SlowJumpscares()
        {
            // 에디터 갱신은 한 프레임에 여러 번 올 수 있어 프레임마다 한 번만 민다.
            float drift = Time.unscaledDeltaTime - Time.deltaTime;
            if (drift <= 0f || _jumpscareStartedAt == null || Time.frameCount == _slowedFrame)
            {
                return;
            }

            _slowedFrame = Time.frameCount;

            foreach (
                var presenter in UnityEngine.Object.FindObjectsByType<DeathJumpscarePresenter>(
                    FindObjectsSortMode.None
                )
            )
            {
                float startedAt = (float)_jumpscareStartedAt.GetValue(presenter);
                _jumpscareStartedAt.SetValue(presenter, startedAt + drift);
            }
        }

        // 음성 채팅은 마이크 음량을 보내기 전에 곱한다(ProximityVoice). 설정 파일은 건드리지 않도록 장치 값만 매 프레임 0으로 둔다.
        private static void MuteMicrophone()
        {
            var voice = UnityEngine.Object.FindFirstObjectByType<ProximityVoice>();
            if (voice == null)
            {
                return;
            }

            var input = typeof(ProximityVoice)
                .GetField("_micInput", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(voice);
            var device = input?.GetType().GetProperty("Device")?.GetValue(input);
            device?.GetType().GetProperty("VolumeMultiplier")?.SetValue(device, 0f);
        }
    }
}
