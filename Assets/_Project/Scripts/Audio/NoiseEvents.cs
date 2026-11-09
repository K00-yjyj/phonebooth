using System;
using UnityEngine;

namespace FactoryEscape.Audio
{
    // 괴물을 부르는 모든 소리가 지나가는 통로. 판정은 서버가 하므로 서버에서만 Emit한다.
    public static class NoiseEvents
    {
        public static event Action<NoiseEvent> Emitted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Emitted = null;
        }

        public static void Emit(
            NoiseType type,
            Vector3 position,
            int floor,
            float? voiceLevelDb = null
        )
        {
            Emitted?.Invoke(new NoiseEvent(type, position, floor, voiceLevelDb));
        }
    }
}
