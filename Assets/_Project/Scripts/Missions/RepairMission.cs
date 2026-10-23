using FactoryEscape.Audio;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 일반 수리: E를 누르고 있으면 진행도가 차고, 손을 떼거나 자리를 벗어나도 진행도는 남는다.
    // 작업 중에는 일정 간격으로 기계 소음을 내 괴물을 부른다. 한 번에 한 사람만 작업한다.
    public sealed class RepairMission : Mission, IInteractable
    {
        private const float UseDistance = 3f;
        private const float UseHeight = 2f;

        private static readonly Color _idleColor = new Color(0.25f, 0.2f, 0.1f);
        private static readonly Color _workingColor = new Color(1f, 0.75f, 0.2f);
        private static readonly Color _doneColor = new Color(0.1f, 1f, 0.2f);

        [SerializeField]
        private Renderer _lamp;

        // 왼쪽 끝이 기준점이라 X 크기가 진행도다.
        [SerializeField]
        private Transform _progressBar;

        private readonly NetworkVariable<float> _progress = new NetworkVariable<float>();
        private readonly NetworkVariable<ulong> _worker = new NetworkVariable<ulong>(NoClient);

        private MaterialPropertyBlock _lampBlock;
        private float _nextNoise;
        private bool _stopSent;

        public float Progress => _progress.Value;
        public ulong Worker => _worker.Value;

        public InteractionInstruction Instruction =>
            new("interactionRepair", InteractionInputMode.Hold);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _lampBlock = new MaterialPropertyBlock();
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return IsSpawned
                && !IsCompleted
                && player != null
                && !player.IsDead
                && (_worker.Value == NoClient || _worker.Value == player.OwnerClientId);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (player == null || player.IsDead || IsCompleted)
            {
                return;
            }

            StartWorkRpc();
        }

        [Rpc(SendTo.Server)]
        private void StartWorkRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                IsCompleted
                || _worker.Value != NoClient
                || !IsPlayerInRange(sender, UseDistance, UseHeight)
            )
            {
                return;
            }

            _worker.Value = sender;
            _nextNoise = Time.time;
        }

        [Rpc(SendTo.Server)]
        private void StopWorkRpc(RpcParams rpcParams = default)
        {
            if (_worker.Value == rpcParams.Receive.SenderClientId)
            {
                _worker.Value = NoClient;
            }
        }

        private void Update()
        {
            if (IsServer)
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
                StopWorkRpc();
            }

            UpdatePresentation();
        }

        private void UpdateServer()
        {
            if (_worker.Value == NoClient)
            {
                return;
            }

            if (!IsPlayerInRange(_worker.Value, UseDistance, UseHeight))
            {
                _worker.Value = NoClient;
                return;
            }

            var settings = MissionDirector.Instance.Settings;
            _progress.Value = Mathf.Min(
                1f,
                _progress.Value + Time.deltaTime / settings.RepairHoldSeconds
            );
            if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + settings.MachineNoiseInterval;
                NoiseEvents.Emit(NoiseType.Machine, transform.position, Floor);
            }

            if (_progress.Value >= 1f)
            {
                _worker.Value = NoClient;
                Complete();
            }
        }

        // 작업자 본인 화면에서 E를 떼거나 시선이 벗어나면 멈춘다. 서버는 거리만 본다.
        private bool StillHolding()
        {
            if (!Instruction.IsHeld)
            {
                return false;
            }

            var playerObject = NetworkManager.LocalClient?.PlayerObject;
            var player =
                playerObject != null
                    ? playerObject.GetComponent<FirstPersonPlayerController>()
                    : null;
            return player != null && ReferenceEquals(player.FindInteractable(), this);
        }

        private void UpdatePresentation()
        {
            Color lamp = _idleColor;
            if (IsCompleted)
            {
                lamp = _doneColor;
            }
            else if (_worker.Value != NoClient)
            {
                lamp = Mathf.Repeat(Time.time, 0.4f) < 0.2f ? _workingColor : _idleColor;
            }

            _lamp.GetPropertyBlock(_lampBlock);
            _lampBlock.SetColor("_BaseColor", lamp);
            _lampBlock.SetColor("_EmissionColor", lamp);
            _lamp.SetPropertyBlock(_lampBlock);

            Vector3 scale = _progressBar.localScale;
            scale.x = _progress.Value;
            _progressBar.localScale = scale;
        }
    }
}
