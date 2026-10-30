using System;
using FactoryEscape.Networking;
using Unity.Netcode;

namespace FactoryEscape.Items
{
    // 플레이어마다 아이템 4칸을 서버가 관리하고 모든 피어에 동기화한다. 게임 씬에 하나 둔다.
    // PDA·손전등은 기본 장비라 칸을 차지하지 않고, 칸에는 주운 배터리·회복 캔·발전기 부품이 들어간다.
    // 칸 내용은 서버만 바꾸고, 화면(HotbarView)은 자기 클라이언트 ID의 줄을 읽는다.
    public sealed class Inventories : NetworkBehaviour
    {
        public const int SlotCount = 4;

        private NetworkList<InventoryRow> _rows;

        public static Inventories Instance { get; private set; }

        // 어느 플레이어든 칸 내용이 바뀌면 모든 피어에서 발생한다.
        public event Action Changed;

        private void Awake()
        {
            _rows = new NetworkList<InventoryRow>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _rows.OnListChanged += OnRowsChanged;
            if (IsServer)
            {
                RoundContinuation.RestoreInventory(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            _rows.OnListChanged -= OnRowsChanged;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool TryGetSlot(ulong clientId, int slot, out ItemKind kind)
        {
            int index = IndexOf(clientId);
            byte value = index >= 0 ? _rows[index].Get(slot) : InventoryRow.Empty;
            kind = (ItemKind)(value - 1);
            return value != InventoryRow.Empty;
        }

        public bool HasFreeSlot(ulong clientId)
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (!TryGetSlot(clientId, slot, out _))
                {
                    return true;
                }
            }

            return false;
        }

        // 서버에서만 부른다. 앞쪽 빈 칸에 넣고, 칸이 다 차 있으면 false.
        public bool TryAdd(ulong clientId, ItemKind kind)
        {
            int index = IndexOf(clientId);
            var row = index >= 0 ? _rows[index] : new InventoryRow { ClientId = clientId };
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (row.Get(slot) != InventoryRow.Empty)
                {
                    continue;
                }

                row.Set(slot, (byte)((byte)kind + 1));
                if (index >= 0)
                {
                    _rows[index] = row;
                }
                else
                {
                    _rows.Add(row);
                }

                return true;
            }

            return false;
        }

        // 서버에서만 부른다. 아이템을 쓰거나 버릴 때 그 칸을 비운다.
        public bool TryTake(ulong clientId, int slot, out ItemKind kind)
        {
            int index = IndexOf(clientId);
            if (!TryGetSlot(clientId, slot, out kind))
            {
                return false;
            }

            var row = _rows[index];
            row.Set(slot, InventoryRow.Empty);
            _rows[index] = row;
            return true;
        }

        internal void RestoreSlots(ulong clientId, ItemKind?[] items)
        {
            var row = new InventoryRow { ClientId = clientId };
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (items[slot].HasValue)
                {
                    row.Set(slot, (byte)((byte)items[slot].Value + 1));
                }
            }

            int index = IndexOf(clientId);
            if (index >= 0)
            {
                _rows[index] = row;
            }
            else
            {
                _rows.Add(row);
            }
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

        private void OnRowsChanged(NetworkListEvent<InventoryRow> change)
        {
            Changed?.Invoke();
        }

        // 한 플레이어의 4칸. 0은 빈 칸, 그 외에는 ItemKind + 1이다.
        private struct InventoryRow : INetworkSerializable, IEquatable<InventoryRow>
        {
            public const byte Empty = 0;

            public ulong ClientId;
            public byte Slot0;
            public byte Slot1;
            public byte Slot2;
            public byte Slot3;

            public byte Get(int slot)
            {
                switch (slot)
                {
                    case 0:
                        return Slot0;
                    case 1:
                        return Slot1;
                    case 2:
                        return Slot2;
                    case 3:
                        return Slot3;
                    default:
                        return Empty;
                }
            }

            public void Set(int slot, byte value)
            {
                switch (slot)
                {
                    case 0:
                        Slot0 = value;
                        break;
                    case 1:
                        Slot1 = value;
                        break;
                    case 2:
                        Slot2 = value;
                        break;
                    case 3:
                        Slot3 = value;
                        break;
                }
            }

            public void NetworkSerialize<T>(BufferSerializer<T> serializer)
                where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref Slot0);
                serializer.SerializeValue(ref Slot1);
                serializer.SerializeValue(ref Slot2);
                serializer.SerializeValue(ref Slot3);
            }

            public bool Equals(InventoryRow other)
            {
                return ClientId == other.ClientId
                    && Slot0 == other.Slot0
                    && Slot1 == other.Slot1
                    && Slot2 == other.Slot2
                    && Slot3 == other.Slot3;
            }
        }
    }
}
