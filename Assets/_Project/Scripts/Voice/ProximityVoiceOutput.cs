using Adrenak.UniMic;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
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
        // 사람끼리 들리는 최대 거리. 25 m에서는 끝에서 갑자기 끊기는 느낌이라 넓히고 곡선을 바꿨다.
        // 괴물이 음성을 듣는 거리는 NoiseSettings의 음성 반경을 따로 쓴다.
        private const float HearingDistance = 40f;

        // 이 거리까지는 최대 음량으로 듣는다. 그 뒤로는 처음엔 빠르게, 끝으로 갈수록 천천히 줄어든다((1 - t)²).
        // 1 - t²는 끝 직전까지 크게 들리다 뚝 끊겼다.
        private const float FullVolumeDistance = 3f;

        // 소음과 같은 층간 감쇠. 층이 하나 다를 때마다 들리는 거리가 이만큼 줄어든다.
        private const float OtherFloorFactor = 0.35f;

        private const float MouthHeight = 1.6f;

        // 받은 소리를 모아 뒀다가 트는 시간(재생 버퍼). 짧으면 게임 중 프레임이 떨어질 때 버퍼가 자주 빈다.
        // Relay 2인 실측(S15P31E107-469)에서 도착 시간 흔들림이 상위 1%까지 약 60 ms라 기본값 0.25초에서 줄였다.
        // 값을 바꾸면 UniMic이 버퍼를 새로 만들며 재생을 끊으므로 고정한다.
        private const float PlayoutLatencySeconds = 0.15f;

        // 새 소리가 이만큼 안 오면 재생을 멈춘다. 버퍼보다 짧아야 한다. 길면 버퍼가 빈 뒤에도 링 버퍼에 남은
        // 예전 말소리를 빨리 감듯 다시 튼다. 여유분은 Update 한 번(30 fps 기준 약 33 ms)을 넘게 잡았다.
        private const float FrameLifetimeSeconds = 0.1f;

        // 버퍼가 목표보다 길어지면 UniMic이 빨리 틀어 따라잡는다. 기본(최대 20%)은 목소리가 높고 빨라져 어색하다.
        // 끊김 없이 따라잡는 범위에서 최대 5%만, 50 ms 넘게 벗어날 때만 바꾼다.
        private const float MaxPitchCorrection = 0.05f;
        private const float PitchDeadZoneSeconds = 0.05f;

        // 전화 음질. 일반 전화 대역(300~3400 Hz)만 남긴다.
        private const float PhoneLowCutHz = 300f;
        private const float PhoneHighCutHz = 3400f;

        // 벽·닫힌 문·바닥 너머 먹먹한 소리. 말소리 윤곽만 남기고 단어는 잘 안 들리게 1 kHz 위를 자른다.
        public const float MuffledHighCutHz = 1000f;

        // 먹먹한 소리는 거리 감쇠와 별도로 이만큼(약 -10 dB) 줄인다. 거리만으로는 벽 너머 3 m가 -0.6 dB라 그대로 들렸다.
        // 열린 문으로 돌아가는 길이 더 크게 들리면 그쪽을 고르므로 문이 열려 있으면 줄지 않는다.
        private const float MuffledVolume = 0.3f;

        // 바닥을 뚫고 오는 말소리는 층마다 이만큼(-20 dB) 더 줄인다. 바닥 직선은 수평 거리만 재서
        // 바로 위아래 층이 같은 방 수준으로 크게 들렸다. 계단 등 통로로 오는 길은 줄이지 않는다.
        private const float ThroughFloorVolume = 0.1f;

        private ulong _speakerId;
        private MonsterSettings _monsterSettings;
        private AudioSource _source;
        private Transform _speaker;
        private StreamedAudioSource _stream;
        private AudioHighPassFilter _phoneLowCut;
        private AudioLowPassFilter _highCut;

        public void Init(ulong speakerId, MonsterSettings monsterSettings)
        {
            _speakerId = speakerId;
            _monsterSettings = monsterSettings;

            // 재생 버퍼는 첫 소리가 들어올 때 이 값으로 만들어지므로 그 전에 정한다.
            _stream = GetComponent<StreamedAudioSource>();
            _stream.TargetLatency = PlayoutLatencySeconds;
            _stream.FrameLifetime = FrameLifetimeSeconds;
            _stream.PitchMaxCorrection = MaxPitchCorrection;
            _stream.PitchDeadZoneSec = PitchDeadZoneSeconds;
            _source = _stream.UnityAudioSource;
            ConfigureSpatialSource(_source);

            _phoneLowCut = gameObject.AddComponent<AudioHighPassFilter>();
            _phoneLowCut.cutoffFrequency = PhoneLowCutHz;
            _highCut = gameObject.AddComponent<AudioLowPassFilter>();
            SetFilters(false, false);
        }

        // 괴물 흉내(MonsterVoiceMimic)도 근거리 음성과 같은 규칙으로 들리게 이 두 함수를 쓴다.
        // 거리 감쇠는 소리 길로 직접 계산하므로 Unity 감쇠는 끄고 방향만 3D로 쓴다.
        public static void ConfigureSpatialSource(AudioSource source)
        {
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(
                AudioSourceCurveType.CustomRolloff,
                AnimationCurve.Constant(0f, 1f, 1f)
            );
            source.maxDistance = 500f;

            // 캐릭터를 따라 순간이동해도 음 높이가 변하지 않게 한다.
            source.dopplerLevel = 0f;

            // Steam Audio HRTF로 앞뒤·위아래 단서를 준다(프로젝트 Spatializer 설정). 거리 감쇠는 위에서 정한 대로 둔다.
            source.spatialize = true;
        }

        // speaker(발 위치)에서 listener까지 소리 길을 따라 들리는 크기(0~1, 설정 음량 제외)와 소리가 들려오는 입 위치를 정한다.
        // muffled이면 벽·닫힌 문·바닥 너머라 MuffledHighCutHz 위를 잘라야 한다.
        public static float ProximityVolume(
            Vector3 speaker,
            Vector3 listener,
            MonsterSettings monsterSettings,
            out Vector3 apparentMouth,
            out bool muffled
        )
        {
            int floorGap = Mathf.Abs(
                monsterSettings.FloorOf(speaker) - monsterSettings.FloorOf(listener)
            );
            var path = TracePath(speaker, listener, floorGap, out float volume);
            apparentMouth = path.ApparentPosition + Vector3.up * MouthHeight;
            muffled = path.Muffled;
            return volume;
        }

        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            if (_source == null || network == null)
            {
                return;
            }

            // 플레이어별 볼륨은 받은 소리를 키울 때(ProximityVoice.PlaybackBoost) 이미 곱했다.
            float volume = GameSettings.Current.VoiceVolume;
            if (EscapeResultScreen.IsSuccessfulResultShowing)
            {
                SetFilters(false, false);
                _source.spatialBlend = 0f;
                _source.volume = volume;
                return;
            }

            if (_speaker == null)
            {
                _speaker = FindPlayer(_speakerId);
            }

            // 외부 관전자(S15P31E107-617)는 게임 중 관전 카메라 자리에 선 생존자처럼 듣는다.
            // 같은 거리·층·벽 감쇠를 쓰고, 사망자 채널은 생존자처럼 듣지 않는다. 로비에서는 관전 카메라가 없어 아래 로비 규칙을 따른다.
            var observer = SpectatorSlot.IsLocalSpectator ? SpectatorObserver.Current : null;
            var listener = network.LocalClient?.PlayerObject;
            bool hasListener = observer != null || listener != null;
            var listenerPosition = Vector3.zero;
            if (observer != null)
            {
                listenerPosition = observer.HearingPosition;
            }
            else if (listener != null)
            {
                listenerPosition = listener.transform.position;
            }
            var channels = VoiceChannelState.Instance;
            ulong localId = network.LocalClientId;
            bool speakerDead = channels != null && channels.IsDead(_speakerId);
            bool listenerDead = observer == null && channels != null && channels.IsDead(localId);
            if (speakerDead != listenerDead || TelephoneBooth.BroadcastBy(_speakerId) != null)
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

            // 로비는 아무에게도 캐릭터가 없어 2D로 그대로 듣는다.
            // 게임 중 한쪽만 캐릭터가 없으면(중간 참가자·로딩 시간 초과) 위치를 몰라 맵 전체에 최대 음량이 되므로 끈다.
            if (_speaker == null && !hasListener)
            {
                _source.spatialBlend = 0f;
                _source.volume = volume;
                return;
            }

            if (_speaker == null || !hasListener)
            {
                _source.volume = 0f;
                return;
            }

            float pathVolume = ProximityVolume(
                _speaker.position,
                listenerPosition,
                _monsterSettings,
                out var mouth,
                out bool muffled
            );
            transform.position = mouth;
            SetFilters(false, muffled);
            _source.spatialBlend = 1f;
            _source.volume = volume * pathVolume;
        }

        private static float PathVolume(SoundRoomGraph.SoundPath path)
        {
            float t = Mathf.InverseLerp(
                FullVolumeDistance,
                HearingDistance,
                path.EffectiveDistance
            );
            float remaining = 1f - t;
            return remaining * remaining * (path.Muffled ? MuffledVolume : 1f);
        }

        // 벽·바닥을 뚫는 직선과 통로로 돌아가는 길 중 더 크게 들리는 쪽을 쓴다.
        // 맵이 없으면(테스트 씬) 층 감쇠만 반영한 직선으로 잰다.
        private static SoundRoomGraph.SoundPath TracePath(
            Vector3 speaker,
            Vector3 listener,
            int floorGap,
            out float volume
        )
        {
            var graph = SoundRoomGraph.Current;
            if (graph == null)
            {
                var straight = new SoundRoomGraph.SoundPath
                {
                    EffectiveDistance =
                        Vector3.Distance(speaker, listener) / Mathf.Pow(OtherFloorFactor, floorGap),
                    Muffled = floorGap > 0,
                    ApparentPosition = speaker,
                };
                volume = DirectVolume(straight, floorGap);
                return straight;
            }

            var direct = graph.Trace(speaker, listener, floorGap, OtherFloorFactor, out var route);
            volume = DirectVolume(direct, floorGap);
            if (route.HasValue && PathVolume(route.Value) > volume)
            {
                volume = PathVolume(route.Value);
                return route.Value;
            }

            return direct;
        }

        // 층이 다른데 먹먹하지 않은 직선은 여러 층에 걸친 한 방(계단실 등)이라 바닥을 뚫지 않는다.
        private static float DirectVolume(SoundRoomGraph.SoundPath direct, int floorGap)
        {
            int floorsThrough = direct.Muffled ? floorGap : 0;
            return PathVolume(direct) * Mathf.Pow(ThroughFloorVolume, floorsThrough);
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
