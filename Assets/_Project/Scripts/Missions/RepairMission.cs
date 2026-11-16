using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // 일반 수리: 한 사람당 최대 절반까지 채운다. 중단해도 전체·개인 진행도는 남는다.
    // 살아 있는 사람이 혼자 남으면 한도를 풀어 혼자서도 끝낼 수 있다.
    // 작업 중에는 일정 간격으로 기계 소음을 내 괴물을 부른다. 한 번에 한 사람만 작업한다.
    // 50%를 넘는 순간 기계 시동 소리, 끝나는 순간 증기 터지는 소리를 내고 멀리까지 들리는 경보 소음으로 괴물을 부른다.
    public sealed class RepairMission : Mission, IInteractable
    {
        private const float UseDistance = 3f;
        private const float UseHeight = 2f;
        private const float MaxPlayerContribution = 0.5f;
        private const float HalfAlarmProgress = 0.5f;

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

        // 매치 로그용. 25%마다 한 번만 진행 단계를 남긴다.
        private int _loggedQuarter;
        private readonly Dictionary<ulong, float> _contributions = new Dictionary<ulong, float>();
        private NetworkList<ulong> _cappedWorkers;

        private MaterialPropertyBlock _lampBlock;
        private Vector3 _hintOffset = Vector3.up * 0.3f;
        private float _nextNoise;
        private bool _stopSent;
        private bool _halfAlarmed;
        private AudioSource _alarmSource;

        public float Progress => _progress.Value;
        public ulong Worker => _worker.Value;

        public InteractionInstruction Instruction =>
            new(
                "interactionRepair",
                InteractionInputMode.Hold,
                unavailableEntry: IsSpawned
                && !IsCompleted
                && _cappedWorkers.Contains(NetworkManager.LocalClientId)
                    ? "hudRepairNeedsTeammate"
                    : null,
                hintOffset: _hintOffset
            );

        private void Awake()
        {
            _cappedWorkers = new NetworkList<ulong>();
            var target = GetComponent<Collider>();
            if (_progressBar != null && target != null)
            {
                _hintOffset =
                    Vector3.up * (_progressBar.position.y - target.bounds.center.y + 0.05f);
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _lampBlock = new MaterialPropertyBlock();
            _alarmSource = gameObject.AddComponent<AudioSource>();
            _alarmSource.playOnAwake = false;
            _alarmSource.spatialBlend = 1f;
            _alarmSource.rolloffMode = AudioRolloffMode.Linear;
            _alarmSource.minDistance = 4f;
            _alarmSource.maxDistance = 40f;
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return IsSpawned
                && !IsCompleted
                && player != null
                && !player.IsDead
                && !_cappedWorkers.Contains(player.OwnerClientId)
                && (_worker.Value == NoClient || _worker.Value == player.OwnerClientId);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            _stopSent = false;
            StartWorkRpc();
        }

        [Rpc(SendTo.Server)]
        private void StartWorkRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                IsCompleted
                || _worker.Value != NoClient
                || _cappedWorkers.Contains(sender)
                || !IsPlayerInRange(sender, UseDistance, UseHeight)
            )
            {
                return;
            }

            _worker.Value = sender;
            _nextNoise = Time.time;
            ReportWork(sender, "start", Mathf.RoundToInt(_progress.Value * 100f));
        }

        [Rpc(SendTo.Server)]
        private void StopWorkRpc(RpcParams rpcParams = default)
        {
            if (_worker.Value == rpcParams.Receive.SenderClientId)
            {
                ReportWork(_worker.Value, "stop", Mathf.RoundToInt(_progress.Value * 100f));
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

        // 경보 소음은 서버에서 한 번 내고, 소리는 모든 피어에서 낸다.
        private void RaiseAlarm(bool completed)
        {
            NoiseEvents.Emit(NoiseType.Alarm, transform.position, Floor);
            PlayAlarmRpc(completed);
        }

        [Rpc(SendTo.Everyone)]
        private void PlayAlarmRpc(bool completed)
        {
            var settings = MissionDirector.Instance.Settings;
            AudioClip clip = completed ? settings.RepairCompleteSound : settings.RepairHalfAlarm;
            if (clip != null)
            {
                _alarmSource.PlayOneShot(clip, GameSettings.Current.EffectsVolume);
            }
        }

        private void UpdateServer()
        {
            bool alone = CountAlivePlayers() <= 1;
            if (alone && _cappedWorkers.Count > 0)
            {
                _cappedWorkers.Clear();
            }

            if (_worker.Value == NoClient)
            {
                return;
            }

            if (!IsPlayerInRange(_worker.Value, UseDistance, UseHeight))
            {
                ReportWork(_worker.Value, "away", Mathf.RoundToInt(_progress.Value * 100f));
                _worker.Value = NoClient;
                return;
            }

            Credit(_worker.Value);
            var settings = MissionDirector.Instance.Settings;
            float limit = alone ? 1f : MaxPlayerContribution;
            _contributions.TryGetValue(_worker.Value, out float contribution);
            contribution = Mathf.Min(
                limit,
                contribution + Time.deltaTime / settings.RepairHoldSeconds
            );
            _contributions[_worker.Value] = contribution;

            float total = 0f;
            foreach (float value in _contributions.Values)
            {
                total += value;
            }
            _progress.Value = Mathf.Min(1f, total);
            if (!_halfAlarmed && _progress.Value >= HalfAlarmProgress && _progress.Value < 1f)
            {
                _halfAlarmed = true;
                RaiseAlarm(false);
            }

            int quarter = Mathf.FloorToInt(_progress.Value * 4f);
            if (quarter > _loggedQuarter && quarter < 4)
            {
                _loggedQuarter = quarter;
                ReportWork(_worker.Value, "progress", quarter * 25);
            }

            if (Time.time >= _nextNoise)
            {
                _nextNoise = Time.time + settings.MachineNoiseInterval;
                NoiseEvents.Emit(NoiseType.Machine, transform.position, Floor);
            }

            if (!alone && contribution >= MaxPlayerContribution)
            {
                ReportWork(_worker.Value, "capped", Mathf.RoundToInt(_progress.Value * 100f));
                _cappedWorkers.Add(_worker.Value);
                _worker.Value = NoClient;
            }

            if (_progress.Value >= 1f)
            {
                _worker.Value = NoClient;
                RaiseAlarm(true);
                Complete();
            }
        }

        // 나간 사람은 ConnectedClientsList에서 빠지므로 남은 사람 중 살아 있는 수만 센다.
        private int CountAlivePlayers()
        {
            int alive = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (
                    player != null
                    && player.TryGetComponent<PlayerHealth>(out var health)
                    && !health.IsDead
                )
                {
                    alive++;
                }
            }

            return alive;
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
