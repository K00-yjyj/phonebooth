using UnityEngine;

namespace FactoryEscape.Audio
{
    // 플레이어마다 카메라에 AudioListener가 있고 남의 것은 꺼져만 있다(관전 카메라도 따로 붙는다).
    // FindAnyObjectByType은 꺼진 것도 돌려주므로, 실제로 듣고 있는 켜진 것을 찾을 때 이걸 쓴다.
    public static class ActiveAudioListener
    {
        private static AudioListener _cached;

        // 매 프레임 여러 소리가 읽으므로 켜져 있는 동안은 찾은 것을 다시 쓴다.
        public static AudioListener Current
        {
            get
            {
                if (_cached == null || !_cached.isActiveAndEnabled)
                {
                    _cached = Find();
                }

                return _cached;
            }
        }

        public static AudioListener Find()
        {
            foreach (
                var listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
            )
            {
                if (listener.isActiveAndEnabled)
                {
                    return listener;
                }
            }

            return null;
        }
    }
}
