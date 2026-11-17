using System;
using FactoryEscape.Audio;
using FactoryEscape.Escape;
using FactoryEscape.Items;
using FactoryEscape.Monster;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Player
{
    // 괴물에게 맞은 횟수와 사망. 판정은 서버 쪽 플레이어 오브젝트에서 하고, 값은 모든 피어에 동기화한다.
    [RequireComponent(typeof(MonsterTarget))]
    public sealed class PlayerHealth : NetworkBehaviour, IInteractable, IElevatorCargo
    {
        private const float DragDistance = 1.375f;

        // 바라보지 않고 E를 눌렀을 때 발밑 시체로 잡는 거리(발→가장 가까운 뼈).
        // 넓으면 시체 옆에서 다른 걸 하려다 시체가 잡힌다. 바라보고 잡을 때는 DragDistance를 쓴다.
        private const float UnderfootDistance = 0.8f;
        private const ulong NoDragger = ulong.MaxValue;

        // 재세동기를 시체에 대고 E를 누르고 있어야 하는 시간과, 서버가 허용하는 거리(지연·끌기 여유 포함).
        private const float ReviveHoldSeconds = 2f;
        private const float MaxReviveDistance = 3.5f;

        [SerializeField]
        private PlayerHealthSettings _settings;

        // 맞는 소리·부활 소리를 다른 층에서 줄이기 위한 층 계산. 없으면 층과 상관없이 거리로만 줄인다.
        [SerializeField]
        private MonsterSettings _monsterSettings;

        private readonly NetworkVariable<int> _hits = new NetworkVariable<int>();
        private readonly NetworkVariable<BigEyesExecution> _execution = new();
        private readonly NetworkVariable<bool> _isDead = new NetworkVariable<bool>();
        private readonly NetworkVariable<ulong> _draggerClientId = new NetworkVariable<ulong>(
            NoDragger
        );

        // 엘리베이터가 이 시체를 옮긴 누적 거리와, 마지막으로 되살아난 순간의 그 값. 서버만 쓴다.
        // 래그돌은 피어마다 따로 계산되므로 누적 값이 늘어난 만큼 각자 뼈를 옮기고, 루트는 쓰러진 자리에 둔다.
        // 늦게 들어온 피어는 두 값의 차이만큼 한 번에 옮긴다. 값이 도착하는 순서와 관계없이 맞도록 사망 순간에도 차이를 적용한다.
        private readonly NetworkVariable<Vector3> _corpseShift = new NetworkVariable<Vector3>();
        private readonly NetworkVariable<Vector3> _corpseShiftAtRevive =
            new NetworkVariable<Vector3>();

        private MonsterTarget _target;
        private FirstPersonPlayerController _controller;
        private FirstPersonPlayerController _draggingPlayer;
        private PlayerRagdoll _ragdoll;
        private NavMeshObstacle _corpseObstacle;
        private int? _initialHits;

        private BigEyesDeathMouth _executionMouth;
        private Vector3 _executionStart;
        private Quaternion _executionRotation;
        private Vector3 _executionHeadOffset;
        private Vector3 _lastMouth;
        private Vector3 _heldHead;
        private Vector3 _heldChest;
        private Vector3 _heldLeftShoulder;
        private Vector3 _heldRightShoulder;
        private bool _executionStaged;

        internal BigEyesExecution Execution => _execution.Value;

        private bool CorpseAvailable => IsDead && !_executionStaged;

        // 내 화면에서 이 시체에 재세동기를 대고 누르고 있는 동안의 시작 시각. 누르지 않으면 null.
        private float? _reviveHeldSince;
        private FirstPersonPlayerController _reviver;
        private AudioSource _reviveAudio;
        private AudioSource _worldAudio;

        public event Action Changed;
        public event Action Recovered;

        // 서버에서 재세동기로 되살아난 순간(되살아난 사람 clientId, 살린 사람 clientId). RoundStats가 센다.
        public static event Action<ulong, ulong> RevivedBy;

        public int Hits => _hits.Value;
        public int MaxHits => _settings.HitsToDie;
        public bool IsDead => _isDead.Value;
        public bool IsWounded => Hits > 0 && !IsDead;

        // 시체를 끌고 있는 사람. 없으면 ulong.MaxValue. 매치 로그가 읽는다.
        public ulong DraggerClientId => _draggerClientId.Value;

        // 시체가 실제로 쓰러져 있는 자리. 재세동기를 떨어뜨리거나 부활 위치를 정할 때 쓴다.
        public Vector3 CorpsePosition => _ragdoll.BodyPosition;

        // 고른 칸에 재세동기를 들고 있으면 시체 E는 끌기 대신 길게 눌러 부활이다.
        public InteractionInstruction Instruction =>
            LocalDefibrillatorSlot() >= 0
                ? new InteractionInstruction("interactionRevive", InteractionInputMode.Hold)
                : new InteractionInstruction("interactionPickupCorpse");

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
                BeginCorpsePresentation();
            }

            ApplyDragState(_draggerClientId.Value);
        }

        public override void OnNetworkDespawn()
        {
            _draggerClientId.OnValueChanged -= OnDraggerChanged;
            ClearDraggingPlayer();
            _ragdoll.SetDragTarget(null);
            ClearBigEyesExecution();
        }

        private void OnEnable()
        {
            _target.Attacked += TakeHit;
            _hits.OnValueChanged += OnHitsChanged;
            _isDead.OnValueChanged += OnDeadChanged;
            _corpseShift.OnValueChanged += OnCorpseShifted;
            _execution.OnValueChanged += OnExecutionChanged;
        }

        private void OnDisable()
        {
            _target.Attacked -= TakeHit;
            _hits.OnValueChanged -= OnHitsChanged;
            _isDead.OnValueChanged -= OnDeadChanged;
            _corpseShift.OnValueChanged -= OnCorpseShifted;
            _execution.OnValueChanged -= OnExecutionChanged;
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
                PlayWorldSound(_settings.HitSound, transform.position + Vector3.up);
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
                BeginCorpsePresentation();
                if (IsServer)
                {
                    _draggerClientId.Value = NoDragger;
                    GetComponentInChildren<ItemDrop>(true)?.DropOnDeath();
                }
            }
            else if (previous)
            {
                StandUp();
            }

            Changed?.Invoke();
        }

        internal void BeginBigEyesExecution(BigEyesExecution execution)
        {
            if (IsServer && !IsDead)
            {
                _execution.Value = execution;
            }
        }

        private void OnExecutionChanged(BigEyesExecution previous, BigEyesExecution execution)
        {
            // Death and the execution can arrive in either order on an observing peer.
            if (IsDead && execution.Started > 0d && !_executionStaged)
            {
                TryStageExecution(execution);
            }
        }

        private bool TryStageExecution(BigEyesExecution execution)
        {
            if (!IsSpawned || execution.Started <= 0d || !_ragdoll.Stage())
            {
                return false;
            }

            var visual = _ragdoll.VisualRoot;
            _executionStart = execution.VictimStart + (visual.position - transform.position);
            _executionRotation = visual.rotation;
            _executionHeadOffset =
                Quaternion.Inverse(visual.rotation)
                * (_ragdoll.VisualHead.position - visual.position);
            _lastMouth = _executionStart + Vector3.up * 1.5f;
            _executionStaged = true;
            _corpseObstacle.enabled = false;
            // Barrel occupancy and death can reach spectators in either order.
            if (execution.FromHideout && _controller != null && !_controller.HasInputAuthority)
            {
                _controller.SetCharacterVisible(true);
            }

            if (NetworkManager.ServerTime.Time - execution.Started >= execution.ReleaseTime)
            {
                PoseExecutionBody(execution, execution.ReleaseTime);
            }

            return true;
        }

        private void BeginCorpsePresentation()
        {
            if (_executionStaged || TryStageExecution(_execution.Value))
            {
                return;
            }

            _ragdoll.SetActive(true);
            BecomeCorpse();
            _ragdoll.Shift(_corpseShift.Value - _corpseShiftAtRevive.Value);
        }

        private void LateUpdate()
        {
            if (!_executionStaged && _executionMouth == null)
            {
                return;
            }

            BigEyesExecution execution = _execution.Value;
            float elapsed = Mathf.Max(
                0f,
                (float)(NetworkManager.ServerTime.Time - execution.Started)
            );
            if (elapsed >= execution.EndTime)
            {
                ClearBigEyesExecution();
                return;
            }

            if (
                _executionMouth == null
                && execution.Monster.TryGet(out var monster, NetworkManager)
            )
            {
                monster.TryGetComponent(out _executionMouth);
            }

            if (execution.FromHideout && _executionStaged)
            {
                PoseExecutionBody(execution, elapsed);
                return;
            }

            if (_executionMouth != null)
            {
                if (execution.FromHideout)
                {
                    PoseExecutionAttacker(execution, elapsed);
                }
                else
                {
                    _lastMouth = _executionMouth.PoseWorldExecution(elapsed, execution);
                }
            }

            if (_executionStaged)
            {
                PoseExecutionBody(execution, elapsed);
            }
        }

        private void PoseExecutionBody(BigEyesExecution execution, float elapsed)
        {
            float knees = BigEyesExecution.Ease(
                execution.BiteTime(elapsed),
                BigEyesExecution.BiteContact - .06f,
                BigEyesExecution.Release
            );
            if (execution.FromHideout)
            {
                PosePulledVictim(execution, elapsed, knees);
            }
            else
            {
                float grab = BigEyesExecution.Ease(
                    elapsed,
                    BigEyesExecution.Swallow,
                    BigEyesExecution.BiteContact
                );
                Vector3 right = Vector3.Cross(Vector3.up, -execution.Facing);
                Quaternion rotation =
                    Quaternion.AngleAxis(17f * grab + 9f * knees, right) * _executionRotation;
                Vector3 neck = _lastMouth + execution.Facing * .075f - Vector3.up * .055f;
                Vector3 offset = neck - rotation * _executionHeadOffset - _executionStart;
                offset.y = 0f;
                Vector3 position =
                    _executionStart
                    + Vector3.ClampMagnitude(offset, .38f) * grab
                    - Vector3.up * (.13f * knees);
                _ragdoll.PoseStage(position, rotation, knees, 0f, null);
            }
            if (elapsed >= execution.ReleaseTime)
            {
                ReleaseExecutionBody();
            }
        }

        private void PosePulledVictim(BigEyesExecution execution, float elapsed, float knees)
        {
            float pull = BigEyesExecution.Ease(
                elapsed,
                BigEyesExecution.GrabContact,
                BigEyesExecution.PullEnd
            );
            Vector3 feet = Vector3.Lerp(execution.VictimStart, execution.BitePosition, pull);
            float hang = Mathf.Sin(pull * Mathf.PI);
            float pitch = 26f * hang;
            float roll = 8f * hang;
            float bend = .36f * hang;
            float step = 0f;
            float chestHeight = 0f;
            float chestWeight = 0f;
            Quaternion towardAttacker = Quaternion.LookRotation(-execution.Facing);
            Quaternion facing = Quaternion.Slerp(
                _executionRotation,
                towardAttacker,
                BigEyesExecution.Ease(pull, .1f, .92f)
            );
            if (execution.FromBarrel)
            {
                execution.BarrelPull(elapsed, out float lift, out float cross, out float lower);
                Vector3 beyondRim = Vector3.MoveTowards(
                    execution.BarrelRim,
                    execution.BitePosition,
                    .25f
                );
                feet = Vector3.Lerp(execution.VictimStart, beyondRim, cross);
                feet = Vector3.Lerp(feet, execution.BitePosition, lower);
                feet.y = execution.BitePosition.y;
                chestHeight = execution.BarrelRim.y + Mathf.Lerp(-.33f, .28f, lift);
                chestWeight = 1f - lower;
                float folded = BigEyesExecution.Ease(
                    elapsed,
                    BigEyesExecution.BarrelLiftStart,
                    BigEyesExecution.BarrelLiftTop + .14f
                );
                float settle = BigEyesExecution.Ease(
                    elapsed,
                    BigEyesExecution.BarrelCrossEnd,
                    BigEyesExecution.BarrelPullEnd + .10f
                );
                pitch = 15f + 36f * folded - 43f * settle;
                roll = 6f * folded * (1f - lower);
                bend = .42f + .46f * folded - .53f * settle;
                step = 13f * Mathf.Sin(cross * Mathf.PI) * (1f - lower);
                facing = towardAttacker;
            }

            float biteTime = execution.BiteTime(elapsed);
            float bite = BigEyesExecution.Ease(
                biteTime,
                BigEyesExecution.BiteLunge,
                BigEyesExecution.BiteContact
            );
            float recoil = BigEyesExecution.Ease(
                biteTime,
                BigEyesExecution.BiteContact + .04f,
                BigEyesExecution.BiteContact + .22f
            );
            feet -= execution.Facing * (.10f * bite - .05f * recoil);
            feet += Vector3.up * .09f;
            Vector3 right = Vector3.Cross(Vector3.up, -execution.Facing);
            Quaternion rotation =
                Quaternion.AngleAxis(pitch + 11f * bite + 12f * knees, right)
                * facing
                * Quaternion.Euler(0f, 0f, roll);
            _ragdoll.PoseStage(
                feet,
                rotation,
                Mathf.Max(bend, knees),
                step,
                feet,
                chestHeight,
                chestWeight
            );
            _heldHead = _ragdoll.VisualHead.position;
            _heldChest = _ragdoll.VisualChest.position;
            if (execution.FromBarrel)
            {
                _heldLeftShoulder = _ragdoll.VisualLeftShoulder.position;
                _heldRightShoulder = _ragdoll.VisualRightShoulder.position;
            }

            if (_executionMouth != null)
            {
                PoseExecutionAttacker(execution, elapsed);
            }
        }

        private void PoseExecutionAttacker(BigEyesExecution execution, float elapsed)
        {
            _executionMouth.PoseHideoutExecution(
                elapsed,
                execution,
                _heldHead,
                _heldChest,
                _heldLeftShoulder,
                _heldRightShoulder
            );
        }

        private void ReleaseExecutionBody()
        {
            _ragdoll.FinishStage();
            _executionStaged = false;
            BecomeCorpse();
            _ragdoll.Shift(_corpseShift.Value - _corpseShiftAtRevive.Value);
        }

        private void ClearBigEyesExecution()
        {
            if (_executionStaged)
            {
                PoseExecutionBody(_execution.Value, _execution.Value.ReleaseTime);
            }

            if (_executionMouth != null)
            {
                _executionMouth.ClearWorldExecution();
                _executionMouth = null;
            }
        }

        // 재세동기 부활은 모든 피어에서 시체를 되돌린다. 루트 위치는 소유자 쪽 시체 자리로 옮기고
        // (OwnerNetworkTransform이 그 위치를 다른 피어에 보낸다), 다른 피어는 동기화된 위치를 따라간다.
        private void StandUp()
        {
            ClearBigEyesExecution();
            if (_settings.ReviveSound != null)
            {
                PlayWorldSound(_settings.ReviveSound, CorpsePosition + Vector3.up);
            }

            Vector3? standAt = null;
            if (!IsSpawned || IsOwner)
            {
                Vector3 body = CorpsePosition;
                standAt = NavMesh.SamplePosition(body, out var hit, 2f, NavMesh.AllAreas)
                    ? hit.position
                    : body;
            }

            StopReviving(stopSound: false);
            _corpseObstacle.enabled = false;
            _ragdoll.Restore(standAt);
            if (TryGetComponent(out NavMeshAgent agent))
            {
                agent.enabled = true;
            }

            _target.IsAlive = true;
        }

        // 서버에서만 부른다. 체력 1칸(한 대 맞으면 사망)으로 되살린다.
        private void Revive()
        {
            if (!IsJudge || !IsDead)
            {
                return;
            }

            _draggerClientId.Value = NoDragger;
            _hits.Value = _settings.HitsToDie - 1;
            _isDead.Value = false;
            if (IsSpawned)
            {
                _execution.Value = default;
            }
            _corpseShiftAtRevive.Value = _corpseShift.Value;
        }

        public Vector3 Position => CorpsePosition;

        // 산 사람은 소유자가 직접 옮기므로 시체일 때만 받는다.
        public void MoveBy(Vector3 offset)
        {
            if (IsServer && IsDead)
            {
                _corpseShift.Value += offset;
            }
        }

        private void OnCorpseShifted(Vector3 previous, Vector3 current)
        {
            if (IsDead)
            {
                _ragdoll.Shift(current - previous);
            }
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
            Vector3 corpseOffset = CorpsePosition - transform.position;
            _corpseObstacle.center += transform.InverseTransformVector(
                new Vector3(corpseOffset.x, 0f, corpseOffset.z)
            );
            _corpseObstacle.enabled = _draggerClientId.Value == NoDragger;
        }

        public bool IsUnderfoot(FirstPersonPlayerController player) =>
            CorpseAvailable
            && _ragdoll.DistanceToClosestGrabBody(player.transform.position) <= UnderfootDistance;

        public bool CanInteract(FirstPersonPlayerController player)
        {
            var playerHealth = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (
                !CorpseAvailable
                || player == null
                || playerHealth == null
                || playerHealth.IsDead
                || player == _controller
            )
            {
                return false;
            }

            if (LocalDefibrillatorSlot() >= 0)
            {
                return _ragdoll.DistanceToClosestGrabBody(player.transform.position)
                    <= DragDistance;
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
            if (!CanInteract(player))
            {
                return;
            }

            if (LocalDefibrillatorSlot() >= 0)
            {
                _reviveHeldSince = Time.time;
                _reviver = player;
                PlayDefibrillatorSound();
                return;
            }

            RequestToggleDragRpc();
        }

        // AudioSource.PlayClipAtPoint는 Unity 기본(로그 감쇠, 500 m)이라 층 너머·맵 끝까지 들린다.
        // 다른 플레이어 소리(PlayerSfx)처럼 18 m 선형 감쇠로 내고, 다른 층이면 OtherFloorMuffle로 줄이고 먹먹하게 한다.
        private void PlayWorldSound(AudioClip clip, Vector3 position)
        {
            if (_worldAudio == null)
            {
                _worldAudio = new GameObject("PlayerHealthAudio").AddComponent<AudioSource>();
                _worldAudio.transform.SetParent(transform, false);
                _worldAudio.playOnAwake = false;
                _worldAudio.spatialBlend = 1f;
                _worldAudio.spatialize = true;
                _worldAudio.rolloffMode = AudioRolloffMode.Linear;
                _worldAudio.minDistance = 1f;
                _worldAudio.maxDistance = 18f;
                _worldAudio.gameObject.AddComponent<OtherFloorMuffle>().Setup(_monsterSettings);
            }

            _worldAudio.transform.position = position;
            _worldAudio.PlayOneShot(clip, GameSettings.Current.EffectsVolume);
        }

        // 누르는 사람 화면에서만 시체 자리에서 재생한다. 중간에 손을 떼면 멈춘다.
        private void PlayDefibrillatorSound()
        {
            if (_settings.DefibrillatorUseSound == null)
            {
                return;
            }

            if (_reviveAudio == null)
            {
                _reviveAudio = new GameObject("DefibrillatorAudio").AddComponent<AudioSource>();
                _reviveAudio.transform.SetParent(transform, false);
                _reviveAudio.playOnAwake = false;
                _reviveAudio.spatialBlend = 1f;
                _reviveAudio.rolloffMode = AudioRolloffMode.Linear;
                _reviveAudio.minDistance = 1.5f;
                _reviveAudio.maxDistance = 12f;
            }

            _reviveAudio.transform.position = CorpsePosition;
            _reviveAudio.clip = _settings.DefibrillatorUseSound;
            _reviveAudio.volume = GameSettings.Current.EffectsVolume;
            _reviveAudio.Play();
        }

        private void StopReviving(bool stopSound = true)
        {
            _reviveHeldSince = null;
            _reviver = null;
            if (stopSound && _reviveAudio != null)
            {
                _reviveAudio.Stop();
            }
        }

        // 내 화면에서만 길게 누르기를 잰다. 다 누르면 서버에 부활을 요청하고, 판정·재세동기 소비는 서버가 한다.
        private void Update()
        {
            if (!_reviveHeldSince.HasValue)
            {
                return;
            }

            if (
                _reviver == null
                || FirstPersonPlayerController.InputBlocked
                || !Instruction.IsHeld
                || !CanInteract(_reviver)
            )
            {
                StopReviving();
                return;
            }

            if (Time.time - _reviveHeldSince.Value < ReviveHoldSeconds)
            {
                return;
            }

            int slot = LocalDefibrillatorSlot();
            // 다 누른 뒤에는 소리를 끊지 않고 부활 소리로 이어지게 둔다.
            StopReviving(stopSound: false);
            ReviveRpc(slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReviveRpc(int slot, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var inventories = Inventories.Instance;
            if (
                !CorpseAvailable
                || inventories == null
                || !NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                || client.PlayerObject == null
                || client.PlayerObject == NetworkObject
                || !client.PlayerObject.TryGetComponent<PlayerHealth>(out var reviver)
                || reviver.IsDead
                || _ragdoll.DistanceToClosestGrabBody(client.PlayerObject.transform.position)
                    > MaxReviveDistance
                || !inventories.TryGetSlot(sender, slot, out var kind)
                || kind != ItemKind.Defibrillator
                || !inventories.TryTake(sender, slot, out _)
            )
            {
                return;
            }

            Revive();
            RevivedBy?.Invoke(OwnerClientId, sender);
        }

        // 내가 고른 칸이 재세동기면 그 칸 번호, 아니면 -1.
        private static int LocalDefibrillatorSlot()
        {
            var network = Unity.Netcode.NetworkManager.Singleton;
            var inventories = Inventories.Instance;
            int slot = HotbarView.SelectedSlot;
            return
                network != null
                && network.IsListening
                && inventories != null
                && inventories.IsSpawned
                && inventories.TryGetSlot(network.LocalClientId, slot, out var kind)
                && kind == ItemKind.Defibrillator
                ? slot
                : -1;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestToggleDragRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                !CorpseAvailable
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
                    _corpseObstacle.enabled = CorpseAvailable;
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
