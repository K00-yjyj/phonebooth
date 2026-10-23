using FactoryEscape.Monster;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Exploration
{
    // The server records visits; only each map's owner receives its contents.
    public sealed class PlayerExploration : NetworkBehaviour
    {
        private NetworkList<int> _visitedRooms;
        private NetworkList<int> _knownRooms;
        private readonly NetworkVariable<int> _syncCount = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Owner,
            NetworkVariableWritePermission.Server
        );
        private readonly NetworkVariable<bool> _pdaRaised = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
        private PdaMapSource _map;
        private MonsterTarget _target;
        private float _nextVisit;

        public int SyncCount => _syncCount.Value;
        public int KnownRoomCount => _knownRooms.Count;
        public bool IsPdaRaised => _pdaRaised.Value;

        public void SetPdaRaised(bool raised)
        {
            if (IsSpawned && IsOwner)
            {
                SetPdaRaisedRpc(raised);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetPdaRaisedRpc(bool raised)
        {
            _pdaRaised.Value = raised && (_target == null || _target.IsAlive);
        }

        private void Awake()
        {
            _visitedRooms = new NetworkList<int>(null, NetworkVariableReadPermission.Owner);
            _knownRooms = new NetworkList<int>(null, NetworkVariableReadPermission.Owner);
            _target = GetComponent<MonsterTarget>();
        }

        public bool Knows(int room)
        {
            return _knownRooms.Contains(room);
        }

        public bool Visited(int room)
        {
            return _visitedRooms.Contains(room);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.unscaledTime < _nextVisit)
            {
                return;
            }

            _nextVisit = Time.unscaledTime + 0.2f;
            if (_target != null && !_target.IsAlive)
            {
                _pdaRaised.Value = false;
                return;
            }
            RecordCurrentRoom();
        }

        // Only the server's validated physical receiver interaction exchanges maps.
        internal void SyncAtBooth(TelephoneBooth booth)
        {
            if (
                !IsServer
                || !IsSpawned
                || booth == null
                || !booth.IsSpawned
                || booth.Holder != OwnerClientId
                || !booth.CanAccessMap(OwnerClientId)
            )
            {
                return;
            }
            RecordCurrentRoom();
            TelephoneBooth.RegisterMap(_knownRooms);
            TelephoneBooth.DownloadMap(_knownRooms);
            _syncCount.Value++;
        }

        private void RecordCurrentRoom()
        {
            if (_map == null)
            {
                _map = FindFirstObjectByType<PdaMapSource>();
                if (_map == null)
                {
                    _map = new GameObject("ExplorationMap").AddComponent<PdaMapSource>();
                }
            }

            _map.RefreshLayout();
            int floor = Mathf.FloorToInt((transform.position.y + 0.5f) / 9f);
            var position = new Vector2(transform.position.x, transform.position.z);
            for (int index = 0; index < _map.Rooms.Count; index++)
            {
                var room = _map.Rooms[index];
                if (room.Floor == floor && room.Area.Contains(position))
                {
                    AddOnce(_visitedRooms, index);
                    AddOnce(_knownRooms, index);
                }
            }
        }

        private static void AddOnce(NetworkList<int> rooms, int room)
        {
            if (!rooms.Contains(room))
            {
                rooms.Add(room);
            }
        }
    }
}
