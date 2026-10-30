using System;
using UnityEngine;

namespace FactoryEscape.Audio
{
    // 기본값은 docs/design/game-design.md의 소음 표다. 조정은 에셋에서 한다.
    [CreateAssetMenu(menuName = "FactoryEscape/Noise Settings", fileName = "NoiseSettings")]
    public sealed class NoiseSettings : ScriptableObject
    {
        [SerializeField]
        private float _walkRadius = 4f;

        [SerializeField]
        private float _runRadius = 12f;

        [SerializeField]
        private float _phoneRingRadius = 35f;

        [SerializeField]
        private float _phoneCallRadius = 10f;

        [SerializeField]
        private float _elevatorRadius = 40f;

        [SerializeField]
        private float _machineRadius = 15f;

        [SerializeField]
        private float _voiceRadius = 15f;

        [SerializeField]
        private float _alarmRadius = 60f;

        [SerializeField, Range(0f, 1f)]
        private float _floorAttenuation = 0.35f;

        public float BaseRadius(NoiseType type)
        {
            switch (type)
            {
                case NoiseType.Walk:
                    return _walkRadius;
                case NoiseType.Run:
                    return _runRadius;
                case NoiseType.PhoneRing:
                    return _phoneRingRadius;
                case NoiseType.PhoneCall:
                    return _phoneCallRadius;
                case NoiseType.Elevator:
                    return _elevatorRadius;
                case NoiseType.Machine:
                    return _machineRadius;
                case NoiseType.Voice:
                    return _voiceRadius;
                case NoiseType.Alarm:
                    return _alarmRadius;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        public float AudibleRadius(NoiseEvent noise, int listenerFloor)
        {
            int floorDifference = Mathf.Abs(listenerFloor - noise.Floor);
            return BaseRadius(noise.Type) * Mathf.Pow(_floorAttenuation, floorDifference);
        }

        // 생성된 맵이 있으면 방·통로를 따라 잰다(SoundRoomGraph). 벽·닫힌 문 너머는 덜 들린다.
        // 맵이 없는 테스트 씬에서는 층 차이를 감쇠로만 반영하고 높이를 뺀 수평 거리로 잰다.
        public bool CanHear(NoiseEvent noise, Vector3 listenerPosition, int listenerFloor)
        {
            var graph = SoundRoomGraph.Current;
            if (graph != null)
            {
                var path = graph.Trace(
                    noise.Position,
                    listenerPosition,
                    Mathf.Abs(listenerFloor - noise.Floor),
                    _floorAttenuation
                );
                return path.EffectiveDistance <= BaseRadius(noise.Type);
            }

            Vector2 offset = new Vector2(
                listenerPosition.x - noise.Position.x,
                listenerPosition.z - noise.Position.z
            );
            float radius = AudibleRadius(noise, listenerFloor);
            return offset.sqrMagnitude <= radius * radius;
        }
    }
}
