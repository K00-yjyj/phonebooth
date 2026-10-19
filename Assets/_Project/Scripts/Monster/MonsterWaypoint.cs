using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 순찰할 방 하나. 맵 생성이 방마다 하나씩 놓는다.
    public sealed class MonsterWaypoint : MonoBehaviour
    {
        private static readonly List<MonsterWaypoint> _active = new List<MonsterWaypoint>();

        public static IReadOnlyList<MonsterWaypoint> Active => _active;

        public Vector3 Position => transform.position;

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
