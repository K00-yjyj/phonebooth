using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물 목소리 흉내용으로, 받은 다른 사람 목소리의 최근 발화를 사람별로 메모리에만 둔다. 디스크에는 쓰지 않고 방을 나가면 지운다.
    // ProximityVoice가 디코딩한 소리를 넘긴다. 자기 목소리는 받지 않으므로 여기 없다.
    public static class MimicVoiceMemory
    {
        // VAD가 무음 구간은 보내지 않으므로, 프레임이 이만큼 끊기면 다음 발화로 본다.
        private const float UtteranceGapSeconds = 0.4f;

        // 흉내는 3초 동안 이어지므로 발화도 그 길이까지만 모은다.
        private const float MaxUtteranceSeconds = 3f;

        // 이보다 짧은 소리(헛기침·잡음)는 흉내로 쓰지 않는다.
        private const float MinUtteranceSeconds = 0.6f;

        private const int UtterancesPerSpeaker = 4;

        private sealed class Utterance
        {
            public readonly List<float> Samples = new();
            public int Frequency;
            public int Channels;

            public bool IsLongEnough => Samples.Count >= MinUtteranceSeconds * Frequency * Channels;
        }

        private sealed class Speaker
        {
            public readonly List<Utterance> Utterances = new();
            public float LastFrameTime;
        }

        private static readonly Dictionary<ulong, Speaker> _speakers = new();
        private static readonly List<Utterance> _picks = new();

        public static void Record(ulong speakerId, float[] samples, int frequency, int channels)
        {
            if (!_speakers.TryGetValue(speakerId, out Speaker speaker))
            {
                speaker = new Speaker();
                _speakers[speakerId] = speaker;
            }

            float now = Time.unscaledTime;
            List<Utterance> utterances = speaker.Utterances;
            Utterance current = utterances.Count > 0 ? utterances[utterances.Count - 1] : null;
            if (
                current == null
                || now - speaker.LastFrameTime > UtteranceGapSeconds
                || current.Frequency != frequency
                || current.Channels != channels
            )
            {
                // 짧은 소리가 긴 발화를 밀어내지 않게, 너무 짧게 끝난 직전 발화는 새 발화로 덮는다.
                if (current != null && !current.IsLongEnough)
                {
                    utterances.RemoveAt(utterances.Count - 1);
                }

                current = new Utterance { Frequency = frequency, Channels = channels };
                utterances.Add(current);
                if (utterances.Count > UtterancesPerSpeaker)
                {
                    utterances.RemoveAt(0);
                }
            }

            speaker.LastFrameTime = now;
            int maxSamples = Mathf.RoundToInt(MaxUtteranceSeconds * frequency) * channels;
            int count = Mathf.Min(samples.Length, maxSamples - current.Samples.Count);
            for (int i = 0; i < count; i++)
            {
                current.Samples.Add(samples[i]);
            }
        }

        // 그 사람의 최근 발화 중 충분히 긴 것 하나를 무작위로 복사해 준다.
        public static bool TryGetUtterance(
            ulong speakerId,
            out float[] samples,
            out int frequency,
            out int channels
        )
        {
            samples = null;
            frequency = 0;
            channels = 0;
            if (!_speakers.TryGetValue(speakerId, out Speaker speaker))
            {
                return false;
            }

            _picks.Clear();
            foreach (Utterance utterance in speaker.Utterances)
            {
                if (utterance.IsLongEnough)
                {
                    _picks.Add(utterance);
                }
            }

            if (_picks.Count == 0)
            {
                return false;
            }

            Utterance picked = _picks[Random.Range(0, _picks.Count)];
            samples = picked.Samples.ToArray();
            frequency = picked.Frequency;
            channels = picked.Channels;
            return true;
        }

        public static void Clear()
        {
            _speakers.Clear();
        }
    }
}
