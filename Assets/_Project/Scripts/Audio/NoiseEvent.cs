using UnityEngine;

namespace FactoryEscape.Audio
{
    // 반경은 듣는 쪽이 NoiseSettings로 판정한다. 소리를 내는 쪽은 수치를 몰라도 된다.
    public readonly struct NoiseEvent
    {
        public NoiseEvent(NoiseType type, Vector3 position, int floor, float? voiceLevelDb = null)
        {
            Type = type;
            Position = position;
            Floor = floor;
            VoiceLevelDb = voiceLevelDb;
        }

        public NoiseType Type { get; }
        public Vector3 Position { get; }
        public int Floor { get; }

        // 플레이어 목소리 크기(dBFS). 없으면(괴물 흉내 등) 보통 크기 반경을 쓴다.
        public float? VoiceLevelDb { get; }
    }
}
