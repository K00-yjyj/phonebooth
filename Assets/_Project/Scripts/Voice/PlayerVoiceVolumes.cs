using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Voice
{
    // 플레이어별 음성 볼륨(0~1). 로비에서 정하고 음성 기능이 재생할 때 곱한다. 방에 있는 동안만 유지한다.
    // 기본은 가운데(0.5)라 작은 마이크는 키우고 큰 마이크는 줄일 수 있다. 실제 배율은 ProximityVoice.PlaybackBoost가 정한다.
    public static class PlayerVoiceVolumes
    {
        public const float DefaultVolume = 0.5f;

        private static readonly Dictionary<ulong, float> _volumes = new Dictionary<ulong, float>();

        public static event Action<ulong, float> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _volumes.Clear();
            Changed = null;
        }

        // 방을 나가면 부른다. 다음 방에서 같은 클라이언트 ID를 받은 다른 사람에게 볼륨이 남지 않게 한다.
        public static void Clear()
        {
            _volumes.Clear();
        }

        public static float Get(ulong clientId)
        {
            return _volumes.TryGetValue(clientId, out var volume) ? volume : DefaultVolume;
        }

        public static void Set(ulong clientId, float volume)
        {
            volume = Mathf.Clamp01(volume);
            _volumes[clientId] = volume;
            Changed?.Invoke(clientId, volume);
        }
    }
}
