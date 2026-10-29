using System.Collections.Generic;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Missions
{
    public sealed class RestartDevice : NetworkBehaviour
    {
        private static readonly List<RestartDevice> _all = new();

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private RestartDisplay _display;

        [SerializeField]
        private TMP_Text[] _labels;

        [SerializeField]
        private RestartControl[] _controls;

        [SerializeField]
        private Renderer _readyLamp;

        [SerializeField]
        private TMP_Text _callStatus;

        [SerializeField]
        private Renderer _buttonRing;

        private MaterialPropertyBlock _ringProperties;
        private MaterialPropertyBlock _lampProperties;
        private readonly NetworkVariable<NetworkBehaviourReference> _mission = new();
        private readonly NetworkVariable<NetworkObjectReference> _phone = new();
        private readonly NetworkVariable<int> _side = new();
        private float _nextRefresh;
        public static IReadOnlyList<RestartDevice> All => _all;
        public int Side => _side.Value;
        public SynchronizedRestartMission Mission =>
            _mission.Value.TryGet(out SynchronizedRestartMission mission) ? mission : null;
        private TelephoneBooth Phone =>
            _phone.Value.TryGet(out var phone) ? phone.GetComponent<TelephoneBooth>() : null;

        public bool CallConnected
        {
            get
            {
                var phone = Phone;
                var mission = Mission;
                if (phone == null || mission == null || phone.State != BoothState.InCall)
                {
                    return false;
                }
                foreach (var partner in _all)
                {
                    if (partner == this || partner.Side == Side || partner.Mission != mission)
                    {
                        continue;
                    }
                    var peer = partner.Phone;
                    return peer != null
                        && peer.State == BoothState.InCall
                        && phone.Peer == peer
                        && peer.Peer == phone
                        && phone.Holder != TelephoneBooth.NoClient
                        && peer.Holder != TelephoneBooth.NoClient
                        && phone.Holder != peer.Holder;
                }
                return false;
            }
        }

        internal bool IsCallOperator(ulong playerId) => CallConnected && Phone.Holder == playerId;

        public bool BelongsTo(TelephoneBooth phone) =>
            _phone.Value.TryGet(out var value) && phone != null && value == phone.NetworkObject;

        public static bool CanKeepReceiver(TelephoneBooth phone, Vector3 playerPosition)
        {
            foreach (var device in _all)
            {
                if (!device.IsSpawned || !device.BelongsTo(phone))
                {
                    continue;
                }
                Vector3 local = phone.transform.InverseTransformPoint(playerPosition);
                // Only the doorway and the unobstructed service area beside this phone.
                return local.x >= -0.65f
                    && local.x <= 2.4f
                    && local.z >= 0.45f
                    && local.z <= 2.05f
                    && local.y >= -0.1f
                    && local.y <= 2.3f;
            }
            return false;
        }

        internal void Bind(SynchronizedRestartMission mission, TelephoneBooth phone, int side)
        {
            _mission.Value = mission;
            _phone.Value = phone.NetworkObject;
            _side.Value = side;
        }

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
        }

        public bool CanUse(FirstPersonPlayerController player, int step)
        {
            if (
                !IsSpawned
                || player == null
                || player.IsDead
                || step < 0
                || step > 2
                || !IsCallOperator(player.OwnerClientId)
                || !_mission.Value.TryGet(out SynchronizedRestartMission mission)
                || mission.IsCompleted
            )
            {
                return false;
            }
            if (step == 2)
            {
                return mission.Preparations == 15 && mission.FirstSide != Side;
            }
            int local = (mission.Preparations >> (Side * 2)) & 3;
            return (local & (1 << step)) == 0 && (step == 0 || (local & 1) != 0);
        }

        public void Use(FirstPersonPlayerController player, int step)
        {
            if (CanUse(player, step))
            {
                OperateRpc(step);
            }
        }

        [Rpc(SendTo.Server)]
        private void OperateRpc(int step, RpcParams rpcParams = default)
        {
            if (
                step < 0
                || step > 2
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
            var control = _controls[step];
            if (
                !CanUse(player, step)
                || camera == null
                || !InteractionTargeting.CanReach(
                    player,
                    player.transform.position + Vector3.up * 1.5f,
                    control.GetComponent<Collider>(),
                    out _
                )
                || !_mission.Value.TryGet(out SynchronizedRestartMission mission)
            )
            {
                return;
            }
            mission.Operate(Side, step, rpcParams.Receive.SenderClientId);
        }

        private void Update()
        {
            if (
                !IsSpawned
                || Time.unscaledTime < _nextRefresh
                || !_mission.Value.TryGet(out SynchronizedRestartMission mission)
            )
            {
                return;
            }
            _nextRefresh = Time.unscaledTime + 0.1f;
            string key = "restartPrepare";
            if (mission.IsCompleted)
            {
                key = "restartDone";
            }
            else if (mission.Preparations == 15)
            {
                key = "restartReady";
            }
            string text = LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
            if (_display != null)
            {
                _display.Show(
                    Side,
                    mission.Preparations,
                    mission.FirstSide,
                    mission.IsCompleted,
                    Mathf.Max(0f, (float)(mission.Deadline - NetworkManager.ServerTime.Time)),
                    mission.RestartWindow,
                    CallConnected
                );
            }
            else
            {
                _status.text = $"{(Side == 0 ? "A" : "B")} / {text}";
            }
            _lampProperties ??= new MaterialPropertyBlock();
            Color lampColor =
                mission.Preparations == 15 || mission.IsCompleted ? Color.green : Color.red;
            _lampProperties.SetColor("_BaseColor", lampColor);
            _lampProperties.SetColor("_EmissionColor", lampColor);
            _readyLamp.SetPropertyBlock(_lampProperties);
            if (_callStatus != null)
            {
                _callStatus.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    CallConnected ? "deviceCallConnected" : "deviceCallOffline"
                );
                _callStatus.color = CallConnected ? Color.green : new Color(1f, .4f, .05f);
            }
            if (_buttonRing != null)
            {
                _ringProperties ??= new MaterialPropertyBlock();
                Color ring = mission.IsCompleted ? Color.green : new Color(.04f, .04f, .03f);
                if (!mission.IsCompleted && mission.Preparations == 15 && CallConnected)
                {
                    ring = new Color(1f, .48f, .03f);
                    if (mission.FirstSide >= 0 && mission.FirstSide != Side)
                    {
                        ring *= .65f + .35f * Mathf.Sin(Time.unscaledTime * 9f);
                    }
                }
                _ringProperties.SetColor("_BaseColor", ring);
                _ringProperties.SetColor("_EmissionColor", ring * 1.5f);
                _buttonRing.SetPropertyBlock(_ringProperties);
            }
            for (int step = 0; step < 3; step++)
            {
                string label = step == 2 ? "interactionRestart" : "restartStep" + (Side * 2 + step);
                _labels[step].text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    label
                );
                bool done = step < 2 && (mission.Preparations & (1 << (Side * 2 + step))) != 0;
                _labels[step].color = done || mission.IsCompleted ? Color.green : Color.white;
            }
        }
    }
}
