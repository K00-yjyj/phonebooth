using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // 플레이어별 음성 볼륨(0~1). 로비에서 정하고 음성 기능이 재생할 때 곱한다. 이번 실행 동안만 유지한다.
    public static class PlayerVoiceVolumes
    {
        private static readonly Dictionary<ulong, float> _volumes = new Dictionary<ulong, float>();

        public static event Action<ulong, float> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _volumes.Clear();
            Changed = null;
        }

        public static float Get(ulong clientId)
        {
            return _volumes.TryGetValue(clientId, out var volume) ? volume : 1f;
        }

        public static void Set(ulong clientId, float volume)
        {
            volume = Mathf.Clamp01(volume);
            _volumes[clientId] = volume;
            Changed?.Invoke(clientId, volume);
        }
    }
}
