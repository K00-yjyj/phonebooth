using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Audio
{
    // 다른 층에서 나는 3D 소리를 근거리 음성(ProximityVoiceOutput)처럼 층마다 OtherFloorVolume배로 줄이고 먹먹하게 한다.
    // Unity 3D 소리는 바닥을 막지 않고 좌우로만 방향을 나눠, 위·아래층 소리가 같은 층 소리처럼 들렸다.
    // "먹먹하면 다른 층"으로 구분하게 한다.
    // 크기는 AudioSource.volume을 건드리지 않고(설정 음량·다른 코드가 쓴다) 오디오 필터에서 곱해 PlayOneShot에도 적용된다.
    [RequireComponent(typeof(AudioSource))]
    public sealed class OtherFloorMuffle : MonoBehaviour
    {
        public const float OtherFloorVolume = 0.35f;
        public const float OtherFloorHighCutHz = 1000f;

        private MonsterSettings _monsterSettings;
        private AudioLowPassFilter _lowPass;

        // 메인 스레드가 정하고 오디오 스레드가 읽는다. 버퍼 하나에 걸쳐 바꿔 뚝 끊기지 않게 한다.
        private volatile float _targetGain = 1f;
        private float _appliedGain = 1f;

        // AddComponent 바로 뒤에 부른다. 층 높이는 MonsterSettings 기준이고, 없으면 아무것도 바꾸지 않는다.
        public void Setup(MonsterSettings monsterSettings)
        {
            _monsterSettings = monsterSettings;
        }

        private void Awake()
        {
            _lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.cutoffFrequency = OtherFloorHighCutHz;
            _lowPass.enabled = false;
        }

        private void LateUpdate()
        {
            var listener = ActiveAudioListener.Current;
            int floorGap = 0;
            if (_monsterSettings != null && listener != null)
            {
                floorGap = Mathf.Abs(
                    _monsterSettings.FloorOf(transform.position)
                        - _monsterSettings.FloorOf(listener.transform.position)
                );
            }

            _lowPass.enabled = floorGap > 0;
            _targetGain = Mathf.Pow(OtherFloorVolume, floorGap);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float target = _targetGain;
            float start = _appliedGain;
            int frames = data.Length / channels;
            for (int frame = 0; frame < frames; frame++)
            {
                float gain = Mathf.Lerp(start, target, (frame + 1f) / frames);
                for (int c = 0; c < channels; c++)
                {
                    data[frame * channels + c] *= gain;
                }
            }

            _appliedGain = target;
        }
    }
}
