using System;

namespace FactoryEscape.Voice
{
    // Runs on received PCM only. It never feeds microphone VAD or monster hearing.
    public sealed class TelephoneLineDsp
    {
        private float[] _delay = Array.Empty<float>();
        private int _write;
        private int _channels;
        private int _frequency;
        private double _time;
        private uint _noise = 9173;
        private float _severity;
        private float _staticLevel;
        private bool _hasHistory;

        public void Process(float[] samples, int frequency, int channels, float fault, float volume)
        {
            if (frequency <= 0 || channels <= 0)
            {
                return;
            }
            float target = Math.Abs(fault);
            if (target == 0f && _severity < 0.001f)
            {
                Reset();
                return;
            }
            if (_frequency != frequency || _channels != channels)
            {
                _frequency = frequency;
                _channels = channels;
                _delay = new float[frequency * channels / 2];
                _write = 0;
            }
            float step = 1f / (frequency * 0.08f);
            _hasHistory = true;
            for (int frame = 0; frame < samples.Length; frame += channels)
            {
                _severity += Math.Clamp(target - _severity, -step, step);
                _time += 1.0 / frequency;
                double flutter = Math.Sin(_time * 2.0 * Math.PI * 1.7);
                int offset = (int)(frequency * (0.16 + 0.022 * flutter)) * channels;
                double ring = Math.Sin(_time * 2.0 * Math.PI * (37 + 7 * Math.Sin(_time * 0.9)));
                float chatter = Math.Sin(_time * 41) * Math.Sin(_time * 17.3) > 0.67 ? 0.3f : 1f;
                float burst = Math.Sin(_time * 23.7) + Math.Sin(_time * 61.3) > 0.7 ? 1f : 0f;
                _staticLevel += Math.Clamp(
                    burst - _staticLevel,
                    -1f / (frequency * 0.009f),
                    1f / (frequency * 0.002f)
                );
                for (
                    int channel = 0;
                    channel < channels && frame + channel < samples.Length;
                    channel++
                )
                {
                    float dry = samples[frame + channel];
                    int read = (_write - offset + _delay.Length) % _delay.Length;
                    float echo = _delay[read];
                    _delay[_write] = dry;
                    _write = (_write + 1) % _delay.Length;
                    _noise ^= _noise << 13;
                    _noise ^= _noise >> 17;
                    _noise ^= _noise << 5;
                    float noise = (_noise / (float)uint.MaxValue * 2f - 1f);
                    float crackle =
                        Math.Abs(noise) > 0.995f ? Math.Sign(noise) * 0.18f * _staticLevel : 0f;
                    float grain = (noise * (0.045f + 0.22f * _staticLevel) + crackle) * volume;
                    float ghost = echo * (float)(0.30 + 0.12 * flutter);
                    float wet = (dry * (float)(0.70 + 0.24 * ring) + ghost) * chatter;
                    if (fault < 0f)
                    {
                        wet = wet * 0.32f + grain * 1.7f;
                    }
                    else
                    {
                        wet = (float)Math.Tanh(wet * 3.4f) * 0.68f + grain;
                        wet = (float)Math.Round(wet * 90f) / 90f;
                    }
                    samples[frame + channel] = Math.Clamp(
                        dry + (wet - dry) * _severity,
                        -0.96f,
                        0.96f
                    );
                }
            }
        }

        public void Reset()
        {
            _severity = 0f;
            _staticLevel = 0f;
            _write = 0;
            _time = 0;
            if (_hasHistory)
            {
                Array.Clear(_delay, 0, _delay.Length);
                _hasHistory = false;
            }
        }
    }
}
