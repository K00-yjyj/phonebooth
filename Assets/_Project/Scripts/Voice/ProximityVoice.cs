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
using FactoryEscape.Monster;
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

        private const string DeadTag = "dead";
        private const string AliveTag = "alive";

        // 층 계산을 괴물·소음과 맞춘다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        private readonly Dictionary<ulong, float> _lastVoiceTimes = new Dictionary<ulong, float>();
        private readonly Dictionary<int, ProximityVoiceOutput> _outputs =
            new Dictionary<int, ProximityVoiceOutput>();
        private NGOClient _client;
        private NGOServer _server;
        private ClientSession<int> _session;
        private UniMicInput _micInput;
#if VOICE_ECHO_CANCEL
        private EchoCanceller _echoCanceller;
#endif

        private void Start()
        {
            Mic.Init();
            _client = new NGOClient();
            _server = new NGOServer(_client);
            _server.OnClientVoiceSettingsUpdated += ApplyChannels;
            _micInput = new UniMicInput(null);
            _session = new ClientSession<int>(_client, _micInput, StreamedAudioSourceOutput.New);

            // 울림 제거는 스피커 소리와 그대로 비교해야 하므로 다른 처리보다 먼저 한다.
#if VOICE_ECHO_CANCEL
            _echoCanceller = new EchoCanceller();
            _session.InputFilters.Add(_echoCanceller);
#endif

            // 잡음을 먼저 지워야 VAD가 타건·선풍기 소리를 말소리로 보지 않고, 괴물도 부르지 않는다.
#if VOICE_DENOISE
            _session.InputFilters.Add(new SpeechDenoiser());
#endif
            _session.InputFilters.Add(new SimpleVadFilter(new SimpleVad()));
            _session.InputFilters.Add(new LocalSpeechMarker(this));
            _session.InputFilters.Add(new ConcentusEncodeFilter());
            _session.AddOutputFilter<ConcentusDecodeFilter>(() => new ConcentusDecodeFilter());

            // 세션이 피어 출력을 먼저 만든 뒤에 붙도록 세션 생성 뒤에 구독한다.
            _client.OnPeerJoined += AttachProximity;
            _client.OnPeerLeft += peerId =>
            {
                _outputs.Remove(peerId);
                _lastVoiceTimes.Remove((ulong)peerId);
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
        private void ApplyChannel(ulong clientId)
        {
            var state = VoiceChannelState.Instance;
            bool dead = state != null && state.IsDead(clientId);
            bool receivesAll = clientId == NetworkManager.ServerClientId;
            int id = (int)clientId;
            if (
                _server.ClientVoiceSettings.TryGetValue(id, out var current)
                && current.myTags.Contains(DeadTag) == dead
                && current.myTags.Contains(AliveTag) != dead
                && current.mutedTags.Contains(DeadTag) == (!dead && !receivesAll)
                && current.mutedTags.Contains(AliveTag) == (dead && !receivesAll)
            )
            {
                return;
            }

            var settings = new VoiceSettings();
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
            if (
                _session.PeerOutputs.TryGetValue(peerId, out var output)
                && output is StreamedAudioSourceOutput streamed
            )
            {
                var proximity = streamed.gameObject.AddComponent<ProximityVoiceOutput>();
                proximity.Init((ulong)peerId, _monsterSettings);
                _outputs[peerId] = proximity;
            }
        }

        // 서버(호스트)는 다른 사람 음성을 모두 전달받으므로 여기서 누가 말하는지 안다.
        // 받는 쪽 재생 버퍼도 도착 흔들림에 맞춰 조절한다.
        private void OnPeerFrame(int peerId, AudioFrame frame)
        {
            _lastVoiceTimes[(ulong)peerId] = Time.time;
            if (_outputs.TryGetValue(peerId, out var output) && output != null)
            {
                output.OnFrameArrived(frame.timestamp);
            }
        }

        private void MarkLocalSpeaking()
        {
            _lastVoiceTimes[NetworkManager.Singleton.LocalClientId] = Time.time;
        }

        private void StartMic()
        {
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
            if (_micInput?.Device != null && _micInput.Device.IsRecording)
            {
                _micInput.Device.StopRecording();
            }

            _lastVoiceTimes.Clear();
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

        // 설정의 마이크 이름이 비어 있거나 지금 없는 장치면 첫 번째 장치를 쓴다.
        private static Mic.Device FindMicrophone()
        {
            var devices = Mic.AvailableDevices;
            var name = GameSettings.Current.MicrophoneDevice;
            return devices.FirstOrDefault(device => device.Name == name)
                ?? devices.FirstOrDefault();
        }

#if VOICE_DENOISE
        // RNNoise는 48 kHz 모노 기준으로 학습돼 다른 형식에 걸면 목소리가 뭉개진다. 그런 마이크는 그대로 보낸다.
        private sealed class SpeechDenoiser : IAudioFilter
        {
            private const int RNNoiseFrequency = 48000;

            private readonly RNNoiseFilter _rnnoise = new RNNoiseFilter();
            private bool _warnedFormat;

            public AudioFrame Run(AudioFrame input)
            {
                if (input.frequency == RNNoiseFrequency && input.channelCount == 1)
                {
                    return _rnnoise.Run(input);
                }

                if (!_warnedFormat)
                {
                    _warnedFormat = true;
                    Debug.LogWarning(
                        $"[ProximityVoice] 마이크가 {input.frequency} Hz·{input.channelCount}채널이라 잡음·울림 제거를 건너뜁니다."
                    );
                }

                return input;
            }
        }
#endif

        // VAD 뒤에 두어 실제로 말소리가 나간 프레임만 표시한다.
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
                return input;
            }
        }
    }
}
