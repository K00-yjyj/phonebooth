using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 노리는 플레이어 표시. 플레이어 프리팹 루트(발밑 기준)에 붙인다.
    public sealed class MonsterTarget : MonoBehaviour
    {
        private static readonly List<MonsterTarget> _active = new List<MonsterTarget>();

        public static IReadOnlyList<MonsterTarget> Active => _active;

        // 괴물에게 한 대 맞을 때마다 알린다. 맞은 횟수와 사망은 PlayerHealth가 처리한다.
        public event Action Attacked;

        public Vector3 Position => transform.position;

        // 사망 처리 쪽이 false로 바꾼다. 죽은 플레이어는 보지도 쫓지도 않는다.
        public bool IsAlive { get; set; } = true;

        public void ReceiveAttack()
        {
            Attacked?.Invoke();
        }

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
