using System;
using System.Collections.Generic;
using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Hiding
{
    // 플레이어가 들어가 숨는 곳(캐비닛·드럼통). 괴물은 종류를 가리지 않고 이 목록으로 숨은 사람을 찾고 연다.
    public interface IHidingSpot
    {
        // 괴물이 앞에 서서 노려보는 기준. 앞(+Z)이 괴물이 서는 쪽이다.
        Transform Root { get; }

        // 닫혀 있지 않으면(문이 열렸거나 비었으면) 괴물이 평소처럼 공격한다.
        bool IsOpen { get; }

        bool IsInside(Vector3 position);

        // 괴물이 여는 동작 중에 서버에서 부른다.
        void OpenByMonster();
    }

    public static class HidingSpots
    {
        private static readonly List<IHidingSpot> _all = new List<IHidingSpot>();

        public static IReadOnlyList<IHidingSpot> All => _all;

        public static void Register(IHidingSpot spot)
        {
            if (!_all.Contains(spot))
            {
                _all.Add(spot);
            }
        }

        public static void Unregister(IHidingSpot spot)
        {
            _all.Remove(spot);
        }

        // 서버가 유효한 은신 조작을 처리할 때 호출한다. 플레이어가 통 안으로 옮겨지기 전 위치를 쓴다.
        internal static event Action<MonsterTarget, IHidingSpot> HidingStarted;

        internal static void ReportHidingStarted(MonsterTarget target, IHidingSpot spot)
        {
            if (target.IsAlive)
            {
                HidingStarted?.Invoke(target, spot);
            }
        }

        public static IHidingSpot Holding(Vector3 position)
        {
            foreach (IHidingSpot spot in _all)
            {
                if (spot.IsInside(position))
                {
                    return spot;
                }
            }

            return null;
        }

        public static IHidingSpot Holding(MonsterTarget target)
        {
            foreach (IHidingSpot spot in _all)
            {
                if (
                    spot is HidingBarrel barrel
                        ? barrel.Holds(target)
                        : spot.IsInside(target.Position)
                )
                {
                    return spot;
                }
            }

            return null;
        }
    }
}
