using System;
using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물에게 맞은 횟수와 사망. 판정은 서버 쪽 플레이어 오브젝트에서 한다.
    [RequireComponent(typeof(MonsterTarget))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField]
        private PlayerHealthSettings _settings;

        private MonsterTarget _target;
        private float _lastHitTime;

        public event Action Changed;

        public int Hits { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsWounded => Hits > 0 && !IsDead;

        private void Awake()
        {
            _target = GetComponent<MonsterTarget>();
        }

        private void OnEnable()
        {
            _target.Attacked += TakeHit;
        }

        private void OnDisable()
        {
            _target.Attacked -= TakeHit;
        }

        private void Update()
        {
            if (IsWounded && Time.time - _lastHitTime >= _settings.RecoverDelay)
            {
                Hits = 0;
                Changed?.Invoke();
            }
        }

        private void TakeHit()
        {
            if (IsDead)
            {
                return;
            }

            Hits++;
            _lastHitTime = Time.time;
            if (Hits >= _settings.HitsToDie)
            {
                // 부활은 없다. 괴물은 죽은 대상을 더 노리지 않는다.
                IsDead = true;
                _target.IsAlive = false;
            }

            Changed?.Invoke();
        }
    }
}
