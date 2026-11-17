using System.Collections.Generic;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.UI;
using FactoryEscape.Voice;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 게임에서 괴물이 추격하지 않는 동안(순찰·조사·수색) 정해진 간격마다, 같은 층 근처에 들을 사람이 있으면
    // 확률로 플레이어 목소리를 흉내 낸다(간격·거리·확률·쿨다운은 MonsterSettings).
    // 서버는 누구 목소리인지만 정해 알리고, 각 클라이언트가 자기가 받아 둔 그 사람의 최근 발화를 괴물 위치에서 튼다.
    // 흉내 당한 본인은 자기 목소리를 받지 않아 듣지 못한다.
    // 학습 씬은 네트워크 없이 돌아 여기서 아무것도 하지 않는다(학습 흉내는 MonsterAgent가 소음으로만 낸다).
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterVoiceMimic : NetworkBehaviour
    {
        // 서버: 산 채로 한 번이라도 말한 사람. 말한 적 없는 사람을 고르면 아무 소리도 안 난다.
        private readonly HashSet<ulong> _spokenClients = new();
        private readonly List<ulong> _candidates = new();

        // 서버: 이번 순찰 결정 때 괴물 근처에 있던 산 사람.
        private readonly List<ulong> _listeners = new();

        private MonsterBrain _brain;
        private ProximityVoice _voice;
        private AudioSource _source;
        private AudioLowPassFilter _muffle;
        private float _nextMimicTime;
        private float _nextCheckTime;

        // 서버에서만 발생한다. 흉내 낸 사람의 clientId. 매치 로그가 받는다.
        public event System.Action<ulong> Mimicked;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
        }

        public override void OnNetworkSpawn()
        {
            // 흉내 소리는 근거리 음성과 같은 규칙으로 들린다. 위치·크기·먹먹함은 재생 중 LateUpdate가 정한다.
            var mouth = new GameObject("MimicVoice");
            mouth.transform.SetParent(transform, false);
            _source = mouth.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            ProximityVoiceOutput.ConfigureSpatialSource(_source);
            _muffle = mouth.AddComponent<AudioLowPassFilter>();
            _muffle.cutoffFrequency = ProximityVoiceOutput.MuffledHighCutHz;
            _muffle.enabled = false;

            if (IsServer)
            {
                _nextMimicTime = Time.time + _brain.Settings.MimicCooldown;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_source != null && _source.clip != null)
            {
                Destroy(_source.clip);
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_voice == null)
            {
                _voice = FindAnyObjectByType<ProximityVoice>();
                if (_voice == null)
                {
                    return;
                }
            }

            // 죽은 뒤 한 말은 흉내 기록에 남지 않으므로, 산 채로 말한 사람만 후보로 센다.
            var channels = VoiceChannelState.Instance;
            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                if (_voice.IsSpeaking(clientId) && (channels == null || !channels.IsDead(clientId)))
                {
                    _spokenClients.Add(clientId);
                }
            }

            // 1.0.8에서는 순찰 방을 고르는 순간에만 시도해 근처에 사람이 있던 적이 없었다(S15P31E107-450).
            if (Time.time >= _nextCheckTime)
            {
                _nextCheckTime = Time.time + _brain.Settings.MimicCheckInterval;
                TryMimic();
            }
        }

        // 근거리 음성(ProximityVoiceOutput)처럼 소리 길·층 감쇠·벽 먹먹함·설정의 Voice 음량을 적용한다.
        // 사망자에게는 산 사람 목소리가 들리지 않으므로 흉내도 들리지 않게 한다.
        private void LateUpdate()
        {
            if (_source == null || !_source.isPlaying)
            {
                return;
            }

            // 외부 관전자(S15P31E107-617)는 관전 카메라 자리에 선 생존자처럼 같은 감쇠로 듣는다.
            var observer = SpectatorSlot.IsLocalSpectator ? SpectatorObserver.Current : null;
            var listener = NetworkManager.LocalClient?.PlayerObject;
            var channels = VoiceChannelState.Instance;
            if (
                observer == null
                && (
                    listener == null
                    || channels != null && channels.IsDead(NetworkManager.LocalClientId)
                )
            )
            {
                _source.volume = 0f;
                return;
            }

            float pathVolume = ProximityVoiceOutput.ProximityVolume(
                transform.position,
                observer != null ? observer.HearingPosition : listener.transform.position,
                _brain.Settings,
                out var apparentMouth,
                out bool muffled
            );
            _source.transform.position = apparentMouth;
            _muffle.enabled = muffled;
            _source.volume = GameSettings.Current.VoiceVolume * pathVolume;
        }

        // 쫓는 중에는 흉내 낼 틈이 없고, 환풍구 안에서는 들리지 않는다.
        // 들을 사람이 근처에 없으면 확률·쿨다운을 쓰지 않는다. 멀리서 흉내 내면 아무도 못 듣고 지나간다.
        private void TryMimic()
        {
            if (Time.time < _nextMimicTime || _brain.State == MonsterState.Chase || _brain.IsInVent)
            {
                return;
            }

            CollectNearbyListeners();
            if (
                _listeners.Count == 0
                || Random.value >= _brain.Settings.MimicChanceAt(_brain.Stage)
            )
            {
                return;
            }

            // 본인은 자기 흉내를 듣지 못하므로, 근처에 그 목소리를 들을 다른 사람이 있는 사람만 고른다.
            _candidates.Clear();
            foreach (ulong clientId in _spokenClients)
            {
                if (
                    NetworkManager.ConnectedClients.ContainsKey(clientId)
                    && (_listeners.Count > 1 || _listeners[0] != clientId)
                )
                {
                    _candidates.Add(clientId);
                }
            }

            if (_candidates.Count == 0)
            {
                return;
            }

            _nextMimicTime = Time.time + _brain.Settings.MimicCooldown;
            ulong speakerId = _candidates[Random.Range(0, _candidates.Count)];
            _brain.MimicVoice();
            PlayMimicRpc(speakerId);
            Mimicked?.Invoke(speakerId);
        }

        private void CollectNearbyListeners()
        {
            _listeners.Clear();
            var settings = _brain.Settings;
            float maxSqr = settings.MimicListenerDistance * settings.MimicListenerDistance;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (
                    player != null
                    && player.TryGetComponent(out MonsterTarget target)
                    && target.IsAlive
                    && settings.FloorOf(target.Position) == _brain.Floor
                    && (target.Position - transform.position).sqrMagnitude <= maxSqr
                )
                {
                    _listeners.Add(client.ClientId);
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayMimicRpc(ulong speakerId)
        {
            if (
                speakerId == NetworkManager.LocalClientId
                || !MimicVoiceMemory.TryGetUtterance(
                    speakerId,
                    out float[] samples,
                    out int frequency,
                    out int channels
                )
            )
            {
                return;
            }

            // 근거리 음성과 같은 증폭(플레이어별 볼륨 포함)과 부드러운 눌림을 쓴다.
            ProximityVoice.BoostReceivedVoice(samples, speakerId);

            if (_source.clip != null)
            {
                Destroy(_source.clip);
            }

            var clip = AudioClip.Create(
                "MimicVoice",
                samples.Length / channels,
                channels,
                frequency,
                false
            );
            clip.SetData(samples, 0);
            _source.clip = clip;
            _source.volume = 0f;
            _source.Play();
            Debug.Log($"[MonsterVoiceMimic] {speakerId}번 목소리 흉내 {clip.length:0.0}초");
        }
    }
}
