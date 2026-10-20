using UnityEngine;

namespace FactoryEscape.Audio
{
    // 반경은 듣는 쪽이 NoiseSettings로 판정한다. 소리를 내는 쪽은 수치를 몰라도 된다.
    public readonly struct NoiseEvent
    {
        public NoiseEvent(NoiseType type, Vector3 position, int floor)
        {
            Type = type;
            Position = position;
            Floor = floor;
        }

        public NoiseType Type { get; }
        public Vector3 Position { get; }
        public int Floor { get; }
    }
}
