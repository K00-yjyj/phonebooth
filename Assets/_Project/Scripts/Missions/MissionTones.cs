using UnityEngine;

namespace FactoryEscape.Missions
{
    // 미션 효과음을 코드로 만든다. Click은 아직 이 소리를 쓴다.
    // Alarm은 MissionSettings.WrongInputAlarm 이 비었을 때만 쓰는 대비용으로 남겨 둔다.
    public static class MissionTones
    {
        private const int SampleRate = 44100;

        private static AudioClip _click;
        private static AudioClip _alarm;

        // 정보가 바뀔 때 실행 쪽에서 나는 짧은 딸깍.
        public static AudioClip Click =>
            _click != null ? _click : _click = Create("MissionClick", 0.06f, ClickWave);

        // 오입력 경보: 800 Hz와 1200 Hz를 0.25초씩 번갈아 2초 울린다.
        public static AudioClip Alarm =>
            _alarm != null ? _alarm : _alarm = Create("MissionAlarm", 2f, AlarmWave);

        private static float ClickWave(float time)
        {
            return Mathf.Sin(2f * Mathf.PI * 3200f * time) * Mathf.Exp(-time * 130f);
        }

        private static float AlarmWave(float time)
        {
            float frequency = Mathf.Repeat(time, 0.5f) < 0.25f ? 800f : 1200f;
            return Mathf.Sign(Mathf.Sin(2f * Mathf.PI * frequency * time)) * 0.6f;
        }

        private static AudioClip Create(string name, float length, System.Func<float, float> wave)
        {
            int samples = (int)(SampleRate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                data[i] = 0.3f * wave((float)i / SampleRate);
            }

            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
