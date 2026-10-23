using System;
using FactoryEscape.Monster;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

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
                BecomeCorpse();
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
                BecomeCorpse();
            }

            Changed?.Invoke();
        }

        // 괴물은 NavMesh로 움직여 콜라이더를 무시하므로, 시체 자리에 NavMesh 구멍을 내 통과하지 않고 돌아가게 한다.
        // 학습 봇처럼 NavMeshAgent가 있으면 먼저 끈다. 켜 둔 에이전트는 괴물이 피하려다 그 자리에서 비비게 만든다.
        private void BecomeCorpse()
        {
            if (TryGetComponent(out NavMeshObstacle _))
            {
                return;
            }

            float radius = 0.35f;
            float height = 1.8f;
            Vector3 center = Vector3.up * (height * 0.5f);
            if (TryGetComponent(out NavMeshAgent agent))
            {
                radius = agent.radius;
                height = agent.height;
                center = Vector3.up * (height * 0.5f);
                agent.enabled = false;
            }
            else if (TryGetComponent(out CharacterController body))
            {
                radius = body.radius;
                height = body.height;
                center = body.center;
            }

            NavMeshObstacle obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = center;
            obstacle.radius = radius;
            obstacle.height = height;
            obstacle.carving = true;
        }
    }
}
