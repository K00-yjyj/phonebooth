using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Missions
{
    public sealed class SwitchboardPanel : NetworkBehaviour
    {
        private static readonly List<SwitchboardPanel> _panels = new();

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private TMP_Text[] _wireLabels;

        [SerializeField]
        private SwitchboardControl[] _controls;

        [SerializeField]
        private LineRenderer[] _wires;

        [SerializeField]
        private Transform[] _plugs;

        [SerializeField]
        private Transform[] _wireAnchors;

        [SerializeField]
        private GameObject[] _frayedEnds;

        [SerializeField]
        private AudioClip _warningClip;

        [SerializeField]
        private Renderer _lamp;
        private MaterialPropertyBlock _lampProperties;

        [SerializeField]
        private AudioSource _speaker;
        private readonly NetworkVariable<NetworkBehaviourReference> _mission = new();
        private readonly NetworkVariable<int> _side = new();
        private readonly NetworkVariable<int> _connected = new();
        private readonly NetworkVariable<bool> _repaired = new();
        private readonly NetworkVariable<bool> _failedAttempt = new();
        private readonly NetworkVariable<double> _lockedUntil = new();
        private readonly NetworkVariable<int> _heldWire = new(-1);
        private readonly NetworkVariable<ulong> _holder = new(ulong.MaxValue);
        private FirstPersonPlayerController _holdingPlayer;
        private Transform _holdView;
        private bool _releaseRequested;
        private bool _cablesInitialized;
        private string _lastStatus;
        private float _nextRefresh;
        private Vector3[] _looseEnds;
        public bool Repaired => _repaired.Value;
        private bool AllConnected =>
            (_connected.Value & 7) != 0
            && ((_connected.Value >> 3) & 7) != 0
            && ((_connected.Value >> 6) & 7) != 0
            && ((_connected.Value >> 9) & 7) != 0;
        public bool Locked => IsSpawned && NetworkManager.ServerTime.Time < _lockedUntil.Value;
        public int HeldWire => _heldWire.Value;
        public ulong Holder => _holder.Value;
        public int Side => _side.Value;
        public SwitchboardMission SourceMission =>
            IsSpawned && _mission.Value.TryGet(out SwitchboardMission mission) ? mission : null;

        private void Awake()
        {
            _looseEnds = new Vector3[_plugs.Length];
            for (int wire = 0; wire < _plugs.Length; wire++)
            {
                _looseEnds[wire] = _plugs[wire].localPosition;
            }
        }

        internal void Bind(SwitchboardMission mission, int side)
        {
            _mission.Value = mission;
            _side.Value = side;
        }

        public override void OnNetworkSpawn()
        {
            _panels.Add(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _panels.Clear();
        }

        public static SwitchboardPanel FindHeldPanel(FirstPersonPlayerController player)
        {
            foreach (var panel in _panels)
            {
                if (panel.IsHolding(player))
                {
                    return panel;
                }
            }
            return null;
        }

        public SwitchboardControl FindConnectionTarget(FirstPersonPlayerController player)
        {
            if (player.IsMoving || _releaseRequested || FirstPersonPlayerController.InputBlocked)
            {
                return null;
            }
            var target = player.FindInteractionCollider();
            var control = target != null ? target.GetComponentInParent<SwitchboardControl>() : null;
            return control != null && control.IsSocketFor(this) && control.CanInteract(player)
                ? control
                : null;
        }

        public void InteractHeld(FirstPersonPlayerController player)
        {
            if (!IsHolding(player) || _releaseRequested)
            {
                return;
            }
            var socket = player.IsMoving ? null : FindConnectionTarget(player);
            if (socket != null)
            {
                socket.Interact(player);
                return;
            }
            RequestRelease();
        }

        private void RequestRelease()
        {
            _releaseRequested = true;
            ReleaseRpc();
        }

        public bool CanUse(FirstPersonPlayerController player, bool wire, int index)
        {
            return IsSpawned
                && !Repaired
                && !Locked
                && player != null
                && !player.IsDead
                && index >= 0
                && index < (wire ? 4 : 6)
                && (_holder.Value == ulong.MaxValue || _holder.Value == player.OwnerClientId)
                && (wire || (IsHolding(player) && !SocketOccupied(index + 1)));
        }

        private bool SocketOccupied(int socket)
        {
            for (int wire = 0; wire < 4; wire++)
            {
                if (((_connected.Value >> (wire * 3)) & 7) == socket)
                {
                    return true;
                }
            }
            return false;
        }

        public bool IsHolding(FirstPersonPlayerController player) =>
            player != null && _heldWire.Value >= 0 && _holder.Value == player.OwnerClientId;

        public void Use(FirstPersonPlayerController player, bool wire, int index)
        {
            if (!CanUse(player, wire, index))
            {
                return;
            }
            if (wire)
            {
                GrabRpc(index);
            }
            else
            {
                ConnectRpc(_heldWire.Value, index + 1);
            }
        }

        [Rpc(SendTo.Server)]
        private void GrabRpc(int wire, RpcParams rpcParams = default)
        {
            if (
                !TryGetPlayer(rpcParams.Receive.SenderClientId, out var player)
                || !CanUse(player, true, wire)
                || !CanReach(player, _controls[wire])
            )
            {
                return;
            }
            if (_heldWire.Value == wire)
            {
                Release();
                return;
            }
            _holder.Value = player.OwnerClientId;
            _heldWire.Value = wire;
            if (_mission.Value.TryGet(out SwitchboardMission picked))
            {
                picked.ReportWork(player.OwnerClientId, "pick", wire);
            }
            _connected.Value &= ~(7 << (wire * 3));
            _failedAttempt.Value = false;
        }

        [Rpc(SendTo.Server)]
        private void ReleaseRpc(RpcParams rpcParams = default)
        {
            if (_holder.Value == rpcParams.Receive.SenderClientId)
            {
                Release();
            }
        }

        private void Release()
        {
            _heldWire.Value = -1;
            _holder.Value = ulong.MaxValue;
        }

        private bool TryGetPlayer(ulong clientId, out FirstPersonPlayerController player)
        {
            player = null;
            if (
                NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                && client.PlayerObject != null
            )
            {
                player = client.PlayerObject.GetComponent<FirstPersonPlayerController>();
            }
            return player != null && !player.IsDead;
        }

        private static bool CanReach(
            FirstPersonPlayerController player,
            SwitchboardControl control
        ) =>
            InteractionTargeting.CanReach(
                player,
                player.transform.position + Vector3.up * 1.5f,
                control.GetComponent<Collider>(),
                out _
            );

        [Rpc(SendTo.Server)]
        private void ConnectRpc(int wire, int socket, RpcParams rpcParams = default)
        {
            if (
                wire < 0
                || wire >= 4
                || socket < 1
                || socket > 6
                || Repaired
                || Locked
                || SocketOccupied(socket)
                || _heldWire.Value != wire
                || _holder.Value != rpcParams.Receive.SenderClientId
                || ((_connected.Value >> (wire * 3)) & 7) != 0
                || !NetworkManager.ConnectedClients.TryGetValue(
                    rpcParams.Receive.SenderClientId,
                    out var client
                )
                || client.PlayerObject == null
            )
            {
                return;
            }
            var player = client.PlayerObject.GetComponent<FirstPersonPlayerController>();
            var camera = client.PlayerObject.GetComponentInChildren<Camera>(true);
            var control = _controls[4 + socket - 1];
            if (
                player == null
                || player.IsDead
                || camera == null
                || !InteractionTargeting.CanReach(
                    player,
                    player.transform.position + Vector3.up * 1.5f,
                    control.GetComponent<Collider>(),
                    out _
                )
                || !_mission.Value.TryGet(out SwitchboardMission mission)
            )
            {
                return;
            }
            mission.Credit(rpcParams.Receive.SenderClientId);
            mission.ReportWork(rpcParams.Receive.SenderClientId, "wire", wire * 10 + socket);
            _connected.Value |= socket << (wire * 3);
            Release();
            if (!AllConnected)
            {
                return;
            }
            bool correct = true;
            for (int candidate = 0; candidate < 4; candidate++)
            {
                correct &= mission.IsCorrect(candidate, (_connected.Value >> (candidate * 3)) & 7);
            }
            _repaired.Value = correct;
            _failedAttempt.Value = !correct;
            if (correct)
            {
                mission.CheckComplete();
            }
            else
            {
                _lockedUntil.Value =
                    NetworkManager.ServerTime.Time
                    + MissionDirector.Instance.Settings.InfoFailLockSeconds;
                NoiseEvents.Emit(
                    NoiseType.Alarm,
                    transform.position,
                    MissionDirector.Instance.FloorOf(transform.position)
                );
                AlarmRpc();
                mission.ReportFailed();
            }
        }

        [Rpc(SendTo.Everyone)]
        private void AlarmRpc()
        {
            _speaker.PlayOneShot(_warningClip != null ? _warningClip : MissionTones.Alarm);
        }

        private void Update()
        {
            if (!IsSpawned || Time.unscaledTime < _nextRefresh)
            {
                return;
            }
            if (
                IsServer
                && _heldWire.Value >= 0
                && (
                    !TryGetPlayer(_holder.Value, out var holder)
                    || !CanReach(holder, _controls[_heldWire.Value])
                )
            )
            {
                Release();
            }
            _nextRefresh = Time.unscaledTime + 0.1f;
            string key = "deviceConnecting";
            if (Repaired)
            {
                key = "deviceComplete";
            }
            else if (_failedAttempt.Value)
            {
                key = "deviceError";
            }
            string label = LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
            string status = label;
            if (_lastStatus != status)
            {
                _status.text = status;
                _lastStatus = status;
            }
            _lampProperties ??= new MaterialPropertyBlock();
            Color lampColor = Repaired ? Color.green : new Color(0.9f, 0.45f, 0.04f);
            if (_failedAttempt.Value)
            {
                lampColor = Color.red;
            }
            _lampProperties.SetColor("_BaseColor", lampColor);
            _lampProperties.SetColor("_EmissionColor", lampColor);
            _lamp.SetPropertyBlock(_lampProperties);
            _status.color = lampColor;
            for (int wire = 0; wire < 4; wire++)
            {
                int socket = (_connected.Value >> (wire * 3)) & 7;
                string shape = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "wireShape" + wire
                );
                string text = socket > 0 ? $"{shape}\n→ {socket}" : shape;
                _wireLabels[wire].text = text;
                Color color = Color.white;
                if (Repaired)
                {
                    color = Color.green;
                }
                else if (wire == _heldWire.Value)
                {
                    color = Color.yellow;
                }
                _wireLabels[wire].color = color;
            }
        }

        private void LateUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (_heldWire.Value < 0)
            {
                _holdingPlayer = null;
                _holdView = null;
                _releaseRequested = false;
            }
            else if (_holdingPlayer == null || _holdingPlayer.OwnerClientId != _holder.Value)
            {
                _holdingPlayer = null;
                _holdView = null;
                foreach (var spawned in NetworkManager.SpawnManager.SpawnedObjectsList)
                {
                    if (spawned.IsPlayerObject && spawned.OwnerClientId == _holder.Value)
                    {
                        _holdingPlayer = spawned.GetComponent<FirstPersonPlayerController>();
                        _holdView = _holdingPlayer.FlashlightAimTransform;
                        break;
                    }
                }
                _releaseRequested = false;
            }
            if (
                _holdingPlayer != null
                && _holdingPlayer.IsOwner
                && (FirstPersonPlayerController.InputBlocked || _holdingPlayer.IsMoving)
                && !_releaseRequested
            )
            {
                RequestRelease();
            }
            float blend = _cablesInitialized ? 1f - Mathf.Exp(-18f * Time.deltaTime) : 1f;
            for (int wire = 0; wire < 4; wire++)
            {
                int socket = (_connected.Value >> (wire * 3)) & 7;
                Vector3 start = _wireAnchors[wire].localPosition;
                Vector3 end = _looseEnds[wire];
                Quaternion rotation = Quaternion.Euler(-90f, 0, wire * 4f - 8f);
                if (socket > 0)
                {
                    var terminal = _controls[4 + socket - 1].transform;
                    rotation = Quaternion.Inverse(_plugs[wire].parent.rotation) * terminal.rotation;
                    end = _plugs[wire]
                        .parent.InverseTransformPoint(
                            terminal.TransformPoint(Vector3.forward * 0.01f)
                        );
                }
                else if (wire == _heldWire.Value && _holdView != null && !_releaseRequested)
                {
                    end = _plugs[wire]
                        .parent.InverseTransformPoint(
                            _holdView.TransformPoint(new Vector3(-0.16f, -0.12f, 0.55f))
                        );
                    rotation =
                        Quaternion.Inverse(_plugs[wire].parent.rotation)
                        * _holdView.rotation
                        * Quaternion.Euler(12f, 18f, 0f);
                }
                var plug = _plugs[wire];
                plug.localPosition =
                    socket > 0 ? end : Vector3.Lerp(plug.localPosition, end, blend);
                plug.localRotation =
                    socket > 0 ? rotation : Quaternion.Slerp(plug.localRotation, rotation, blend);
                _frayedEnds[wire].SetActive(socket == 0);
                Vector3 cableEnd =
                    plug.localPosition + plug.localRotation * Vector3.forward * 0.045f;
                // Keep crossing connected cables at separate depths.
                float depth = 0.10f + (socket > 0 ? wire * 0.045f : 0f);
                Vector3 bendStart = start + new Vector3(-0.02f, -0.14f, depth);
                Vector3 bendEnd =
                    cableEnd + plug.localRotation * Vector3.forward * depth + Vector3.down * 0.10f;
                for (int point = 0; point < _wires[wire].positionCount; point++)
                {
                    float t = point / (float)(_wires[wire].positionCount - 1);
                    float u = 1f - t;
                    _wires[wire]
                        .SetPosition(
                            point,
                            u * u * u * start
                                + 3f * u * u * t * bendStart
                                + 3f * u * t * t * bendEnd
                                + t * t * t * cableEnd
                        );
                }
            }
            _cablesInitialized = true;
        }

        public override void OnNetworkDespawn()
        {
            _panels.Remove(this);
            _holdingPlayer = null;
            _holdView = null;
            _releaseRequested = false;
            _cablesInitialized = false;
        }
    }
}
