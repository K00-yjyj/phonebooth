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
        private float _runRadius = 16f;

        [SerializeField]
        private float _phoneRingRadius = 35f;

        [SerializeField]
        private float _phoneCallRadius = 10f;

        [SerializeField]
        private float _elevatorRadius = 40f;

        [SerializeField]
        private float _machineRadius = 15f;

        // 보통 크기(_voiceNormalDb) 목소리의 반경이다. 크기를 모르는 음성 소음도 이 값을 쓴다.
        [SerializeField]
        private float _voiceRadius = 15f;

        // 목소리 크기(dBFS, 0이 최대)에 따라 반경을 바꾼다. 사이 값은 dB에 비례해 잇고, 양 끝 밖은 끝 반경으로 고정한다.
        // 마이크 감도에 따라 같은 말투도 dB가 다르므로 매치 로그 pos.voice 분포를 보고 조정한다.
        // 기본값은 2026-11-04까지 실제 판 발화 샘플(4.6만 개)의 중앙값 -54 dB를 보통으로 잡아, 평균 반경이 이전 고정값 15 m와 같다.
        [SerializeField]
        private float _voiceQuietDb = -75f;

        [SerializeField]
        private float _voiceQuietRadius = 6f;

        [SerializeField]
        private float _voiceNormalDb = -55f;

        [SerializeField]
        private float _voiceLoudDb = -35f;

        [SerializeField]
        private float _voiceLoudRadius = 25f;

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

        public float Radius(NoiseEvent noise)
        {
            if (noise.Type != NoiseType.Voice || noise.VoiceLevelDb == null)
            {
                return BaseRadius(noise.Type);
            }

            float db = noise.VoiceLevelDb.Value;
            if (db <= _voiceNormalDb)
            {
                return Mathf.Lerp(
                    _voiceQuietRadius,
                    _voiceRadius,
                    Mathf.InverseLerp(_voiceQuietDb, _voiceNormalDb, db)
                );
            }

            return Mathf.Lerp(
                _voiceRadius,
                _voiceLoudRadius,
                Mathf.InverseLerp(_voiceNormalDb, _voiceLoudDb, db)
            );
        }

        public float AudibleRadius(NoiseEvent noise, int listenerFloor)
        {
            int floorDifference = Mathf.Abs(listenerFloor - noise.Floor);
            return Radius(noise) * Mathf.Pow(_floorAttenuation, floorDifference);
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
                return path.EffectiveDistance <= Radius(noise);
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
