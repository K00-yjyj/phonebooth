using System;
using System.Runtime.InteropServices;
using Adrenak.UniVoice;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // 스피커로 나간 소리를 기준으로 마이크에 다시 들어온 울림을 지운다(WebRTC AEC3, Plugins/Windows/factory_aec.dll).
    // 스피커로 듣는 사람의 마이크가 남의 목소리를 되돌려 보내지 않고, 그 소리로 괴물을 부르지도 않게 한다.
    // 스피커 소리는 AudioListener의 오디오 스레드에서, 마이크 소리는 입력 필터(메인 스레드)에서 들어온다.
    // AEC3는 두 스레드에서 따로 불러도 되도록 만들어져 있다. 잠금은 해제와 겹치지 않게 하는 용도다.
    // DLL 다시 빌드는 tools/webrtc-aec/build.sh.
    public sealed class EchoCanceller : IAudioFilter, IDisposable
    {
        private const string Library = "factory_aec";

        // RNNoise와 같은 마이크 형식만 처리한다. 다른 형식은 그대로 보낸다.
        private const int CaptureFrequency = 48000;

        private readonly object _lock = new object();
        private readonly float[] _renderFrame;
        private readonly float[] _captureFrame = new float[CaptureFrequency / 100];
        private IntPtr _handle;
        private int _renderFill;
        private AudioListener _listener;
        private EchoReference _reference;

        public EchoCanceller()
        {
            // AEC3는 10 ms 단위로 받는다.
            int renderFrequency = AudioSettings.outputSampleRate;
            _renderFrame = new float[renderFrequency / 100];
            _handle = CreateNative(renderFrequency, CaptureFrequency);
        }

        // 씬마다 켜진 AudioListener가 바뀌므로 매 프레임 확인해 스피커 소리를 받는 컴포넌트를 옮겨 붙인다.
        public void FollowListener()
        {
            if (_listener != null && _listener.isActiveAndEnabled)
            {
                return;
            }

            if (_reference != null)
            {
                UnityEngine.Object.Destroy(_reference);
            }

            _listener = null;
            _reference = null;
            foreach (
                var listener in UnityEngine.Object.FindObjectsByType<AudioListener>(
                    FindObjectsSortMode.None
                )
            )
            {
                if (listener.isActiveAndEnabled)
                {
                    _listener = listener;
                    _reference = listener.gameObject.AddComponent<EchoReference>();
                    _reference.Canceller = this;
                    return;
                }
            }
        }

        // 오디오 스레드에서 부른다. 여러 채널은 평균해 모노로 넘긴다.
        public void Render(float[] data, int channels)
        {
            lock (_lock)
            {
                if (_handle == IntPtr.Zero)
                {
                    return;
                }

                for (int i = 0; i + channels <= data.Length; i += channels)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += data[i + c];
                    }

                    _renderFrame[_renderFill++] = sum / channels;
                    if (_renderFill == _renderFrame.Length)
                    {
                        ProcessRender(_handle, _renderFrame);
                        _renderFill = 0;
                    }
                }
            }
        }

        public AudioFrame Run(AudioFrame input)
        {
            if (input.frequency != CaptureFrequency || input.channelCount != 1)
            {
                return input;
            }

            var samples = Utils.Bytes.BytesToFloats(input.samples);
            lock (_lock)
            {
                if (_handle == IntPtr.Zero)
                {
                    return input;
                }

                int length = _captureFrame.Length;
                for (int start = 0; start + length <= samples.Length; start += length)
                {
                    Array.Copy(samples, start, _captureFrame, 0, length);
                    ProcessCapture(_handle, _captureFrame, 0);
                    Array.Copy(_captureFrame, 0, samples, start, length);
                }
            }

            input.samples = Utils.Bytes.FloatsToBytes(samples);
            return input;
        }

        public void Dispose()
        {
            if (_reference != null)
            {
                UnityEngine.Object.Destroy(_reference);
            }

            lock (_lock)
            {
                if (_handle != IntPtr.Zero)
                {
                    DestroyNative(_handle);
                    _handle = IntPtr.Zero;
                }
            }
        }

        [DllImport(Library, EntryPoint = "factory_aec_create")]
        private static extern IntPtr CreateNative(int renderRate, int captureRate);

        [DllImport(Library, EntryPoint = "factory_aec_destroy")]
        private static extern void DestroyNative(IntPtr handle);

        [DllImport(Library, EntryPoint = "factory_aec_process_render")]
        private static extern int ProcessRender(IntPtr handle, float[] frame);

        // delayMs는 참고값이다. AEC3가 스피커→마이크 지연을 스스로 찾는다.
        [DllImport(Library, EntryPoint = "factory_aec_process_capture")]
        private static extern int ProcessCapture(IntPtr handle, float[] frame, int delayMs);
    }
}
