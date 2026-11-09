using System;
using Adrenak.UniMic;
using Concentus;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // 방송 전용 버퍼라 종료하거나 층을 벗어나면 남은 음성과 에코도 바로 끊을 수 있다.
    internal sealed class TelephoneBroadcastAudio : IDisposable
    {
        internal const int MaxPacketSize = 1024;
        private const int Frequency = (int)ProximityVoice.EncodedFrequency;
        private const int Channels = 1;
        private const int SamplesPerFrame = Frequency * ProximityVoice.FrameDurationMs / 1000;

        private readonly StreamedAudioSource _stream;
        private readonly AudioSource _source;
        private readonly IOpusDecoder _decoder = OpusCodecFactory.CreateDecoder(
            Frequency,
            Channels
        );
        private readonly float[] _samples = new float[SamplesPerFrame];
        private long _lastTimestamp = long.MinValue;

        internal double Deadline { get; }

        internal TelephoneBroadcastAudio(Transform parent, double deadline)
        {
            Deadline = deadline;
            var output = new GameObject("Telephone floor broadcast");
            output.transform.SetParent(parent, false);
            _stream = output.AddComponent<StreamedAudioSource>();
            _stream.TargetLatency = 0.15f;
            _stream.FrameLifetime = 0.1f;
            _source = _stream.UnityAudioSource;
            _source.spatialBlend = 0f;
            UpdateVolume();

            var echo = output.AddComponent<AudioEchoFilter>();
            echo.delay = 125f;
            echo.decayRatio = 0.33f;
            echo.dryMix = 0.85f;
            echo.wetMix = 0.35f;
        }

        internal void Feed(ulong speaker, byte[] packet, long timestamp)
        {
            if (timestamp <= _lastTimestamp)
            {
                return;
            }

            int decoded;
            try
            {
                decoded = _decoder.Decode(packet, _samples, SamplesPerFrame);
            }
            catch (Exception exception) when (exception is ArgumentException or OpusException)
            {
                return;
            }

            if (decoded != SamplesPerFrame)
            {
                return;
            }

            _lastTimestamp = timestamp;
            ProximityVoice.BoostReceivedVoice(_samples, speaker);
            _stream.Feed(Frequency, Channels, _samples);
        }

        internal void UpdateVolume()
        {
            _source.volume = GameSettings.Current.VoiceVolume;
        }

        public void Dispose()
        {
            _source.Stop();
            _source.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_source.gameObject);
            _decoder.Dispose();
        }
    }
}
