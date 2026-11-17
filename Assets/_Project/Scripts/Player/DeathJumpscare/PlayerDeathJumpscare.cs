using System;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물에게 맞아 죽은 플레이어 본인 화면에만 그 괴물의 점프스케어를 보여 준다. 플레이어 프리팹 루트에 붙인다.
    // 서버: 같은 프레임의 괴물 공격과 사망 확정이 겹칠 때만 죽인 괴물을 찾아 그 플레이어 소유 피어에게만 알린다.
    //       늦은 참가·재접속으로 죽은 상태가 된 경우는 공격이 없으므로 보이지 않는다. 괴물 AI·판정·데미지는 읽기만 한다.
    // 본인: 알림과 사망 동기화가 어느 순서로 와도 둘 다 갖춰지면 재생하고, 부활하거나 사라지면 바로 걷는다.
    // 외부 관전자(S15P31E107-622): 같은 알림을 받아, 이 플레이어를 1인칭으로 보고 있을 때만 관전 화면에서 그대로 재생한다.
    [RequireComponent(
        typeof(PlayerHealth),
        typeof(MonsterTarget),
        typeof(FirstPersonPlayerController)
    )]
    public sealed class PlayerDeathJumpscare : NetworkBehaviour
    {
        // 서버가 보낸 괴물 위치와 이 피어의 괴물 위치는 네트워크 지연만큼 다를 수 있다.
        private const float KillerSearchRadius = 4f;

        // 0번이 기본(작업자 괴물). 모든 피어가 같은 프리팹 값을 쓰므로 순번으로 알린다.
        [SerializeField]
        private MonsterJumpscareProfile[] _profiles = Array.Empty<MonsterJumpscareProfile>();

        // 사망 동기화와 알림 중 먼저 온 쪽이 다른 쪽을 기다리는 최대 시간.
        [SerializeField, Min(0f)]
        private float _signalWaitSeconds = 1f;

        private PlayerHealth _health;
        private MonsterTarget _target;
        private FirstPersonPlayerController _player;
        private DeathJumpscarePresenter _presenter;

        private int _attackedFrame = -10;
        private MonsterBrain _attacker;
        private bool _wasDead;
        private bool _deathToReport;
        private int _deathFrame;

        private int _pendingProfile = -1;
        private ulong _pendingKillerId;
        private Vector3 _pendingKillerPosition;
        private float _pendingAt;
        private BigEyesExecution _pendingExecution;

        // 살아 있을 때 마지막으로 본 카메라 자리·방향. 사망 시점(쓰러짐·관전 전환)과 상관없이 공격받던 화면에서 이어 간다.
        private Vector3 _aliveEye;
        private Quaternion _aliveLook;
        private bool _hasAliveView;

        public bool IsPlaying => _presenter != null && _presenter.IsPlaying;

        // 관전자 화면이 사망을 본 뒤 알림을 기다려 주는 최대 시간. 알림이 늦게 와도 시점을 먼저 옮기지 않게 한다.
        public float SignalWaitSeconds => _signalWaitSeconds;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _target = GetComponent<MonsterTarget>();
            _player = GetComponent<FirstPersonPlayerController>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _wasDead = _health.IsDead;
                _target.Attacked += OnAttacked;
                _health.Changed += OnHealthChanged;
            }
        }

        public override void OnNetworkDespawn()
        {
            _target.Attacked -= OnAttacked;
            _health.Changed -= OnHealthChanged;
            StopPresenter();
        }

        // PlayerHealth도 같은 이벤트로 맞은 횟수를 올리므로 어느 쪽이 먼저 불려도 되게 프레임만 남긴다.
        private void OnAttacked()
        {
            _attackedFrame = Time.frameCount;
            _attacker = FindAttacker();
        }

        private MonsterBrain FindAttacker()
        {
            foreach (var brain in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                if (brain.Chased == _target)
                {
                    return brain;
                }
            }

            return null;
        }

        private void OnHealthChanged()
        {
            bool dead = _health.IsDead;
            if (dead && !_wasDead)
            {
                _deathToReport = true;
                _deathFrame = Time.frameCount;
            }

            _wasDead = dead;
        }

        private void LateUpdate()
        {
            if (IsServer && _deathToReport)
            {
                _deathToReport = false;
                if (
                    _attacker != null
                    && Mathf.Abs(_attackedFrame - _deathFrame) <= 1
                    && _attacker.TryGetComponent(out NetworkObject killer)
                )
                {
                    BigEyesExecution execution = _health.Execution;
                    if (
                        execution.Started > 0d
                        && execution.Monster.TryGet(out var executionMonster, NetworkManager)
                    )
                    {
                        killer = executionMonster;
                    }

                    int profileIndex = ProfileIndexOf(killer.GetComponent<MonsterBrain>());
                    ShowJumpscareRpc(
                        profileIndex,
                        killer.NetworkObjectId,
                        killer.transform.position,
                        execution
                    );
                    SendToSpectator(profileIndex, killer, execution);
                }
            }

            if (!IsOwner)
            {
                UpdateSpectatorJumpscare();
                return;
            }

            var playerCamera = _player.PlayerCamera;
            if (!_health.IsDead && playerCamera != null)
            {
                _aliveEye = playerCamera.transform.position;
                _aliveLook = playerCamera.transform.rotation;
                _hasAliveView = true;
            }

            if (_presenter != null)
            {
                if (!_health.IsDead)
                {
                    StopPresenter();
                }

                return;
            }

            if (_pendingProfile < 0)
            {
                return;
            }

            if (Time.unscaledTime - _pendingAt > _signalWaitSeconds)
            {
                _pendingProfile = -1;
                return;
            }

            if (_health.IsDead)
            {
                StartOwnerPresenter();
            }
        }

        // 관전 대상이 아닐 때 받은 알림은 버린다. 다른 작업자·사망자 관전 화면에는 알림 자체를 보내지 않는다.
        private void UpdateSpectatorJumpscare()
        {
            if (_presenter != null)
            {
                if (!_health.IsDead)
                {
                    StopPresenter();
                }

                return;
            }

            if (_pendingProfile < 0)
            {
                return;
            }

            if (Time.unscaledTime - _pendingAt > _signalWaitSeconds)
            {
                _pendingProfile = -1;
                return;
            }

            if (!_health.IsDead)
            {
                return;
            }

            var observer = SpectatorObserver.Current;
            if (observer == null || !observer.WatchesFirstPerson(_player))
            {
                _pendingProfile = -1;
                return;
            }

            // 관전 카메라는 사망 뒤 점프스케어가 끝날 때까지 마지막 1인칭 화면에 멈춰 있다.
            var camera = observer.Camera;
            StartPresenter(camera, camera.transform.position, camera.transform.rotation);
        }

        private void SendToSpectator(
            int profileIndex,
            NetworkObject killer,
            BigEyesExecution execution
        )
        {
            ulong spectator = SpectatorSlot.ClientId;
            if (
                spectator == SpectatorSlot.None
                || spectator == OwnerClientId
                || !NetworkManager.ConnectedClients.ContainsKey(spectator)
            )
            {
                return;
            }

            ShowSpectatorJumpscareRpc(
                profileIndex,
                killer.NetworkObjectId,
                killer.transform.position,
                execution,
                RpcTarget.Single(spectator, RpcTargetUse.Temp)
            );
        }

        private int ProfileIndexOf(MonsterBrain killer)
        {
            if (killer.TryGetComponent(out MonsterJumpscareSource source))
            {
                int index = Array.IndexOf(_profiles, source.Profile);
                if (index >= 0)
                {
                    return index;
                }
            }

            return 0;
        }

        [Rpc(SendTo.Owner)]
        private void ShowJumpscareRpc(
            int profileIndex,
            ulong killerId,
            Vector3 killerPosition,
            BigEyesExecution execution
        )
        {
            RememberSignal(profileIndex, killerId, killerPosition, execution);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ShowSpectatorJumpscareRpc(
            int profileIndex,
            ulong killerId,
            Vector3 killerPosition,
            BigEyesExecution execution,
            RpcParams rpcParams
        )
        {
            RememberSignal(profileIndex, killerId, killerPosition, execution);
        }

        private void RememberSignal(
            int profileIndex,
            ulong killerId,
            Vector3 killerPosition,
            BigEyesExecution execution
        )
        {
            _pendingProfile = profileIndex;
            _pendingKillerId = killerId;
            _pendingKillerPosition = killerPosition;
            _pendingAt = Time.unscaledTime;
            _pendingExecution = execution;
        }

        private void StartOwnerPresenter()
        {
            // 마지막으로 보던 화면에서 시작한다. 죽인 괴물 쪽으로 도는 것은 연출이 맡는다.
            var camera = _player.PlayerCamera;
            var eye = transform.position + Vector3.up * 1.6f;
            var look = transform.rotation;
            if (_hasAliveView)
            {
                eye = _aliveEye;
                look = _aliveLook;
            }
            else if (camera != null)
            {
                eye = camera.transform.position;
                look = camera.transform.rotation;
            }

            StartPresenter(camera, eye, look);
        }

        private void StartPresenter(Camera camera, Vector3 eye, Quaternion look)
        {
            int index = _pendingProfile;
            _pendingProfile = -1;
            if (index < 0 || index >= _profiles.Length || _profiles[index] == null)
            {
                return;
            }

            float elapsed =
                _pendingExecution.Started > 0d
                    ? Mathf.Clamp(
                        (float)(NetworkManager.ServerTime.Time - _pendingExecution.Started),
                        0f,
                        .45f
                    )
                    : 0f;
            _presenter = DeathJumpscarePresenter.Play(
                _profiles[index],
                camera,
                eye,
                look,
                FindKiller(),
                elapsed,
                _pendingExecution
            );
        }

        // 이 피어에 있는 죽인 괴물의 복제(NetworkObject). 화면에 보이던 그 괴물의 자리·자세에서 점프스케어가 이어진다.
        private Transform FindKiller()
        {
            if (
                NetworkManager != null
                && NetworkManager.SpawnManager != null
                && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(
                    _pendingKillerId,
                    out var killer
                )
                && killer != null
            )
            {
                return killer.transform;
            }

            return NearestMonster(_pendingKillerPosition);
        }

        // 서버가 보낸 위치에서 가장 가까운 이 피어의 실제 괴물. 아이디로 못 찾을 때만 쓴다.
        private static Transform NearestMonster(Vector3 position)
        {
            Transform nearest = null;
            float best = KillerSearchRadius * KillerSearchRadius;
            foreach (var monster in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                float distance = (monster.transform.position - position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = monster.transform;
                }
            }

            return nearest;
        }

        private void StopPresenter()
        {
            if (_presenter != null)
            {
                Destroy(_presenter.gameObject);
            }

            _presenter = null;
        }
    }
}
