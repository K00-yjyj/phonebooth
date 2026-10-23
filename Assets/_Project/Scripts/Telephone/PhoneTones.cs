using UnityEngine;

namespace FactoryEscape.Telephone
{
    // 전화 효과음을 코드로 만든다. 사운드 에셋(S15P31E107-166)이 생기면 그 클립으로 바꾼다.
    // 주파수와 박자는 일반 전화 신호음(북미 기준)을 따른다.
    public static class PhoneTones
    {
        private const int SampleRate = 44100;

        private static AudioClip _bell;
        private static AudioClip _ringback;
        private static AudioClip _busySignal;

        // 벨: 2초 울리고 4초 쉰다. 20 Hz로 떨리는 1 kHz 소리다.
        public static AudioClip Bell =>
            _bell != null ? _bell : _bell = Create("PhoneBell", 6f, 2f, BellWave);

        // 연결음: 건 사람에게 들리는 신호. 440+480 Hz, 2초 울리고 4초 쉰다.
        public static AudioClip Ringback =>
            _ringback != null
                ? _ringback
                : _ringback = Create("PhoneRingback", 6f, 2f, t => Dual(t, 440f, 480f));

        // 통화 중 신호: 480+620 Hz, 0.5초 울리고 0.5초 쉰다.
        public static AudioClip BusySignal =>
            _busySignal != null
                ? _busySignal
                : _busySignal = Create("PhoneBusy", 1f, 0.5f, t => Dual(t, 480f, 620f));

        private static float BellWave(float time)
        {
            float trill = Mathf.Sin(2f * Mathf.PI * 20f * time) > 0f ? 1f : 0.3f;
            return Mathf.Sin(2f * Mathf.PI * 1000f * time) * trill;
        }

        private static float Dual(float time, float low, float high)
        {
            return 0.5f
                * (Mathf.Sin(2f * Mathf.PI * low * time) + Mathf.Sin(2f * Mathf.PI * high * time));
        }

        private static AudioClip Create(
            string name,
            float length,
            float onSeconds,
            System.Func<float, float> wave
        )
        {
            int samples = (int)(SampleRate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float time = (float)i / SampleRate;
                data[i] = time < onSeconds ? 0.25f * wave(time) : 0f;
            }

            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
