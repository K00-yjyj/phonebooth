using System;
using FactoryEscape.Escape;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Items
{
    public enum ItemKind : byte
    {
        Recovery,
        Battery,

        // 발전기 부품. 맵 생성기 자리가 아니라 GeneratorMission이 따로 놓는다.
        GeneratorPart,

        // 재세동기. 맵에 놓이지 않고 재세동기 스테이션에 배터리 4개를 넣으면 받는다. 시체에 쓰면 그 자리에서 부활시킨다.
        Defibrillator,
    }

    // 맵에 놓인 아이템 하나를 E키로 줍게 하는 네트워크 오브젝트. ItemSpawner가 서버에서 아이템 자리마다 스폰한다.
    // 모델은 맵 생성기가 각 피어에 시드로 똑같이 만든 것을 그대로 쓰고, 여기서는 같은 자리의 모델과 짝지어 숨기기만 한다.
    // 줍기는 서버가 거리·중복과 주운 사람의 빈 칸(Inventories)을 확인해 처리하고, 오브젝트를 지워 모든 화면에서 모델이 사라지게 한다.
    public sealed class ItemPickup : NetworkBehaviour, IInteractable, IElevatorCargo
    {
        // 맵 생성기가 아이템 모델에 붙이는 이름(TempMapGenerator).
        public const string RecoveryMarkerName = "RecoveryItemSpawnPoint";
        public const string BatteryMarkerName = "BatterySpawnPoint";

        // 같은 자리 모델을 찾을 때 허용하는 거리. 모든 피어가 같은 시드로 같은 자리에 만든다.
        private const float VisualMatchDistance = 0.5f;

        // 플레이어의 상호작용 거리(2.5 m)에 네트워크 지연·카메라 높이만큼 여유를 둔 서버 확인 거리.
        private const float MaxPickupDistance = 4f;

        // 맵에 템플릿 모델이 없는 재세동기를 버렸을 때 쓰는 모델.
        [SerializeField]
        private GameObject _defibrillatorVisual;

        // 플레이어가 버린 아이템이면 종류 + 1, 맵 아이템이면 0. 스폰할 때 함께 보낸다.
        private readonly NetworkVariable<byte> _droppedKind = new NetworkVariable<byte>();

        private byte _pendingDroppedKind;
        private ItemKind _kind;
        private GameObject _visual;
        private bool _taken;

        // 서버에서만 발생한다. 누가 어떤 아이템을 주웠는지 인벤토리·사용 기능이 받아 처리한다.
        public static event Action<ulong, ItemKind> PickedUp;

        // 종류는 따로 보내지 않는다. 피어마다 같은 자리 모델의 이름(맵 생성기가 붙임)으로 정한다.
        public ItemKind Kind => _kind;

        public FactoryEscape.UI.InteractionInstruction Instruction =>
            new(
                _kind switch
                {
                    ItemKind.Battery => "interactionPickupBattery",
                    ItemKind.Defibrillator => "interactionPickupDefibrillator",
                    _ => "interactionPickupCan",
                }
            );

        // 서버에서 Spawn 전에 부른다. 맵 자리와 짝짓지 않고 같은 종류 모델을 복사해 쓴다.
        // 스폰 전 NetworkVariable 쓰기는 경고가 나서 값만 받아 두고 서버 OnNetworkSpawn에서 넣는다.
        public void SetDropped(ItemKind kind)
        {
            _pendingDroppedKind = (byte)((byte)kind + 1);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && _pendingDroppedKind != 0)
            {
                _droppedKind.Value = _pendingDroppedKind;
            }

            if (_droppedKind.Value != 0)
            {
                _kind = (ItemKind)(_droppedKind.Value - 1);
                _visual = CopyVisual(_kind);
                return;
            }

            _visual = FindVisual();
            if (_visual != null)
            {
                _kind = _visual.name == BatteryMarkerName ? ItemKind.Battery : ItemKind.Recovery;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_visual == null)
            {
                return;
            }

            if (_droppedKind.Value != 0)
            {
                Destroy(_visual);
            }
            else
            {
                _visual.SetActive(false);
            }
        }

        // 칸이 다 차 있으면 E 안내도 띄우지 않는다.
        public bool CanInteract(FirstPersonPlayerController player)
        {
            var inventories = Inventories.Instance;
            return IsSpawned
                && player != null
                && !player.IsDead
                && !_taken
                && inventories != null
                && inventories.HasFreeSlot(NetworkManager.LocalClientId);
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (player == null || player.IsDead)
            {
                return;
            }

            // 응답이 오기 전 같은 아이템을 또 누르지 않게 내 화면에서 먼저 막는다. 실제 판정은 서버가 한다.
            _taken = true;
            PickUpRpc();
        }

        [Rpc(SendTo.Server)]
        private void PickUpRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var player = NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                ? client.PlayerObject
                : null;
            if (
                !IsSpawned
                || player == null
                || (
                    player.TryGetComponent<FirstPersonPlayerController>(out var controller)
                    && controller.IsDead
                )
                || Vector3.Distance(player.transform.position, transform.position)
                    > MaxPickupDistance
                || Inventories.Instance == null
                || !Inventories.Instance.TryAdd(sender, _kind)
            )
            {
                RejectRpc(RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }

            PickedUp?.Invoke(sender, _kind);
            NetworkObject.Despawn();
        }

        // 서버가 줍기를 거절하면 그 사람 화면에서 다시 주울 수 있게 푼다.
        [Rpc(SendTo.SpecifiedInParams)]
        private void RejectRpc(RpcParams rpcParams)
        {
            _taken = false;
        }

        public Vector3 Position => transform.position;

        public void MoveBy(Vector3 offset)
        {
            if (IsServer && IsSpawned)
            {
                MoveToRpc(transform.position + offset);
            }
        }

        // 더하기가 아니라 도착 자리를 보내 같은 이동을 두 번 받아도 한 번만 옮겨진다.
        // 늦게 들어온 피어는 스폰 때 서버의 현재 자리를 받고, 버린 아이템 모델도 그 자리에 만든다.
        [Rpc(SendTo.Everyone)]
        private void MoveToRpc(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            transform.position = position;
            if (_visual != null)
            {
                _visual.transform.position += offset;
            }
        }

        private GameObject FindVisual()
        {
            var markers = GameObject.Find("SpawnMarkers");
            if (markers == null)
            {
                return null;
            }

            GameObject nearest = null;
            float best = VisualMatchDistance;
            foreach (Transform marker in markers.transform)
            {
                float distance = Vector3.Distance(marker.position, transform.position);
                if (IsItemMarker(marker.name) && distance <= best)
                {
                    best = distance;
                    nearest = marker.gameObject;
                }
            }

            return nearest;
        }

        // 맵 생성기가 놓은 같은 종류 모델(주워져 꺼진 것도 포함)을 복사해 버린 자리에 둔다.
        // 이름도 같게 두어 봇처럼 맵 아이템 모델을 찾는 쪽도 그대로 본다.
        private GameObject CopyVisual(ItemKind kind)
        {
            if (kind == ItemKind.Defibrillator)
            {
                return _defibrillatorVisual != null
                    ? Instantiate(_defibrillatorVisual, transform.position, Quaternion.identity)
                    : null;
            }

            var markers = GameObject.Find("SpawnMarkers");
            string markerName = kind == ItemKind.Battery ? BatteryMarkerName : RecoveryMarkerName;
            var template = markers != null ? markers.transform.Find(markerName) : null;
            if (template == null)
            {
                Debug.LogWarning($"[ItemPickup] 복사할 {markerName} 모델이 맵에 없습니다.");
                return null;
            }

            var copy = Instantiate(
                template.gameObject,
                transform.position,
                template.rotation,
                markers.transform
            );
            copy.name = markerName;
            copy.SetActive(true);
            return copy;
        }

        public static bool IsItemMarker(string markerName)
        {
            return markerName == BatteryMarkerName || markerName == RecoveryMarkerName;
        }
    }
}
