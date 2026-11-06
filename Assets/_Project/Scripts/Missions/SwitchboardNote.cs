using System.Collections.Generic;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class SwitchboardNote : NetworkBehaviour, IInteractable
    {
        private static readonly List<SwitchboardNote> _all = new();

        [SerializeField]
        private GameObject _paper;
        private readonly NetworkVariable<NetworkBehaviourReference> _mission = new();
        private readonly NetworkVariable<NetworkObjectReference> _phone = new();
        private readonly NetworkVariable<bool> _collected = new();
        private int _side;
        private Collider _pickupCollider;

        private void Awake()
        {
            _pickupCollider = GetComponent<Collider>();
        }

        public static IReadOnlyList<SwitchboardNote> All => _all;
        public bool Collected => _collected.Value;

        public bool BelongsTo(TelephoneBooth phone) =>
            phone != null && _phone.Value.TryGet(out var value) && value == phone.NetworkObject;

        public bool IsAvailableAt(TelephoneBooth phone) =>
            phone != null
            && (
                BelongsTo(phone)
                || Collected
                    && _mission.Value.TryGet(out SwitchboardMission mission)
                    && phone.Floor != mission.Floor
            );

        internal void Bind(SwitchboardMission mission, TelephoneBooth phone, int side)
        {
            _mission.Value = mission;
            _phone.Value = phone.NetworkObject;
            _side = side;
        }

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
        }

        private void Update()
        {
            _paper.SetActive(!Collected);
            _pickupCollider.enabled = !Collected;
        }

        public InteractionInstruction Instruction => new("interactionServiceNote");

        public bool CanInteract(FirstPersonPlayerController player) =>
            IsSpawned && !Collected && player != null && !player.IsDead;

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                CollectRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void CollectRpc(RpcParams rpcParams = default)
        {
            if (
                Collected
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
            if (
                player != null
                && !player.IsDead
                && camera != null
                && InteractionTargeting.CanReach(
                    player,
                    player.transform.position + Vector3.up * 1.5f,
                    GetComponent<Collider>(),
                    out _
                )
            )
            {
                _collected.Value = true;
            }
        }

        public void RequestRead(TelephoneBooth phone)
        {
            if (IsAvailableAt(phone))
            {
                ReadRpc(phone.NetworkObject);
            }
        }

        [Rpc(SendTo.Server)]
        private void ReadRpc(NetworkObjectReference phoneReference, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                !Collected
                || !phoneReference.TryGet(out var phoneObject)
                || !phoneObject.TryGetComponent(out TelephoneBooth phone)
                || !IsAvailableAt(phone)
                || phone.Holder != sender
                || !phone.CanAccessMap(sender)
                || !_mission.Value.TryGet(out SwitchboardMission mission)
            )
            {
                return;
            }
            ReceiveNoteRpc(
                phoneReference,
                mission.NoteCode(),
                _side,
                mission.PanelFloor(),
                RpcTarget.Single(sender, RpcTargetUse.Temp)
            );
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ReceiveNoteRpc(
            NetworkObjectReference phoneReference,
            int code,
            int side,
            int floor,
            RpcParams rpcParams = default
        )
        {
            if (
                !phoneReference.TryGet(out var phoneObject)
                || !phoneObject.TryGetComponent(out TelephoneBooth phone)
                || !IsAvailableAt(phone)
                || phone.Holder != NetworkManager.LocalClientId
            )
            {
                return;
            }
            phone.GetComponentInChildren<TelephoneScreen>(true).ShowServiceNote(code, side, floor);
        }
    }
}
