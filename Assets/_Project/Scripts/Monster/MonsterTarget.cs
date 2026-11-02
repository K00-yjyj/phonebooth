using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 노리는 플레이어 표시. 플레이어 프리팹 루트(발밑 기준)에 붙인다.
    public sealed class MonsterTarget : MonoBehaviour
    {
        private static readonly List<MonsterTarget> _active = new List<MonsterTarget>();

        // 손전등이 비추는 방향의 기준(카메라나 손전등). 비어 있으면 플레이어 정면을 쓴다.
        [SerializeField]
        private Transform _flashlightAim;

        public static IReadOnlyList<MonsterTarget> Active => _active;

        // 괴물에게 한 대 맞을 때마다 알린다. 맞은 횟수와 사망은 PlayerHealth가 처리한다.
        public event Action Attacked;

        public Vector3 Position => transform.position;

        // 사망 처리 쪽이 false로 바꾼다. 죽은 플레이어는 보지도 쫓지도 않는다.
        public bool IsAlive { get; set; } = true;

        // 손전등 기능이 서버 쪽 플레이어 오브젝트에서 켜고 끈다.
        // 켜져 있으면 괴물이 더 멀리서 보고, 불빛이 괴물에 닿으면 시야 밖에서도 알아챈다.
        public bool IsFlashlightOn { get; set; }

        // 플레이어 조작(웅크리기 동기화)과 학습 봇이 켜고 끈다. 웅크리면 괴물이 낮은 곳을 본다.
        public bool IsCrouching { get; set; }

        public Vector3 FlashlightForward =>
            (_flashlightAim != null ? _flashlightAim : transform).forward;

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
