using FactoryEscape.Audio;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 밸브·압력 조절(정보 교환형). 다른 층의 정보 단말기(ValveTerminal)에 목표 압력이 뜨고 주기적으로 바뀐다.
    // 밸브 쪽에서는 바퀴(E 누르고 있기)로 압력을 올리고 배출 레버로 내린 뒤 확정 버튼을 누른다.
    // 목표와 허용 오차 안이면 완료, 아니면 경보 소음과 잠깐 조작 불가. 밸브 쪽은 목표를 모르고, 바뀔 때 딸깍·램프만 준다.
    public sealed class ValveMission : Mission
    {
        public enum Action
        {
            Raise,
            Lower,
            Confirm,
        }

        private const float UseDistance = 3f;
        private const float UseHeight = 2f;
        private const float ChangeBlinkSeconds = 1.2f;

        private static readonly Color _idleColor = new Color(0.25f, 0.2f, 0.1f);
        private static readonly Color _changedColor = new Color(1f, 0.75f, 0.2f);
        private static readonly Color _lockedColor = new Color(1f, 0.1f, 0.05f);
        private static readonly Color _doneColor = new Color(0.1f, 1f, 0.2f);

        // 압력 범위와 목표가 나오는 범위. 새 목표는 이전 목표와 최소 간격만큼 떨어진다.
        [SerializeField]
        private float _maxPressure = 100f;

        [SerializeField]
        private Vector2Int _targetRange = new Vector2Int(20, 90);

        [SerializeField, Min(1)]
        private int _minTargetJump = 15;

        // 바퀴·레버를 누르고 있을 때 초당 바뀌는 압력과 확정 때 허용 오차.
        [SerializeField, Min(0.1f)]
        private float _adjustPerSecond = 12f;

        [SerializeField, Min(0f)]
        private float _tolerance = 3f;

        [SerializeField]
        private NetworkObject _terminalPrefab;

        [SerializeField]
        private TMP_Text _pressureText;

        [SerializeField]
        private Transform _wheel;

        [SerializeField]
        private Renderer _lamp;

        [SerializeField]
        private AudioSource _speaker;

        private readonly NetworkVariable<float> _pressure = new NetworkVariable<float>();
        private readonly NetworkVariable<int> _target = new NetworkVariable<int>();

        // 다음에 목표가 바뀌는 서버 시각과 이번 주기 길이. 단말기의 남은 시간 막대가 읽는다.
        private readonly NetworkVariable<double> _nextChange = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _period = new NetworkVariable<float>();
        private readonly NetworkVariable<double> _lockedUntil = new NetworkVariable<double>();
        private readonly NetworkVariable<ulong> _worker = new NetworkVariable<ulong>(NoClient);
        private readonly NetworkVariable<sbyte> _direction = new NetworkVariable<sbyte>();

        private MaterialPropertyBlock _lampBlock;
        private float _changedAt = float.NegativeInfinity;
        private float _nextNoise;
        private Vector3 _terminalPosition;

        public int Target => _target.Value;
        public float Pressure => _pressure.Value;
        public double NextChange => _nextChange.Value;
        public float Period => _period.Value;
        public bool IsLocked => ServerNow < _lockedUntil.Value;

        public override int ExtraSpotCount => 1;

        private double ServerNow => NetworkManager.ServerTime.Time;

        // 정보 단말기는 다른 층에만 둔다.
        public override bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
        {
            var director = MissionDirector.Instance;
            return director.FloorOf(main) != director.FloorOf(candidate);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _lampBlock = new MaterialPropertyBlock();
            _target.OnValueChanged += OnTargetChanged;
            if (!IsServer)
            {
                return;
            }

            _pressure.Value = Random.Range(0f, _maxPressure);
            if (_terminalPrefab == null || ExtraSpots.Count == 0)
            {
                // 목표를 볼 단말기가 없으면 풀 수 없으므로 탈출을 막지 않게 바로 완료로 친다.
                Debug.LogError(
                    $"[ValveMission] {name}: 정보 단말기 프리팹 또는 자리가 없어 완료로 처리합니다."
                );
                Complete();
                return;
            }

            var spot = ExtraSpots[0];
            _terminalPosition = spot.position;
            var terminal = Instantiate(_terminalPrefab, spot.position, spot.rotation);
            terminal.GetComponent<ValveTerminal>().Bind(this);
            terminal.Spawn(destroyWithScene: true);

            // 첫 목표는 다음 프레임 UpdateServer가 정한다. 같은 프레임에 스폰되는 전화부스가 있어야 2인 이상 주기가 맞다.
            _nextChange.Value = 0d;
        }

        public override void OnNetworkDespawn()
        {
            _target.OnValueChanged -= OnTargetChanged;
            base.OnNetworkDespawn();
        }

        public bool CanUse(FirstPersonPlayerController player)
        {
            return IsSpawned
                && !IsCompleted
                && !IsLocked
                && player != null
                && !player.IsDead
                && (_worker.Value == NoClient || _worker.Value == player.OwnerClientId);
        }

        public void Use(FirstPersonPlayerController player, Action action)
        {
            if (!CanUse(player))
            {
                return;
            }

            if (action == Action.Confirm)
            {
                ConfirmRpc();
            }
            else
            {
                StartAdjustRpc(action == Action.Raise ? (sbyte)1 : (sbyte)-1);
            }
        }

        [Rpc(SendTo.Server)]
        private void StartAdjustRpc(sbyte direction, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                IsCompleted
                || IsLocked
                || _worker.Value != NoClient
                || !IsPlayerInRange(sender, UseDistance, UseHeight)
            )
            {
                return;
            }

            _worker.Value = sender;
            _direction.Value = direction;
            _nextNoise = Time.time;
        }

        [Rpc(SendTo.Server)]
        private void StopAdjustRpc(RpcParams rpcParams = default)
        {
            if (_worker.Value == rpcParams.Receive.SenderClientId)
            {
                _worker.Value = NoClient;
            }
        }

        [Rpc(SendTo.Server)]
        private void ConfirmRpc(RpcParams rpcParams = default)
        {
            if (
                IsCompleted
                || IsLocked
                || !IsPlayerInRange(rpcParams.Receive.SenderClientId, UseDistance, UseHeight)
            )
            {
                return;
            }

            _worker.Value = NoClient;
            if (Mathf.Abs(_pressure.Value - _target.Value) <= _tolerance)
            {
                Complete();
                return;
            }

            _lockedUntil.Value = ServerNow + MissionDirector.Instance.Settings.InfoFailLockSeconds;
            NoiseEvents.Emit(NoiseType.Alarm, transform.position, Floor);
            PlayAlarmRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayAlarmRpc()
        {
            _speaker.PlayOneShot(MissionTones.Alarm);
        }

        private void Update()
        {
            if (IsServer && !IsCompleted)
            {
                UpdateServer();
            }

            if (_worker.Value == NetworkManager.LocalClientId && !StillHolding())
            {
                StopAdjustRpc();
            }

            UpdatePresentation();
        }

        private void UpdateServer()
        {
            if (ServerNow >= _nextChange.Value)
            {
                ChangeTarget();
            }

            if (_worker.Value == NoClient)
            {
                return;
            }

            if (IsLocked || !IsPlayerInRange(_worker.Value, UseDistance, UseHeight))
            {
                _worker.Value = NoClient;
                return;
            }

            _pressure.Value = Mathf.Clamp(
                _pressure.Value + _direction.Value * _adjustPerSecond * Time.deltaTime,
                0f,
                _maxPressure
            );

            // 밸브를 돌리는 동안 배관 소리가 기계 소음으로 괴물을 부른다.
            if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + MissionDirector.Instance.Settings.MachineNoiseInterval;
                NoiseEvents.Emit(NoiseType.Machine, transform.position, Floor);
            }
        }

        private void ChangeTarget()
        {
            // 0은 아직 목표가 없다는 뜻이라 목표는 1 이상이다. 범위가 좁아 간격을 못 맞추면 몇 번 뒤 그냥 쓴다.
            int previous = _target.Value;
            int low = Mathf.Max(1, _targetRange.x);
            int high = Mathf.Max(low, _targetRange.y);
            int next = Random.Range(low, high + 1);
            for (
                int attempt = 0;
                attempt < 20 && previous != 0 && Mathf.Abs(next - previous) < _minTargetJump;
                attempt++
            )
            {
                next = Random.Range(low, high + 1);
            }

            _target.Value = next;
            _period.Value = InfoExchange.Period(
                _terminalPosition,
                transform.position,
                NetworkManager.ConnectedClientsIds.Count
            );
            _nextChange.Value = ServerNow + _period.Value;
        }

        private void OnTargetChanged(int previous, int current)
        {
            // 처음 정해질 때는 알리지 않는다.
            if (previous == 0)
            {
                return;
            }

            _changedAt = Time.time;
            _speaker.PlayOneShot(MissionTones.Click);
        }

        // 작업자 본인 화면에서 E를 떼거나 시선이 같은 조작부를 벗어나면 멈춘다. 서버는 거리만 본다.
        private bool StillHolding()
        {
            if (!Input.GetKey(GameSettings.GetKey(GameControlAction.Interact)))
            {
                return false;
            }

            var playerObject = NetworkManager.LocalClient?.PlayerObject;
            var player =
                playerObject != null
                    ? playerObject.GetComponent<FirstPersonPlayerController>()
                    : null;
            return player != null
                && player.FindInteractable() is ValveControl control
                && control.Mission == this
                && control.Kind == (_direction.Value > 0 ? Action.Raise : Action.Lower);
        }

        private void UpdatePresentation()
        {
            _pressureText.text = Mathf.RoundToInt(_pressure.Value).ToString();
            _wheel.localRotation = Quaternion.Euler(0f, 0f, -_pressure.Value * 3.6f);

            Color lamp = _idleColor;
            if (IsCompleted)
            {
                lamp = _doneColor;
            }
            else if (IsLocked)
            {
                lamp = Mathf.Repeat(Time.time, 0.5f) < 0.25f ? _lockedColor : _idleColor;
            }
            else if (Time.time - _changedAt < ChangeBlinkSeconds)
            {
                lamp = Mathf.Repeat(Time.time, 0.3f) < 0.15f ? _changedColor : _idleColor;
            }

            _lamp.GetPropertyBlock(_lampBlock);
            _lampBlock.SetColor("_BaseColor", lamp);
            _lampBlock.SetColor("_EmissionColor", lamp);
            _lamp.SetPropertyBlock(_lampBlock);
        }
    }
}
