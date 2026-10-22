using System;
using FactoryEscape.Monster;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물에게 맞은 횟수와 사망. 판정은 서버 쪽 플레이어 오브젝트에서 하고, 값은 모든 피어에 동기화한다.
    [RequireComponent(typeof(MonsterTarget))]
    public sealed class PlayerHealth : NetworkBehaviour
    {
        [SerializeField]
        private PlayerHealthSettings _settings;

        private readonly NetworkVariable<int> _hits = new NetworkVariable<int>();
        private readonly NetworkVariable<bool> _isDead = new NetworkVariable<bool>();

        private MonsterTarget _target;

        public event Action Changed;

        public int Hits => _hits.Value;
        public int MaxHits => _settings.HitsToDie;
        public bool IsDead => _isDead.Value;
        public bool IsWounded => Hits > 0 && !IsDead;

        // 네트워크 없이 도는 샌드박스와 서버만 판정한다. 클라이언트는 동기화된 값만 읽는다.
        private static bool IsJudge
        {
            get
            {
                var network = Unity.Netcode.NetworkManager.Singleton;
                return network == null || !network.IsListening || network.IsServer;
            }
        }

        private void Awake()
        {
            _target = GetComponent<MonsterTarget>();
        }

        // 늦게 접속한 피어는 초기 동기화에서 OnValueChanged가 오지 않으므로 사망 상태를 여기서 맞춘다.
        public override void OnNetworkSpawn()
        {
            if (_isDead.Value)
            {
                _target.IsAlive = false;
            }
        }

        private void OnEnable()
        {
            _target.Attacked += TakeHit;
            _hits.OnValueChanged += OnHitsChanged;
            _isDead.OnValueChanged += OnDeadChanged;
        }

        private void OnDisable()
        {
            _target.Attacked -= TakeHit;
            _hits.OnValueChanged -= OnHitsChanged;
            _isDead.OnValueChanged -= OnDeadChanged;
        }

        // 자동 회복은 없다. 다친 상태는 사망할 때까지 남는다.
        private void TakeHit()
        {
            if (!IsJudge || IsDead)
            {
                return;
            }

            _hits.Value++;
            if (_hits.Value >= _settings.HitsToDie)
            {
                // 부활은 없다.
                _isDead.Value = true;
            }
        }

        private void OnHitsChanged(int previous, int current)
        {
            Changed?.Invoke();
        }

        // 괴물은 죽은 대상을 더 노리지 않는다. 클라이언트도 같은 값을 들고 있어야 이름표·전화부스가 맞게 동작한다.
        private void OnDeadChanged(bool previous, bool dead)
        {
            if (dead)
            {
                _target.IsAlive = false;
            }

            Changed?.Invoke();
        }
    }
}
