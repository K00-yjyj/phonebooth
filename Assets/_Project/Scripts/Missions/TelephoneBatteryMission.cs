using System.Collections;
using FactoryEscape.Items;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class TelephoneBatteryMission : Mission, IInteractable
    {
        private readonly NetworkVariable<NetworkObjectReference> _booth = new();
        private readonly NetworkVariable<int> _insertedBatteries = new();
        private Transform _phoneMarker;
        private TelephoneBooth _shownBooth;
        private TelephoneRepairVisual _visual;

        public int InsertedBatteries => _insertedBatteries.Value;
        public int RequiredBatteries =>
            MissionDirector.Instance.Settings.TelephoneRequiredBatteries;

        public TelephoneBooth Booth =>
            IsSpawned && _booth.Value.TryGet(out var booth, NetworkManager)
                ? booth.GetComponent<TelephoneBooth>()
                : null;

        public InteractionInstruction Instruction =>
            new(
                "interactionInsertBoothBattery",
                floor: Mathf.Max(RequiredBatteries - InsertedBatteries, 0),
                unavailableEntry: Unity.Netcode.NetworkManager.Singleton == null
                || !Flashlights.IsBatterySlot(
                    Unity.Netcode.NetworkManager.Singleton.LocalClientId,
                    HotbarView.SelectedSlot
                )
                    ? "hudBoothNeedsBattery"
                    : null
            );

        public override bool CanPlace(Vector3 position)
        {
            int batteries = 0;
            foreach (var marker in SpawnMarkers.Find(ItemPickup.BatteryMarkerName))
            {
                batteries++;
            }
            return batteries >= RequiredBatteries && PickPhoneMarker(position) != null;
        }

        internal bool UsesPhoneMarker(Transform marker)
        {
            return marker != null && marker == _phoneMarker;
        }

        private static Transform PickPhoneMarker(Vector3 position)
        {
            Transform nearest = null;
            float distance = float.MaxValue;
            foreach (var marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
            {
                float next = (marker.position - position).sqrMagnitude;
                if (next < distance && MissionPhonePlacement.IsAvailable(marker))
                {
                    distance = next;
                    nearest = marker;
                }
            }
            return nearest;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer)
            {
                _phoneMarker = PickPhoneMarker(transform.position);
                StartCoroutine(BindBooth());
            }
        }

        private IEnumerator BindBooth()
        {
            // The booth spawner handles the same scene-loaded event after MissionDirector.
            yield return null;
            var booth = MissionPhonePlacement.Resolve(_phoneMarker);
            if (booth == null)
            {
                Debug.LogError("[TelephoneBatteryMission] 수리할 전화부스를 찾지 못했습니다.");
                Complete();
                yield break;
            }
            _booth.Value = booth.NetworkObject;
        }

        public override void OnNetworkDespawn()
        {
            if (_visual != null)
            {
                _visual.SetDamaged(false);
            }
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            var booth = Booth;
            if (booth == null)
            {
                return;
            }
            transform.position = booth.transform.position;
            if (_shownBooth != booth)
            {
                _shownBooth = booth;
                _visual = booth.GetComponent<TelephoneRepairVisual>();
            }
            if (_visual != null)
            {
                _visual.SetDamaged(!IsCompleted);
            }
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            var booth = Booth;
            return IsSpawned
                && !IsCompleted
                && player != null
                && !player.IsDead
                && booth != null
                && booth.Holder == TelephoneBooth.NoClient
                && booth.State == BoothState.Idle
                && booth.IsInside(player.transform.position)
                && Flashlights.IsBatterySlot(player.OwnerClientId, HotbarView.SelectedSlot);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                InsertBatteryRpc(HotbarView.SelectedSlot);
            }
        }

        [Rpc(SendTo.Server)]
        private void InsertBatteryRpc(int slot, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var booth = Booth;
            if (
                !IsSpawned
                || IsCompleted
                || booth == null
                || booth.Holder != TelephoneBooth.NoClient
                || booth.State != BoothState.Idle
                || !booth.CanAccessMap(sender)
                || !IsPlayerInRange(sender, 3f, 2f)
                || !Flashlights.IsBatterySlot(sender, slot)
                || !Inventories.Instance.TryTake(sender, slot, out _)
            )
            {
                return;
            }
            Credit(sender);
            _insertedBatteries.Value++;
            ReportWork(sender, "battery", _insertedBatteries.Value);
            if (InsertedBatteries >= RequiredBatteries)
            {
                Complete();
            }
        }

        public static TelephoneBatteryMission ForBooth(TelephoneBooth booth)
        {
            if (booth == null)
            {
                return null;
            }
            foreach (var mission in All)
            {
                if (
                    mission is TelephoneBatteryMission battery
                    && battery.IsSpawned
                    && !battery.IsCompleted
                    && battery.Booth == booth
                )
                {
                    return battery;
                }
            }
            return null;
        }
    }
}
