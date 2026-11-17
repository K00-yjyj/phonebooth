// RNNoise4Unity에는 Windows·Android·iOS용 네이티브 파일만 있다. Mac·Linux에서 켜면 음성 시작 자체가 실패한다.
#if UNIVOICE_FILTER_RNNOISE4UNITY && (UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN))
#define VOICE_DENOISE
#endif

// 울림 제거 DLL(factory_aec)은 Windows용만 있다.
#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
#define VOICE_ECHO_CANCEL
#endif

using System.Collections.Generic;
using System.Linq;
using Adrenak.UniMic;
using Adrenak.UniVoice;
using Adrenak.UniVoice.Filters;
using Adrenak.UniVoice.Inputs;
using Adrenak.UniVoice.Networks;
using Adrenak.UniVoice.Outputs;
using Concentus.Enums;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // Bootstrap 씬의 NetworkManager 오브젝트에 붙인다. UniVoice는 접속 이벤트로 피어를 알아내므로 방에 들어가기 전에 만들어야 한다.
    // 음성은 서버를 거쳐 모두에게 가고, 듣는 쪽 ProximityVoiceOutput이 거리·층으로 크기를 정한다.
    // 서버는 말하는 사람의 플레이어에 VoiceNoiseEmitter.IsSpeaking을 켜서 괴물이 듣게 한다.
    public sealed class ProximityVoice : MonoBehaviour
    {
        // 무음 구간은 VAD가 보내지 않으므로, 마지막 소리 뒤 이 시간까지는 말하는 중으로 본다.
        private const float SpeakingHoldSeconds = 0.3f;

        // Opus가 받는 프레임 길이(2.5~60 ms) 중 하나다. 짧을수록 첫 소리가 빨리 나가고 패킷은 많아진다(20 ms = 초당 50개).
        internal const int FrameDurationMs = 20;
        internal const ConcentusFrequencies EncodedFrequency = ConcentusFrequencies.Frequency_16000;

        // 장치가 잠깐 빠졌다 다시 잡히면 Unity 녹음이 멈춘 채로 남는다. 방에 있는 동안 이 간격으로 확인해 다시 켠다.
        private const float MicCheckSeconds = 1f;

        // 매치 로그에서 "목소리 없음"을 나타내는 음량.
        public const float SilentDb = -100f;

        private const string DeadTag = "dead";
        private const string AliveTag = "alive";

        // 층 계산을 괴물·소음과 맞춘다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        private readonly Dictionary<ulong, float> _lastVoiceTimes = new Dictionary<ulong, float>();

        // 매치 로그용. 직전 TakeVoiceLevelDb 이후 사람별 가장 큰 프레임 RMS(0~1)다.
        private readonly Dictionary<ulong, float> _peakVoiceRms = new Dictionary<ulong, float>();

        // 괴물 청각용 최근 음량. 음성 소음 간격(0.5초)과 맞춰 그동안의 가장 큰 프레임을 본다.
        private const float RecentVoiceLevelSeconds = 0.5f;
        private readonly Dictionary<ulong, (float Rms, float Time)> _recentVoiceRms =
            new Dictionary<ulong, (float Rms, float Time)>();
        private NGOClient _client;
        private NGOServer _server;
        private ClientSession<int> _session;
        private UniMicInput _micInput;
        private PlaybackBoost _newBoost;
        private bool _inRoom;
        private float _nextMicCheck;
#if VOICE_ECHO_CANCEL
        private EchoCanceller _echoCanceller;
#endif

        private void Start()
        {
            Mic.Init();
            _client = new NGOClient();
            _server = new NGOServer(_client);
            _server.OnClientVoiceSettingsUpdated += ApplyChannels;
            TelephoneBooth.BroadcastRoutingChanged += ApplyChannels;
            _micInput = new UniMicInput(null);
            _session = new ClientSession<int>(_client, _micInput, StreamedAudioSourceOutput.New);

            _session.InputFilters.Add(new MicFormatConverter());

            // 울림 제거는 스피커 소리와 그대로 비교해야 하므로 형식 변환 다음, 다른 처리보다 먼저 한다.
#if VOICE_ECHO_CANCEL
            _echoCanceller = new EchoCanceller();
            _session.InputFilters.Add(_echoCanceller);
#endif

            // 잡음을 먼저 지워야 VAD가 타건·선풍기 소리를 말소리로 보지 않고, 괴물도 부르지 않는다.
#if VOICE_DENOISE
            _session.InputFilters.Add(new RNNoiseFilter());
#endif
            _session.InputFilters.Add(new SimpleVadFilter(new SimpleVad()));
            _session.InputFilters.Add(new LocalSpeechMarker(this));
            _session.InputFilters.Add(new ConcentusEncodeFilter(EncodedFrequency));
            _session.InputFilters.Add(new BroadcastInput());
            _session.AddOutputFilter<ConcentusDecodeFilter>(() => new ConcentusDecodeFilter());
            _session.AddOutputFilter<LateFrameDropper>(() => new LateFrameDropper());
            _session.AddOutputFilter<PlaybackBoost>(() => _newBoost = new PlaybackBoost(this));

            // 세션이 피어 출력을 먼저 만든 뒤에 붙도록 세션 생성 뒤에 구독한다.
            _client.OnPeerJoined += AttachProximity;
            _client.OnPeerLeft += peerId =>
            {
                _lastVoiceTimes.Remove((ulong)peerId);
                _peakVoiceRms.Remove((ulong)peerId);
                _recentVoiceRms.Remove((ulong)peerId);
            };
            _client.OnReceivedPeerAudioFrame += OnPeerFrame;

            var network = NetworkManager.Singleton;
            network.OnClientStarted += StartMic;
            network.OnClientStopped += StopMic;
            GameSettings.Changed += RestartMicIfDeviceChanged;
            GameSettings.Changed += ApplyMicVolume;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= RestartMicIfDeviceChanged;
            GameSettings.Changed -= ApplyMicVolume;
            TelephoneBooth.BroadcastRoutingChanged -= ApplyChannels;
            var network = NetworkManager.Singleton;
            if (network != null)
            {
                network.OnClientStarted -= StartMic;
                network.OnClientStopped -= StopMic;
            }

            StopMic(false);
            _session?.Dispose();
            if (_server != null)
            {
                _server.OnClientVoiceSettingsUpdated -= ApplyChannels;
            }

            _server?.Dispose();
#if VOICE_ECHO_CANCEL
            _echoCanceller?.Dispose();
#endif
        }

        private void Update()
        {
#if VOICE_ECHO_CANCEL
            _echoCanceller.FollowListener();
#endif
            // 외부 관전자는 듣기만 한다. 서버도 관전자 음성을 중계하지 않지만(ApplyChannel), 내 쪽에서 먼저 녹음·송신을 끈다.
            bool listenOnly = SpectatorSlot.IsLocalSpectator;
            if (_session != null)
            {
                _session.InputEnabled = !listenOnly;
            }

            if (listenOnly && _micInput?.Device != null && _micInput.Device.IsRecording)
            {
                _micInput.Device.StopRecording();
            }

            if (_inRoom && !listenOnly && Time.unscaledTime >= _nextMicCheck)
            {
                _nextMicCheck = Time.unscaledTime + MicCheckSeconds;
                RestartMicIfStopped();
            }

            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            foreach (var client in network.ConnectedClientsList)
            {
                ApplyChannel(client.ClientId);
                if (client.PlayerObject == null)
                {
                    continue;
                }

                var emitter = client.PlayerObject.GetComponent<VoiceNoiseEmitter>();
                if (emitter != null)
                {
                    emitter.IsSpeaking = IsSpeaking(client.ClientId);
                    emitter.VoiceLevelDb = RecentVoiceLevelDb(client.ClientId);
                }
            }
        }

        // 수신한 음성 프레임과 로컬 VAD 통과 프레임을 함께 읽어 UI도 실제 발화 상태를 쓴다.
        public bool IsSpeaking(ulong clientId)
        {
            return _lastVoiceTimes.TryGetValue(clientId, out var last)
                && Time.time - last < SpeakingHoldSeconds;
        }

        // 생존자와 사망자 음성은 서버에서 양방향으로 분리한다(UniVoice 태그 라우팅).
        // 클라이언트가 보낸 음성 설정은 쓰지 않고 서버가 정한 값으로 덮는다.
        // 호스트는 받는 쪽을 막지 않는다. 죽은 뒤에도 산 사람 음성을 받아야 괴물 청각(IsSpeaking)이 동작하고,
        // 다른 채널 목소리는 ProximityVoiceOutput이 음량 0으로 막는다.
        // 외부 관전자는 생존자·사망자 음성을 모두 받고(receivesAll), 관전자가 보낸 음성은 아무에게도 보내지 않는다(deafenAll).
        private void ApplyChannel(ulong clientId)
        {
            var state = VoiceChannelState.Instance;
            bool resultVoice = EscapeResultScreen.IsSuccessfulResultShowing;
            bool dead = !resultVoice && state != null && state.IsDead(clientId);
            bool spectator = SpectatorSlot.IsSpectator(clientId);
            bool receivesAll =
                resultVoice || clientId == NetworkManager.ServerClientId || spectator;
            bool broadcasting = TelephoneBooth.BroadcastBy(clientId) != null || spectator;
            int id = (int)clientId;
            if (
                _server.ClientVoiceSettings.TryGetValue(id, out var current)
                && current.myTags.Contains(DeadTag) == dead
                && current.myTags.Contains(AliveTag) != dead
                && current.mutedTags.Contains(DeadTag) == (!dead && !receivesAll)
                && current.mutedTags.Contains(AliveTag) == (dead && !receivesAll)
                && current.deafenAll == broadcasting
            )
            {
                return;
            }

            var settings = new VoiceSettings { deafenAll = broadcasting };
            settings.myTags.Add(dead ? DeadTag : AliveTag);
            if (!receivesAll)
            {
                settings.mutedTags.Add(dead ? AliveTag : DeadTag);
            }

            _server.ClientVoiceSettings[id] = settings;
        }

        private void ApplyChannels()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            foreach (var client in network.ConnectedClientsList)
            {
                ApplyChannel(client.ClientId);
            }
        }

        private void AttachProximity(int peerId)
        {
            if (_newBoost != null)
            {
                _newBoost.SpeakerId = (ulong)peerId;
                _newBoost = null;
            }

            if (
                _session.PeerOutputs.TryGetValue(peerId, out var output)
                && output is StreamedAudioSourceOutput streamed
            )
            {
                var proximity = streamed.gameObject.AddComponent<ProximityVoiceOutput>();
                proximity.Init((ulong)peerId, _monsterSettings);
            }
        }

        // 서버(호스트)는 다른 사람 음성을 모두 전달받으므로 여기서 누가 말하는지 안다.
        private void OnPeerFrame(int peerId, AudioFrame frame)
        {
            _lastVoiceTimes[(ulong)peerId] = Time.time;
        }

        private void MarkLocalSpeaking()
        {
            _lastVoiceTimes[NetworkManager.Singleton.LocalClientId] = Time.time;
        }

        // 직전 호출 이후 가장 큰 음량을 dBFS로 돌려주고 비운다. VAD를 통과한 프레임이 없었으면 SilentDb다.
        // talk(IsSpeaking)는 VAD 유지 시간 때문에 길게 잡히므로, 실제 목소리 크기는 이 값으로 본다.
        public float TakeVoiceLevelDb(ulong clientId)
        {
            if (!_peakVoiceRms.TryGetValue(clientId, out var peak) || peak <= 0f)
            {
                return SilentDb;
            }

            _peakVoiceRms.Remove(clientId);
            return Mathf.Max(SilentDb, 20f * Mathf.Log10(peak));
        }

        // 괴물 청각용으로 최근 목소리 크기를 읽기만 한다. 매치 로그의 TakeVoiceLevelDb 값은 건드리지 않는다.
        // 최근 RecentVoiceLevelSeconds 안의 가장 큰 프레임 음량이고, 그 사이 소리가 없었으면 SilentDb다.
        public float RecentVoiceLevelDb(ulong clientId)
        {
            if (
                !_recentVoiceRms.TryGetValue(clientId, out var recent)
                || recent.Rms <= 0f
                || Time.time - recent.Time > RecentVoiceLevelSeconds
            )
            {
                return SilentDb;
            }

            return Mathf.Max(SilentDb, 20f * Mathf.Log10(recent.Rms));
        }

        private void RecordVoiceLevel(ulong clientId, float[] samples)
        {
            if (samples.Length == 0)
            {
                return;
            }

            float sum = 0f;
            foreach (float sample in samples)
            {
                sum += sample * sample;
            }

            float rms = Mathf.Sqrt(sum / samples.Length);
            if (!_peakVoiceRms.TryGetValue(clientId, out var peak) || rms > peak)
            {
                _peakVoiceRms[clientId] = rms;
            }

            if (
                !_recentVoiceRms.TryGetValue(clientId, out var recent)
                || rms > recent.Rms
                || Time.time - recent.Time > RecentVoiceLevelSeconds
            )
            {
                _recentVoiceRms[clientId] = (rms, Time.time);
            }
        }

        private void StartMic()
        {
            _inRoom = true;
            var device = FindMicrophone();
            if (device == null)
            {
                Debug.LogWarning("[ProximityVoice] 마이크가 없어 듣기만 합니다.");
                return;
            }

            _micInput.Device = device;
            ApplyMicVolume();
            device.StartRecording(FrameDurationMs);
        }

        // 설정의 내 마이크 음량(0~1)을 보내기 전에 한 곳에서 곱한다. 미리보기·취소·적용 모두 Changed로 들어온다.
        private void ApplyMicVolume()
        {
            if (_micInput?.Device != null)
            {
                _micInput.Device.VolumeMultiplier = GameSettings.Current.MicrophoneVolume;
            }
        }

        // 방에 있을 때만 녹음한다.
        private void StopMic(bool wasHost)
        {
            _inRoom = false;
            if (_micInput?.Device != null && _micInput.Device.IsRecording)
            {
                _micInput.Device.StopRecording();
            }

            _lastVoiceTimes.Clear();
            _peakVoiceRms.Clear();
            _recentVoiceRms.Clear();
            MimicVoiceMemory.Clear();
        }

        private void RestartMicIfDeviceChanged()
        {
            var device = _micInput.Device;
            if (device == null || !device.IsRecording || FindMicrophone() == device)
            {
                return;
            }

            StopMic(false);
            StartMic();
        }

        private void RestartMicIfStopped()
        {
            var wanted = FindMicrophone();
            var device = _micInput.Device;
            if (wanted == null || device == wanted && device.IsRecording)
            {
                return;
            }

            Debug.LogWarning(
                $"[ProximityVoice] 마이크 녹음이 멈춰 {wanted.Name}(으)로 다시 시작합니다."
            );
            if (device != null && device.IsRecording)
            {
                device.StopRecording();
            }

            StartMic();
        }

        // 설정의 마이크 이름이 비어 있거나 지금 없는 장치면 첫 번째 장치를 쓴다.
        // UniMic 목록은 장치가 빠졌다 다시 잡히면 순서가 바뀌므로, 첫 번째는 Unity(운영체제) 장치 순서로 고른다.
        private static Mic.Device FindMicrophone()
        {
            var names = Microphone.devices;
            var name = GameSettings.Current.MicrophoneDevice;
            if (!names.Contains(name))
            {
                name = names.FirstOrDefault();
            }

            return Mic.AvailableDevices.FirstOrDefault(device => device.Name == name);
        }

        // 울림 제거와 RNNoise는 48 kHz 모노만 처리한다. 다른 형식의 마이크도 두 기능을 쓰도록 맨 앞에서 바꾼다.
        // 그대로 두면 스피커로 듣는 사람의 마이크에 남의 목소리가 다시 들어가 VAD를 통과하고 괴물을 부른다.
        // 음질 손실은 없다. Opus가 어차피 16 kHz로 줄여 보낸다.
        private sealed class MicFormatConverter : IAudioFilter
        {
            private const int TargetFrequency = 48000;

            // 프레임마다 따로 바꾸면 경계에서 틱 소리가 나므로 직전 프레임의 마지막 샘플에서 이어 보간한다.
            private float _previousSample;
            private int _loggedFrequency;
            private int _loggedChannels;

            public AudioFrame Run(AudioFrame input)
            {
                if (input.frequency == TargetFrequency && input.channelCount == 1)
                {
                    return input;
                }

                if (input.frequency <= 0 || input.channelCount <= 0)
                {
                    return input;
                }

                if (input.frequency != _loggedFrequency || input.channelCount != _loggedChannels)
                {
                    _loggedFrequency = input.frequency;
                    _loggedChannels = input.channelCount;
                    Debug.Log(
                        $"[ProximityVoice] 마이크가 {input.frequency} Hz·{input.channelCount}채널이라 48 kHz 모노로 바꿔 보냅니다."
                    );
                }

                var samples = Utils.Bytes.BytesToFloats(input.samples);
                int channels = input.channelCount;
                int monoLength = samples.Length / channels;
                int outputLength = (int)((long)monoLength * TargetFrequency / input.frequency);
                if (monoLength == 0 || outputLength == 0)
                {
                    return input;
                }

                var mono = new float[monoLength];
                for (int i = 0; i < monoLength; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += samples[i * channels + c];
                    }

                    mono[i] = sum / channels;
                }

                // 출력 마지막 샘플이 입력 마지막 샘플에 닿도록 맞춘다. 위치 -1은 직전 프레임의 마지막 샘플이다.
                var output = new float[outputLength];
                float step = (float)monoLength / outputLength;
                for (int i = 0; i < outputLength; i++)
                {
                    float position = (i + 1) * step - 1f;
                    int left = Mathf.FloorToInt(position);
                    float t = position - left;
                    float a = left < 0 ? _previousSample : mono[left];
                    float b = mono[Mathf.Min(left + 1, monoLength - 1)];
                    output[i] = a + (b - a) * t;
                }

                _previousSample = mono[monoLength - 1];
                input.samples = Utils.Bytes.FloatsToBytes(output);
                input.frequency = TargetFrequency;
                input.channelCount = 1;
                return input;
            }
        }

        // 마이크 목소리는 효과음보다 훨씬 작게 녹음되는데 AudioSource 음량은 1이 최대라, 받은 소리 자체를 키운다.
        // 플레이어별 볼륨(기본 0.5)을 여기서 곱해 기본은 5배, 최대 10배다(통화 상대는 PhoneGain배 더). 키운 뒤에 곱하면 눌린 소리가 작아지기만 하므로 먼저 곱한다.
        // 키운 뒤 BoostThreshold를 넘는 부분만 부드럽게 눌러 1을 넘지 않게 한다. 괴물 흉내도 같은 크기로 들리게 이 함수를 쓴다.
        public static void BoostReceivedVoice(
            float[] samples,
            ulong speakerId,
            float extraGain = 1f
        )
        {
            float gain = BoostMaxGain * PlayerVoiceVolumes.Get(speakerId) * extraGain;
            for (int i = 0; i < samples.Length; i++)
            {
                float boosted = samples[i] * gain;
                float size = Mathf.Abs(boosted);
                if (size > BoostThreshold)
                {
                    float over = (size - BoostThreshold) / (1f - BoostThreshold);
                    size = BoostThreshold + (1f - BoostThreshold) * (float)System.Math.Tanh(over);
                }

                samples[i] = Mathf.Sign(boosted) * size;
            }
        }

        private const float BoostMaxGain = 10f;
        private const float BoostThreshold = 0.6f;

        private sealed class PlaybackBoost : IAudioFilter
        {
            // 전화 음질 필터(300~3400 Hz)가 목소리 저음을 깎아 같은 배율이면 로비보다 작게 들린다. 통화 상대만 더 키운다.
            private const float PhoneGain = 2f;

            private readonly ProximityVoice _owner;

            // 세션이 피어 출력을 만들 때 이 필터를 먼저 만들고, 바로 뒤 AttachProximity가 주인을 정한다.
            public ulong SpeakerId;

            public PlaybackBoost(ProximityVoice owner)
            {
                _owner = owner;
            }

            public AudioFrame Run(AudioFrame input)
            {
                // LateFrameDropper가 버린 프레임. 음량 기록·흉내 기록에도 넣지 않는다.
                if (input.samples.Length == 0)
                {
                    return input;
                }

                float phoneGain = 1f;
                var channels = VoiceChannelState.Instance;
                var network = NetworkManager.Singleton;
                if (
                    !EscapeResultScreen.IsSuccessfulResultShowing
                    && channels != null
                    && network != null
                    && channels.AreInCall(network.LocalClientId, SpeakerId)
                )
                {
                    phoneGain = PhoneGain;
                }

                var samples = Utils.Bytes.BytesToFloats(input.samples);

                // 괴물 목소리 흉내용. 듣는 사람별 볼륨·통화 처리 전의 원래 목소리를 남긴다.
                // 산 사람이 산 사람에게서 받은 목소리만 남긴다. 호스트는 사망자 채널도 받고 사망자는 사망자 채널만 받으므로,
                // 그대로 남기면 사망자끼리 한 말이 흉내로 산 사람에게 들린다(부활한 뒤 포함).
                // 외부 관전자는 사망자 채널도 받으므로 흉내 기록에서 뺀다.
                bool aliveChannel =
                    !SpectatorSlot.IsLocalSpectator
                    && (
                        channels == null
                        || network == null
                        || (!channels.IsDead(SpeakerId) && !channels.IsDead(network.LocalClientId))
                    );
                if (aliveChannel)
                {
                    MimicVoiceMemory.Record(
                        SpeakerId,
                        samples,
                        input.frequency,
                        input.channelCount
                    );
                }

                _owner.RecordVoiceLevel(SpeakerId, samples);
                BoostReceivedVoice(samples, SpeakerId, phoneGain);
                input.samples = Utils.Bytes.FloatsToBytes(samples);
                return input;
            }
        }

        // 끊겼던 네트워크가 돌아오거나 씬을 불러오는 동안 밀린 말소리는 한꺼번에 도착한다. 그대로 틀면 재생 버퍼가
        // 부풀어 몇 초 전 말이 뒤늦게 들리고 한동안 늦게 들린다. 평소보다 MaxLateTicks 넘게 늦은 프레임은 버린다.
        // 보낸 시각은 말한 사람 PC 시계라 직접 비교할 수 없으므로, 최근 가장 빨리 도착한 지연을 기준으로 삼는다.
        // 기준은 Window마다 그동안의 최솟값으로 바꿔 경로가 계속 느려진 경우에도 몇 초 안에 다시 들리게 한다.
        // 디코더는 모든 프레임을 이어서 받아야 하므로 디코딩 뒤에 둔다. 빈 샘플을 돌려주면 세션이 재생에 넣지 않는다.
        private sealed class LateFrameDropper : IAudioFilter
        {
            private const long MaxLateTicks = 200 * System.TimeSpan.TicksPerMillisecond;
            private const long WindowTicks = 5 * System.TimeSpan.TicksPerSecond;

            private long _baseline = long.MaxValue;
            private long _windowMin = long.MaxValue;
            private long _windowEnd;

            public AudioFrame Run(AudioFrame input)
            {
                long now = System.DateTime.UtcNow.Ticks;
                long delay = now - input.timestamp;
                _windowMin = System.Math.Min(_windowMin, delay);
                if (now >= _windowEnd)
                {
                    _baseline = _windowMin;
                    _windowMin = long.MaxValue;
                    _windowEnd = now + WindowTicks;
                }

                if (delay - System.Math.Min(_baseline, _windowMin) > MaxLateTicks)
                {
                    input.samples = System.Array.Empty<byte>();
                }

                return input;
            }
        }

        // VAD 뒤에 두어 실제로 말소리가 나간 프레임만 표시한다.
        private sealed class BroadcastInput : IAudioFilter
        {
            public AudioFrame Run(AudioFrame input)
            {
                var network = NetworkManager.Singleton;
                if (network == null || input.samples.Length == 0)
                {
                    return input;
                }

                var booth = TelephoneBooth.BroadcastBy(network.LocalClientId);
                if (booth == null)
                {
                    return input;
                }

                booth.SendBroadcastFrame(input.samples, input.timestamp);
                return default;
            }
        }

        private sealed class LocalSpeechMarker : IAudioFilter
        {
            private readonly ProximityVoice _owner;

            public LocalSpeechMarker(ProximityVoice owner)
            {
                _owner = owner;
            }

            public AudioFrame Run(AudioFrame input)
            {
                _owner.MarkLocalSpeaking();
                _owner.RecordVoiceLevel(
                    NetworkManager.Singleton.LocalClientId,
                    Utils.Bytes.BytesToFloats(input.samples)
                );
                return input;
            }
        }
    }
}
