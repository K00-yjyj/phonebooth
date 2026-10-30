using System;
using UnityEngine;

namespace FactoryEscape.Audio.Narration
{
    // 성우 한 명의 녹음 묶음. 성우를 바꿀 때는 이 에셋을 새로 만들어 대본(NarrationScript)의 Voice에 끼운다.
    // 녹음이 없는 상황은 안내음과 자막만 나온다.
    [CreateAssetMenu(menuName = "Factory Escape/Narration Voice", fileName = "NarrationVoice")]
    public sealed class NarrationVoice : ScriptableObject
    {
        [Serializable]
        public sealed class Recording
        {
            public NarrationCue Cue;

            // 미션 진행 안내처럼 숫자가 들어가는 대사는 숫자별로 녹음할 수 있다(완료 수).
            // 0이면 숫자와 상관없이 쓰는 녹음이다.
            [Min(0)]
            public int Count;

            public AudioClip Korean;
            public AudioClip English;
        }

        [SerializeField]
        private string _voiceName;

        [SerializeField]
        private Recording[] _recordings = Array.Empty<Recording>();

        public string VoiceName => _voiceName;

        // 숫자가 맞는 녹음을 먼저 찾고, 없으면 숫자 없는 녹음을 쓴다. 요청한 언어가 없으면 다른 언어 녹음을 쓴다.
        public AudioClip Find(NarrationCue cue, bool korean, int count)
        {
            AudioClip generic = null;
            foreach (var recording in _recordings)
            {
                if (recording.Cue != cue)
                {
                    continue;
                }

                var clip = Pick(recording, korean);
                if (clip == null)
                {
                    continue;
                }

                if (recording.Count == count && count > 0)
                {
                    return clip;
                }

                if (recording.Count == 0)
                {
                    generic = clip;
                }
            }

            return generic;
        }

        private static AudioClip Pick(Recording recording, bool korean)
        {
            var first = korean ? recording.Korean : recording.English;
            if (first != null)
            {
                return first;
            }

            return korean ? recording.English : recording.Korean;
        }
    }
}
