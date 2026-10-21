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

        // 괴물이 이 방에서 최근에 들은 소리의 양. 괴물이 한 마리라 방에 바로 둔다. 올리고 식히는 건 MonsterBrain이 한다.
        public float Interest { get; set; }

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
