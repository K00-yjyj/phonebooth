using System;
using UnityEngine;

namespace FactoryEscape.Audio.Narration
{
    // 안내 방송 대본과 재생 설정. Resources/Narration 에셋 하나만 읽는다.
    // 대사의 {0}은 완료한 작업 수, {1}은 목표 수, {2}는 남은 작업 수로 바뀐다. 생존 인원 안내는 {0}이 생존 인원이다.
    [CreateAssetMenu(menuName = "Factory Escape/Narration Script", fileName = "Narration")]
    public sealed class NarrationScript : ScriptableObject
    {
        private const string ResourcePath = "Narration";

        [Serializable]
        public sealed class Line
        {
            public NarrationCue Cue;

            [TextArea(2, 6)]
            public string Korean;

            [TextArea(2, 6)]
            public string English;
        }

        [SerializeField]
        private bool _enabled = true;

        // 성우 교체는 이 칸만 바꾼다.
        [SerializeField]
        private NarrationVoice _voice;

        // 자막 앞에 붙는 말하는 사람 표시. 비우면 붙이지 않는다.
        [SerializeField]
        private string _speakerKorean = "시설 안내";

        [SerializeField]
        private string _speakerEnglish = "FACILITY";

        [Header("Chime")]
        // 대사 앞의 "삐- 치지직". 비어 있으면 코드로 만든 소리를 쓴다.
        [SerializeField]
        private AudioClip _chime;

        [SerializeField, Min(0f)]
        private float _chimeToVoiceSeconds = 0.25f;

        [Header("Playback")]
        [SerializeField, Range(0f, 1f)]
        private float _volume = 0.9f;

        // 녹음이 없을 때 자막을 띄워 두는 시간: 글자 수 × 이 값, 최소 _minSubtitleSeconds.
        [SerializeField, Min(0f)]
        private float _secondsPerCharacter = 0.07f;

        [SerializeField, Min(0f)]
        private float _minSubtitleSeconds = 3f;

        [SerializeField, Min(0f)]
        private float _gapSeconds = 0.8f;

        [Header("Cues")]
        // 미션 진행 안내를 몇 개 완료마다 할지. 마지막 작업은 탈출 개방 안내가 대신한다.
        [SerializeField, Min(1)]
        private int _progressEvery = 1;

        // 오입력 경보가 이어서 울려도 안내는 이 간격 안에 한 번만 한다.
        [SerializeField, Min(0f)]
        private float _wrongInputCooldownSeconds = 20f;

        // 문이 열린 뒤 이 간격마다 생존 인원을 안내한다. 0이면 하지 않는다.
        [SerializeField, Min(0f)]
        private float _aliveCountIntervalSeconds = 60f;

        [SerializeField]
        private Line[] _lines = Array.Empty<Line>();

        public bool Enabled => _enabled;
        public NarrationVoice Voice => _voice;
        public string SpeakerKorean => _speakerKorean;
        public string SpeakerEnglish => _speakerEnglish;
        public AudioClip Chime => _chime;
        public float ChimeToVoiceSeconds => _chimeToVoiceSeconds;
        public float Volume => _volume;
        public float GapSeconds => _gapSeconds;
        public int ProgressEvery => _progressEvery;
        public float WrongInputCooldownSeconds => _wrongInputCooldownSeconds;
        public float AliveCountIntervalSeconds => _aliveCountIntervalSeconds;

        public static NarrationScript Load()
        {
            return Resources.Load<NarrationScript>(ResourcePath);
        }

        public string Text(NarrationCue cue, bool korean)
        {
            foreach (var line in _lines)
            {
                if (line.Cue == cue)
                {
                    var text = korean ? line.Korean : line.English;
                    if (string.IsNullOrEmpty(text))
                    {
                        // 한쪽 언어만 쓴 대사는 다른 언어로라도 띄운다.
                        text = korean ? line.English : line.Korean;
                    }

                    return text;
                }
            }

            return null;
        }

        public float SubtitleSeconds(string text)
        {
            return Mathf.Max(_minSubtitleSeconds, text.Length * _secondsPerCharacter);
        }
    }
}
