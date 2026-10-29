using System;
using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Items
{
    // 플레이어마다 손전등 켜짐·배터리 잔량을 서버가 관리하고 모든 피어에 동기화한다. 게임 씬에 하나 둔다.
    // 잔량은 매 프레임 보내지 않고 "켠 시각과 그때 잔량"만 보내서 각 피어가 지금 잔량을 계산한다. 다 닳으면 서버가 끈다.
    // 각 피어는 모든 플레이어에게 손전등 모델(FlashlightModel)을 달아 다른 사람 불빛도 보이게 한다.
    // 내 플레이어는 카메라 앞에, 다른 플레이어는 오른손에 단다.
    public sealed class Flashlights : NetworkBehaviour
    {
        // 플레이어 오브젝트를 다시 찾는 간격(초). 접속·퇴장 때만 바뀐다.
        private const float PlayerScanInterval = 1f;

        // 가득 찬 배터리가 켜진 채로 다 닳는 시간(초).
        [SerializeField, Min(1f)]
        private float _drainSeconds = 240f;

        // 이 잔량(0~1) 아래면 어두워지고 깜빡이며 HUD가 배터리 부족을 알린다.
        [SerializeField, Range(0f, 1f)]
        private float _lowCharge = 0.2f;

        [SerializeField]
        private FlashlightModel _modelPrefab;

        // 카메라 기준 손전등 위치. 카메라 near clip(0.3 m)보다 뒤쪽 끝이 앞에 있어야 보인다.
        [SerializeField]
        private Vector3 _holdOffset = new Vector3(0.2f, -0.2f, 0.55f);

        private readonly Dictionary<ulong, FlashlightModel> _models = new();
        private readonly Dictionary<ulong, FirstPersonPlayerController> _holders = new();
        private readonly List<ulong> _missing = new();
        private NetworkList<FlashlightRow> _rows;
        private float _nextPlayerScan;

        public static Flashlights Instance { get; private set; }

        public float LowCharge => _lowCharge;

        private void Awake()
        {
            _rows = new NetworkList<FlashlightRow>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                RoundContinuation.RestoreFlashlights(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            foreach (var model in _models.Values)
            {
                if (model != null)
                {
                    Destroy(model.gameObject);
                }
            }

            _models.Clear();
            _holders.Clear();
        }

        public bool IsOn(ulong clientId)
        {
            int index = IndexOf(clientId);
            return index >= 0 && _rows[index].IsOn;
        }

        // 지금 잔량(0~1). 한 번도 켜지 않은 플레이어는 가득 찬 상태다.
        public float GetCharge(ulong clientId)
        {
            int index = IndexOf(clientId);
            return index >= 0 ? ChargeAt(_rows[index], Now) : 1f;
        }

        internal void RestoreCharge(ulong clientId, float charge)
        {
            Store(clientId, false, Mathf.Clamp01(charge));
        }

        private double Now => NetworkManager.ServerTime.Time;

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                TurnOffEmpty();
            }

            ReadInput();
            UpdateModels();
        }

        private void ReadInput()
        {
            var player = NetworkManager.LocalClient?.PlayerObject;
            if (
                player == null
                || FirstPersonPlayerController.InputBlocked
                || !IsAlive(NetworkManager.LocalClientId)
            )
            {
                return;
            }

            ulong me = NetworkManager.LocalClientId;
            if (Input.GetKeyDown(GameSettings.GetKey(GameKeyAction.FlashlightToggle)))
            {
                ToggleRpc();
            }

            if (
                Input.GetKeyDown(GameSettings.GetKey(GameKeyAction.FlashlightReload))
                && GetCharge(me) < 1f
                && HasBattery(me)
            )
            {
                ReloadRpc(HotbarView.SelectedSlot);
            }
        }

        [Rpc(SendTo.Server)]
        private void ToggleRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!IsAlive(sender))
            {
                return;
            }

            var row = GetRow(sender);
            float charge = ChargeAt(row, Now);
            Store(sender, !row.IsOn && charge > 0f, charge);
        }

        // 고른 칸이 배터리면 그 칸을, 아니면 앞쪽 첫 배터리를 써서 가득 채운다.
        [Rpc(SendTo.Server)]
        private void ReloadRpc(int preferredSlot, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!IsAlive(sender))
            {
                return;
            }

            var inventories = Inventories.Instance;
            int slot = FindBatterySlot(sender, preferredSlot);
            if (inventories == null || slot < 0 || !inventories.TryTake(sender, slot, out _))
            {
                return;
            }

            Store(sender, GetRow(sender).IsOn, 1f);
        }

        private void TurnOffEmpty()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row.IsOn && (!IsAlive(row.ClientId) || ChargeAt(row, Now) <= 0f))
                {
                    Store(row.ClientId, false, ChargeAt(row, Now));
                }
            }
        }

        // 서버에서만 부른다. 상태를 바꿀 때마다 그 시각을 기준점으로 다시 잡는다.
        private void Store(ulong clientId, bool on, float charge)
        {
            var row = new FlashlightRow
            {
                ClientId = clientId,
                IsOn = on,
                Charge = charge,
                Since = Now,
            };
            int index = IndexOf(clientId);
            if (index >= 0)
            {
                _rows[index] = row;
            }
            else
            {
                _rows.Add(row);
            }

            // 괴물은 켜진 손전등을 더 멀리서 본다(MonsterTarget).
            if (NetworkManager.ConnectedClients.TryGetValue(clientId, out var client))
            {
                var target =
                    client.PlayerObject != null
                        ? client.PlayerObject.GetComponent<MonsterTarget>()
                        : null;
                if (target != null)
                {
                    target.IsFlashlightOn = on;
                }
            }
        }

        private void UpdateModels()
        {
            if (_modelPrefab == null)
            {
                return;
            }

            if (Time.unscaledTime >= _nextPlayerScan)
            {
                _nextPlayerScan = Time.unscaledTime + PlayerScanInterval;
                AttachModels();
            }

            foreach (var pair in _models)
            {
                if (pair.Value != null)
                {
                    pair.Value.Apply(IsRaised(pair.Key), GetCharge(pair.Key), _lowCharge);
                }
            }
        }

        // 다른 플레이어가 감정 표현을 하는 동안은 손이 몸·방독면을 지나가므로 손전등을 넣어 둔다. 켜짐 상태(괴물 감지)는 그대로다.
        private bool IsRaised(ulong clientId)
        {
            return IsOn(clientId)
                && !(
                    _holders.TryGetValue(clientId, out var holder)
                    && holder != null
                    && holder.IsEmoting
                );
        }

        // 새로 들어온 플레이어 카메라에 모델을 달고, 나간 플레이어 모델은 지운다.
        private void AttachModels()
        {
            _missing.Clear();
            foreach (var pair in _models)
            {
                if (pair.Value == null)
                {
                    _missing.Add(pair.Key);
                }
            }

            foreach (ulong clientId in _missing)
            {
                _models.Remove(clientId);
                _holders.Remove(clientId);
            }

            foreach (var spawned in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (!spawned.IsPlayerObject || _models.ContainsKey(spawned.OwnerClientId))
                {
                    continue;
                }

                var view = spawned.GetComponentInChildren<Camera>(true);
                if (view == null)
                {
                    continue;
                }

                var model = Instantiate(_modelPrefab, view.transform);
                model.transform.localPosition = _holdOffset;
                model.transform.localRotation = Quaternion.identity;
                if (!spawned.IsOwner)
                {
                    HoldInRightHand(spawned, model, view.transform);
                    _holders[spawned.OwnerClientId] =
                        spawned.GetComponent<FirstPersonPlayerController>();
                }

                _models.Add(spawned.OwnerClientId, model);
            }
        }

        // 다른 플레이어는 몸이 보이므로 손전등을 오른손에 쥐여 주고, 켜져 있는 동안 팔을 든다(Animator의 Flashlight Arm 레이어).
        // 내 1인칭 시점은 몸을 숨기므로 카메라 앞 위치를 유지한다.
        private static void HoldInRightHand(
            NetworkObject player,
            FlashlightModel model,
            Transform aim
        )
        {
            var animator = player.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                return;
            }

            var wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var knuckle = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            if (wrist == null || knuckle == null)
            {
                return;
            }

            model.transform.SetParent(player.transform, false);
            model.HoldIn(wrist, knuckle, aim, animator);
        }

        private int FindBatterySlot(ulong clientId, int preferredSlot)
        {
            var inventories = Inventories.Instance;
            if (inventories == null)
            {
                return -1;
            }

            if (
                inventories.TryGetSlot(clientId, preferredSlot, out var preferred)
                && preferred == ItemKind.Battery
            )
            {
                return preferredSlot;
            }

            for (int slot = 0; slot < Inventories.SlotCount; slot++)
            {
                if (
                    inventories.TryGetSlot(clientId, slot, out var kind)
                    && kind == ItemKind.Battery
                )
                {
                    return slot;
                }
            }

            return -1;
        }

        private bool HasBattery(ulong clientId)
        {
            return FindBatterySlot(clientId, 0) >= 0;
        }

        private bool IsAlive(ulong clientId)
        {
            var network = NetworkManager;
            if (network.IsServer)
            {
                if (
                    !network.ConnectedClients.TryGetValue(clientId, out var client)
                    || client.PlayerObject == null
                )
                {
                    return false;
                }

                var target = client.PlayerObject.GetComponent<MonsterTarget>();
                return target == null || target.IsAlive;
            }

            var localPlayer = network.LocalClient?.PlayerObject;
            var localTarget =
                localPlayer != null ? localPlayer.GetComponent<MonsterTarget>() : null;
            return localTarget != null && localTarget.IsAlive;
        }

        private float ChargeAt(FlashlightRow row, double now)
        {
            if (!row.IsOn)
            {
                return row.Charge;
            }

            float used = (float)(now - row.Since) / _drainSeconds;
            return Mathf.Max(0f, row.Charge - used);
        }

        private FlashlightRow GetRow(ulong clientId)
        {
            int index = IndexOf(clientId);
            return index >= 0
                ? _rows[index]
                : new FlashlightRow { ClientId = clientId, Charge = 1f };
        }

        private int IndexOf(ulong clientId)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        // 한 플레이어의 손전등. Since(서버 시각)에 Charge였고, 켜져 있으면 그 뒤로 일정하게 닳는다.
        private struct FlashlightRow : INetworkSerializable, IEquatable<FlashlightRow>
        {
            public ulong ClientId;
            public bool IsOn;
            public float Charge;
            public double Since;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer)
                where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref IsOn);
                serializer.SerializeValue(ref Charge);
                serializer.SerializeValue(ref Since);
            }

            public bool Equals(FlashlightRow other)
            {
                return ClientId == other.ClientId
                    && IsOn == other.IsOn
                    && Charge.Equals(other.Charge)
                    && Since.Equals(other.Since);
            }
        }
    }
}
