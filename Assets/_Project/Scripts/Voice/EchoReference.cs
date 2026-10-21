using UnityEngine;

namespace FactoryEscape.Voice
{
    // EchoCanceller가 켜진 AudioListener에 붙인다. 스피커로 나갈 최종 소리를 복사해 넘기고, 소리 자체는 바꾸지 않는다.
    public sealed class EchoReference : MonoBehaviour
    {
        // 메인 스레드에서 정하고 오디오 스레드에서 읽는다.
        internal volatile EchoCanceller Canceller;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            Canceller?.Render(data, channels);
        }
    }
}
