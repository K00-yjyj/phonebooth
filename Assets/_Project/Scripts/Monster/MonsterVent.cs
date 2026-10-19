using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 층을 옮길 때 드나드는 환풍구. 환풍구 앞 걸을 수 있는 바닥 위치에 놓는다.
    public sealed class MonsterVent : MonoBehaviour
    {
        private static readonly List<MonsterVent> _active = new List<MonsterVent>();

        public static IReadOnlyList<MonsterVent> Active => _active;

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
