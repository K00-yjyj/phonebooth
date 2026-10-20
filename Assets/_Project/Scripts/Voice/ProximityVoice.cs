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

        private void Start()
        {
            Mic.Init();
            _client = new NGOClient();
            _server = new NGOServer(_client);
            _micInput = new UniMicInput(null);
            _session = new ClientSession<int>(_client, _micInput, StreamedAudioSourceOutput.New);
            _session.InputFilters.Add(new SimpleVadFilter(new SimpleVad()));
            _session.InputFilters.Add(new LocalSpeechMarker(this));
            _session.InputFilters.Add(new ConcentusEncodeFilter());
            _session.AddOutputFilter<ConcentusDecodeFilter>(() => new ConcentusDecodeFilter());

            // 세션이 피어 출력을 먼저 만든 뒤에 붙도록 세션 생성 뒤에 구독한다.
            _client.OnPeerJoined += AttachProximity;
            _client.OnPeerLeft += peerId => _outputs.Remove(peerId);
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
            _server?.Dispose();
        }

        private void Update()
        {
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
                    emitter.IsSpeaking =
                        _lastVoiceTimes.TryGetValue(client.ClientId, out var last)
                        && Time.time - last < SpeakingHoldSeconds;
                }
            }
        }

        // 사망자 목소리는 서버가 생존자에게 아예 보내지 않는다(UniVoice 태그 라우팅).
        // 클라이언트가 보낸 음성 설정은 쓰지 않고 서버가 정한 값으로 덮는다.
        private void ApplyChannel(ulong clientId)
        {
            var state = VoiceChannelState.Instance;
            bool dead = state != null && state.IsDead(clientId);
            int id = (int)clientId;
            if (
                _server.ClientVoiceSettings.TryGetValue(id, out var current)
                && current.myTags.Contains(DeadTag) == dead
                && current.mutedTags.Contains(DeadTag) != dead
            )
            {
                return;
            }

            var settings = new VoiceSettings();
            if (dead)
            {
                settings.myTags.Add(DeadTag);
            }
            else
            {
                settings.mutedTags.Add(DeadTag);
            }

            _server.ClientVoiceSettings[id] = settings;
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
