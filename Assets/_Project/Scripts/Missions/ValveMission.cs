using FactoryEscape.Audio;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 밸브·압력 조절(정보 교환형, InfoExchangeMission). 다른 층의 정보 단말기에 목표 압력이 뜨고 주기적으로 바뀐다.
    // 밸브 쪽에서는 바퀴(E 누르고 있기)로 압력을 올리고 배출 레버로 내린 뒤 확정 버튼을 누른다.
    // 목표와 허용 오차 안이면 완료, 아니면 경보 소음과 잠깐 조작 불가. 밸브 쪽은 목표를 모르고, 바뀔 때 딸깍·램프만 준다.
    public sealed class ValveMission : InfoExchangeMission
    {
        public enum Action
        {
            Raise,
            Lower,
            Confirm,
        }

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
        private TMP_Text _pressureText;

        [SerializeField]
        private Transform _wheel;

        [SerializeField]
        private Transform _pressureNeedle;

        private readonly NetworkVariable<float> _pressure = new NetworkVariable<float>();
        private readonly NetworkVariable<int> _target = new NetworkVariable<int>();
        private readonly NetworkVariable<ulong> _worker = new NetworkVariable<ulong>(NoClient);
        private readonly NetworkVariable<sbyte> _direction = new NetworkVariable<sbyte>();

        private float _nextNoise;
        private bool _stopSent;

        public int Target => _target.Value;
        public float Pressure => _pressure.Value;
        public override string InfoText => _target.Value.ToString();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _pressure.Value = Random.Range(0f, _maxPressure);
            }

            base.OnNetworkSpawn();
        }

        public bool CanUse(FirstPersonPlayerController player)
        {
            return CanUseBase(player)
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

            Credit(sender);
            _worker.Value = sender;
            _direction.Value = (sbyte)System.Math.Sign(direction);
            _nextNoise = Time.time;
            ReportWork(
                sender,
                direction > 0 ? "turnUp" : "turnDown",
                Mathf.RoundToInt(_pressure.Value)
            );
            ReportWork(sender, "target", _target.Value);
        }

        [Rpc(SendTo.Server)]
        private void StopAdjustRpc(RpcParams rpcParams = default)
        {
            if (_worker.Value == rpcParams.Receive.SenderClientId)
            {
                ReportWork(_worker.Value, "release", Mathf.RoundToInt(_pressure.Value));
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

            Credit(rpcParams.Receive.SenderClientId);
            ReportWork(
                rpcParams.Receive.SenderClientId,
                "confirm",
                Mathf.RoundToInt(_pressure.Value)
            );
            _worker.Value = NoClient;
            // 화면과 같은 반올림 정수로 판정한다. 소수값으로 보면 화면상 ±3이 실패할 수 있다.
            if (Mathf.Abs(Mathf.RoundToInt(_pressure.Value) - _target.Value) <= _tolerance)
            {
                Complete();
                return;
            }

            Fail();
        }

        protected override void OnUpdate()
        {
            if (IsServer && !IsCompleted)
            {
                UpdateServer();
            }

            // 서버의 작업자 해제가 돌아오기 전까지 매 프레임 다시 보내지 않게 한 번만 보낸다.
            if (_worker.Value != NetworkManager.LocalClientId)
            {
                _stopSent = false;
            }
            else if (!_stopSent && !StillHolding())
            {
                _stopSent = true;
                StopAdjustRpc();
            }

            _pressureText.text = Mathf.RoundToInt(_pressure.Value).ToString();
            _wheel.localRotation = Quaternion.Euler(0f, 0f, -_pressure.Value * 3.6f);
            if (_pressureNeedle != null)
            {
                _pressureNeedle.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    Mathf.Lerp(-135f, 135f, Mathf.Clamp01(_pressure.Value / _maxPressure))
                );
            }
        }

        private void UpdateServer()
        {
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

        protected override void ChangeInfo()
        {
            // 범위가 좁아 간격을 못 맞추면 몇 번 뒤 그냥 쓴다.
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
        }

        // 작업자 본인 화면에서 E를 떼거나 시선이 같은 조작부를 벗어나면 멈춘다. 서버는 거리만 본다.
        private bool StillHolding()
        {
            var playerObject = NetworkManager.LocalClient?.PlayerObject;
            var player =
                playerObject != null
                    ? playerObject.GetComponent<FirstPersonPlayerController>()
                    : null;
            return player != null
                && player.FindInteractable() is ValveControl control
                && control.Mission == this
                && control.Instruction.IsHeld
                && control.Kind == (_direction.Value > 0 ? Action.Raise : Action.Lower);
        }
    }
}
