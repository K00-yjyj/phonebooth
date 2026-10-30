using UnityEngine;

namespace FactoryEscape.Audio.Narration
{
    // 안내 방송 앞의 "삐- 치지직"을 코드로 만든다. 대본 에셋에 안내음 클립을 넣으면 그쪽을 쓴다.
    public static class NarrationTones
    {
        private const int SampleRate = 44100;
        private const float BeepSeconds = 0.42f;
        private const float StaticSeconds = 0.55f;

        private static AudioClip _chime;

        public static AudioClip Chime => _chime != null ? _chime : _chime = CreateChime();

        // 1 kHz 삐 소리 뒤에 끊겼다 이어지는 잡음을 붙인다. 시드를 고정해 늘 같은 소리가 난다.
        private static AudioClip CreateChime()
        {
            int beep = (int)(SampleRate * BeepSeconds);
            int total = beep + (int)(SampleRate * StaticSeconds);
            var data = new float[total];
            var random = new System.Random(7);

            for (int i = 0; i < beep; i++)
            {
                float time = (float)i / SampleRate;
                float envelope =
                    Mathf.Min(1f, time * 60f) * Mathf.Min(1f, (BeepSeconds - time) * 30f);
                data[i] = 0.32f * envelope * Mathf.Sin(2f * Mathf.PI * 1000f * time);
            }

            float gate = 1f;
            for (int i = beep; i < total; i++)
            {
                // 약 15 ms마다 잡음 세기를 새로 정해 "치지직" 하고 끊기는 느낌을 낸다.
                if ((i - beep) % 660 == 0)
                {
                    gate =
                        random.NextDouble() < 0.35
                            ? 0.1f
                            : 0.4f + (float)random.NextDouble() * 0.6f;
                }

                float fade = 1f - (float)(i - beep) / (total - beep);
                data[i] = 0.22f * gate * fade * ((float)random.NextDouble() * 2f - 1f);
            }

            var clip = AudioClip.Create("NarrationChime", total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
