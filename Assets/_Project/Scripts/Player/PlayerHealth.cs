using System;
using FactoryEscape.Monster;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Player
{
    // 괴물에게 맞은 횟수와 사망. 판정은 서버 쪽 플레이어 오브젝트에서 하고, 값은 모든 피어에 동기화한다.
    [RequireComponent(typeof(MonsterTarget))]
    public sealed class PlayerHealth : NetworkBehaviour, IInteractable
    {
        private const float DragDistance = 1.375f;
        private const ulong NoDragger = ulong.MaxValue;

        [SerializeField]
        private PlayerHealthSettings _settings;

        private readonly NetworkVariable<int> _hits = new NetworkVariable<int>();
        private readonly NetworkVariable<bool> _isDead = new NetworkVariable<bool>();
        private readonly NetworkVariable<ulong> _draggerClientId = new NetworkVariable<ulong>(
            NoDragger
        );

        private MonsterTarget _target;
        private FirstPersonPlayerController _controller;
        private FirstPersonPlayerController _draggingPlayer;
        private PlayerRagdoll _ragdoll;
        private NavMeshObstacle _corpseObstacle;
        private int? _initialHits;

        public event Action Changed;
        public event Action Recovered;

        public int Hits => _hits.Value;
        public int MaxHits => _settings.HitsToDie;
        public bool IsDead => _isDead.Value;
        public bool IsWounded => Hits > 0 && !IsDead;

        // 시체를 끌고 있는 사람. 없으면 ulong.MaxValue. 매치 로그가 읽는다.
        public ulong DraggerClientId => _draggerClientId.Value;
        public InteractionInstruction Instruction => new InteractionInstruction("hudInteract");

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
            _controller = GetComponent<FirstPersonPlayerController>();
            _corpseObstacle = GetComponent<NavMeshObstacle>();
            if (_corpseObstacle == null)
            {
                _corpseObstacle = gameObject.AddComponent<NavMeshObstacle>();
            }

            _corpseObstacle.enabled = false;
            _ragdoll = GetComponent<PlayerRagdoll>();
            if (_ragdoll == null)
            {
                _ragdoll = gameObject.AddComponent<PlayerRagdoll>();
            }
        }

        // 늦게 접속한 피어는 초기 동기화에서 OnValueChanged가 오지 않으므로 사망 상태를 여기서 맞춘다.
        public override void OnNetworkSpawn()
        {
            if (IsServer && _initialHits.HasValue)
            {
                _hits.Value = _initialHits.Value;
                _initialHits = null;
            }

            _draggerClientId.OnValueChanged += OnDraggerChanged;
            if (_isDead.Value)
            {
                _target.IsAlive = false;
                _ragdoll.SetActive(true);
                BecomeCorpse();
            }

            ApplyDragState(_draggerClientId.Value);
        }

        public override void OnNetworkDespawn()
        {
            _draggerClientId.OnValueChanged -= OnDraggerChanged;
            ClearDraggingPlayer();
            _ragdoll.SetDragTarget(null);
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

        // 서버에서 스폰 직후 부른다. 게임이 시작된 뒤 들어온 사람은 시작 엘리베이터에 시체로 두고 바로 관전하게 한다.
        public void KillOnLateJoin()
        {
            if (!IsServer || IsDead)
            {
                return;
            }

            _hits.Value = _settings.HitsToDie;
            _isDead.Value = true;
        }

        // 서버 스포너가 새 플레이어를 스폰하기 전에 다음 판의 체력을 지정한다.
        // 네트워크 없는 학습 씬은 스폰이 없으므로 바로 적용한다(피격 연출은 _initialHits가 있는 동안 건너뛴다).
        internal void InitializeForNextRound(int hits)
        {
            _initialHits = Mathf.Clamp(hits, 0, _settings.HitsToDie - 1);
            var network = Unity.Netcode.NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                _hits.Value = _initialHits.Value;
                _initialHits = null;
            }
        }

        // 회복 아이템의 서버 판정에서만 호출한다. 사망한 플레이어는 되살리지 않는다.
        public bool TryRecover()
        {
            if (!IsJudge || !IsWounded)
            {
                return false;
            }

            _hits.Value = 0;
            return true;
        }

        // 자동 회복은 없다. 회복 아이템을 쓰기 전까지 다친 상태가 남는다.
        private void TakeHit()
        {
            if (!IsJudge || IsDead)
            {
                return;
            }

            _hits.Value++;
            if (_hits.Value >= _settings.HitsToDie)
            {
                _isDead.Value = true;
            }
        }

        private void OnHitsChanged(int previous, int current)
        {
            // 다음 판의 초기 체력 설정에는 피격 모션과 타격음을 재생하지 않는다.
            if (_initialHits.HasValue)
            {
                return;
            }

            if (current > previous && _settings.HitSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    _settings.HitSound,
                    transform.position + Vector3.up,
                    GameSettings.Current.EffectsVolume
                );
            }

            Changed?.Invoke();
            if (previous > 0 && current == 0 && !IsDead)
            {
                Recovered?.Invoke();
            }
        }

        // 괴물은 죽은 대상을 더 노리지 않는다. 클라이언트도 같은 값을 들고 있어야 이름표·전화부스가 맞게 동작한다.
        private void OnDeadChanged(bool previous, bool dead)
        {
            if (dead)
            {
                _target.IsAlive = false;
                _ragdoll.SetActive(true);
                BecomeCorpse();
                if (IsServer)
                {
                    _draggerClientId.Value = NoDragger;
                }
            }

            Changed?.Invoke();
        }

        // 괴물은 NavMesh로 움직여 콜라이더를 무시하므로, 시체 자리에 NavMesh 구멍을 내 통과하지 않고 돌아가게 한다.
        // 학습 봇처럼 NavMeshAgent가 있으면 먼저 끈다. 켜 둔 에이전트는 괴물이 피하려다 그 자리에서 비비게 만든다.
        private void BecomeCorpse()
        {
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

            _corpseObstacle.shape = NavMeshObstacleShape.Capsule;
            _corpseObstacle.center = center;
            _corpseObstacle.radius = radius;
            _corpseObstacle.height = height;
            _corpseObstacle.carving = true;
            _corpseObstacle.enabled = _draggerClientId.Value == NoDragger;
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            var playerHealth = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (
                !IsDead
                || player == null
                || playerHealth == null
                || playerHealth.IsDead
                || player == _controller
            )
            {
                return false;
            }

            ulong playerClientId = player.OwnerClientId;
            if (_draggerClientId.Value == playerClientId)
            {
                return true;
            }

            return _draggerClientId.Value == NoDragger
                && _ragdoll.DistanceToClosestGrabBody(player.transform.position) <= DragDistance;
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                RequestToggleDragRpc();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestToggleDragRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                !IsDead
                || !NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                || client.PlayerObject == null
            )
            {
                return;
            }

            var carrier = client.PlayerObject.GetComponent<FirstPersonPlayerController>();
            var carrierHealth = client.PlayerObject.GetComponent<PlayerHealth>();
            if (
                carrier == null
                || carrierHealth == null
                || carrierHealth.IsDead
                || carrier == _controller
            )
            {
                return;
            }

            bool isCurrentCarrier = _draggerClientId.Value == sender;
            if (isCurrentCarrier)
            {
                _draggerClientId.Value = NoDragger;
                return;
            }

            if (
                _draggerClientId.Value != NoDragger
                || IsCarryingAnotherCorpse(sender)
                || _ragdoll.DistanceToClosestGrabBody(carrier.transform.position) > DragDistance
            )
            {
                return;
            }

            _draggerClientId.Value = sender;
        }

        private bool IsCarryingAnotherCorpse(ulong clientId)
        {
            foreach (
                PlayerHealth health in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None)
            )
            {
                if (health != this && health._draggerClientId.Value == clientId)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDraggerChanged(ulong previous, ulong current)
        {
            ApplyDragState(current);
        }

        private void ApplyDragState(ulong draggerClientId)
        {
            ClearDraggingPlayer();
            if (draggerClientId == NoDragger)
            {
                _ragdoll.SetDragTarget(null);
                if (_corpseObstacle != null)
                {
                    _corpseObstacle.enabled = IsDead;
                }

                return;
            }

            var network = NetworkManager.Singleton;
            if (
                network == null
                || !network.ConnectedClients.TryGetValue(draggerClientId, out var client)
                || client.PlayerObject == null
            )
            {
                _ragdoll.SetDragTarget(null);
                return;
            }

            _draggingPlayer = client.PlayerObject.GetComponent<FirstPersonPlayerController>();
            if (_draggingPlayer == null)
            {
                _ragdoll.SetDragTarget(null);
                return;
            }

            _ragdoll.SetDragTarget(_draggingPlayer.transform);
            _draggingPlayer.SetCorpseDragging(true, _ragdoll.DraggedBodyTransform);
            if (_corpseObstacle != null)
            {
                _corpseObstacle.enabled = false;
            }
        }

        private void ClearDraggingPlayer()
        {
            if (_draggingPlayer == null)
            {
                return;
            }

            _draggingPlayer.SetCorpseDragging(false);
            _draggingPlayer = null;
        }
    }
}
