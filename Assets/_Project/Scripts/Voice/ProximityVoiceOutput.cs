using System;
using Adrenak.UniMic;
using FactoryEscape.Audio;
using FactoryEscape.Monster;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // 다른 사람 목소리 하나를 재생한다. 말하는 사람 캐릭터가 있으면 그 입 위치에서 3D로 틀고,
    // 로비처럼 캐릭터가 없으면 모두에게 그대로 들리게 2D로 튼다.
    // 그 사람과 통화 중이면 거리와 상관없이 전화 음질 2D로 듣는다. 주변 사람에게는 평소처럼 근거리로 들린다.
    // 게임 씬에서는 방·통로를 따라 거리를 재고(SoundRoomGraph), 벽·닫힌 문 너머는 먹먹하게 통로 쪽에서 들린다.
    [RequireComponent(typeof(StreamedAudioSource))]
    public sealed class ProximityVoiceOutput : MonoBehaviour
    {
        // 사람끼리 들리는 최대 거리. 맵이 커져 긴 복도 끝에서도 들리도록 기획서 15 m보다 넓혔다.
        // 괴물이 음성을 듣는 거리는 NoiseSettings의 음성 반경을 따로 쓴다.
        private const float HearingDistance = 25f;

        // 이 거리까지는 최대 음량으로 듣는다. 그 뒤로는 처음엔 천천히, 끝으로 갈수록 빠르게 줄어든다(1 - t²).
        private const float FullVolumeDistance = 3f;

        // 소음과 같은 층간 감쇠. 층이 하나 다를 때마다 들리는 거리가 이만큼 줄어든다.
        private const float OtherFloorFactor = 0.35f;

        private const float MouthHeight = 1.6f;

        // 받은 소리를 모아 뒀다가 트는 시간(재생 버퍼). 처음엔 이 값으로 시작하고 네트워크 흔들림에 맞춰 조절한다.
        private const float StartLatencySeconds = 0.1f;
        private const float MaxLatencySeconds = 0.3f;

        // 전화 음질. 일반 전화 대역(300~3400 Hz)만 남긴다.
        private const float PhoneLowCutHz = 300f;
        private const float PhoneHighCutHz = 3400f;

        // 벽·닫힌 문 너머 먹먹한 소리. 말을 알아듣는 대역(1~2 kHz)은 남겨 너무 작게 느껴지지 않게 한다.
        private const float MuffledHighCutHz = 2000f;

        private ulong _speakerId;
        private MonsterSettings _monsterSettings;
        private AudioSource _source;
        private Transform _speaker;
        private StreamedAudioSource _stream;
        private AudioHighPassFilter _phoneLowCut;
        private AudioLowPassFilter _highCut;
        private readonly PlayoutDelayEstimator _delay = new PlayoutDelayEstimator();

        public void Init(ulong speakerId, MonsterSettings monsterSettings)
        {
            _speakerId = speakerId;
            _monsterSettings = monsterSettings;

            // 재생 버퍼는 첫 소리가 들어올 때 이 값으로 만들어지므로 그 전에 정한다.
            _stream = GetComponent<StreamedAudioSource>();
            _stream.TargetLatency = StartLatencySeconds;
            _source = _stream.UnityAudioSource;
            // 거리 감쇠는 소리 길로 직접 계산하므로 Unity 감쇠는 끄고 방향만 3D로 쓴다.
            _source.rolloffMode = AudioRolloffMode.Custom;
            _source.SetCustomCurve(
                AudioSourceCurveType.CustomRolloff,
                AnimationCurve.Constant(0f, 1f, 1f)
            );
            _source.maxDistance = 500f;

            // 캐릭터를 따라 순간이동해도 음 높이가 변하지 않게 한다.
            _source.dopplerLevel = 0f;

            _phoneLowCut = gameObject.AddComponent<AudioHighPassFilter>();
            _phoneLowCut.cutoffFrequency = PhoneLowCutHz;
            _highCut = gameObject.AddComponent<AudioLowPassFilter>();
            SetFilters(false, false);
        }

        // 소리 조각이 도착할 때마다 부른다. sentTicks는 보낸 PC가 녹음한 시각(UTC Ticks)이다.
        // 목표 재생 지연 = 한 프레임 + 네트워크 흔들림 95% 지점(PlayoutDelayEstimator).
        public void OnFrameArrived(long sentTicks)
        {
            _delay.OnPacket(
                DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond,
                sentTicks / (double)TimeSpan.TicksPerSecond
            );
            if (!_delay.HasEstimate)
            {
                return;
            }

            float frameSeconds = ProximityVoice.FrameDurationMs / 1000f;
            _stream.TargetLatency = Mathf.Clamp(
                frameSeconds + (float)_delay.TargetDelaySeconds,
                frameSeconds,
                MaxLatencySeconds
            );
        }

        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            if (_source == null || network == null)
            {
                return;
            }

            float volume = PlayerVoiceVolumes.Get(_speakerId) * GameSettings.Current.VoiceVolume;
            if (_speaker == null)
            {
                _speaker = FindPlayer(_speakerId);
            }

            var listener = network.LocalClient?.PlayerObject;
            var channels = VoiceChannelState.Instance;
            ulong localId = network.LocalClientId;
            bool speakerDead = channels != null && channels.IsDead(_speakerId);
            bool listenerDead = channels != null && channels.IsDead(localId);
            if (speakerDead != listenerDead)
            {
                SetFilters(false, false);
                _source.volume = 0f;
                return;
            }

            // 통화 상대: 거리·층과 상관없이 전화 음질로 듣는다.
            bool onCall = channels != null && channels.AreInCall(localId, _speakerId);
            SetFilters(onCall, false);
            if (onCall)
            {
                _source.spatialBlend = 0f;
                _source.volume = volume;
                return;
            }

            // 사망자 채널: 사망자끼리는 어디서든 그대로 들린다. 생존자에게는 서버가 보내지 않지만 한 번 더 막는다.
            if (speakerDead)
            {
                _source.spatialBlend = 0f;
                _source.volume = volume;
                return;
            }

            if (_speaker == null || listener == null)
            {
                _source.spatialBlend = 0f;
                _source.volume = volume;
                return;
            }

            int floorGap = Mathf.Abs(
                _monsterSettings.FloorOf(_speaker.position)
                    - _monsterSettings.FloorOf(listener.transform.position)
            );
            var path = TracePath(_speaker.position, listener.transform.position, floorGap);
            transform.position = path.ApparentPosition + Vector3.up * MouthHeight;
            SetFilters(false, path.Muffled);
            _source.spatialBlend = 1f;
            _source.volume = volume * DistanceVolume(path.EffectiveDistance);
        }

        private static float DistanceVolume(float distance)
        {
            float t = Mathf.InverseLerp(FullVolumeDistance, HearingDistance, distance);
            return 1f - t * t;
        }

        // 맵이 없으면(테스트 씬) 층 감쇠만 반영한 직선으로 잰다.
        private static SoundRoomGraph.SoundPath TracePath(
            Vector3 speaker,
            Vector3 listener,
            int floorGap
        )
        {
            var graph = SoundRoomGraph.Current;
            if (graph != null)
            {
                return graph.Trace(speaker, listener, floorGap, OtherFloorFactor);
            }

            return new SoundRoomGraph.SoundPath
            {
                EffectiveDistance =
                    Vector3.Distance(speaker, listener) / Mathf.Pow(OtherFloorFactor, floorGap),
                Muffled = floorGap > 0,
                ApparentPosition = speaker,
            };
        }

        // 전화와 먹먹함은 같은 저역 통과 필터를 다른 값으로 쓴다.
        private void SetFilters(bool phone, bool muffled)
        {
            _phoneLowCut.enabled = phone;
            _highCut.enabled = phone || muffled;
            _highCut.cutoffFrequency = phone ? PhoneHighCutHz : MuffledHighCutHz;
        }

        // 클라이언트는 다른 사람의 플레이어를 직접 조회할 수 없어서 스폰된 오브젝트에서 찾는다.
        private static Transform FindPlayer(ulong clientId)
        {
            var network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                return null;
            }

            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsPlayerObject && spawned.OwnerClientId == clientId)
                {
                    return spawned.transform;
                }
            }

            return null;
        }
    }
}
