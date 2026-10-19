using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 노리는 플레이어 표시. 플레이어 프리팹 루트(발밑 기준)에 붙인다.
    public sealed class MonsterTarget : MonoBehaviour
    {
        private static readonly List<MonsterTarget> _active = new List<MonsterTarget>();

        public static IReadOnlyList<MonsterTarget> Active => _active;

        public Vector3 Position => transform.position;

        // 사망 처리 쪽이 false로 바꾼다. 죽은 플레이어는 보지도 쫓지도 않는다.
        public bool IsAlive { get; set; } = true;

        private void OnEnable()
        {
            _active.Add(this);
        }

        private void OnDisable()
        {
            _active.Remove(this);
        }
    }
}
