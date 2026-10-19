using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public sealed class DoorPoint : MonoBehaviour
    {
        [SerializeField]
        private DoorDirection _direction;

        [SerializeField]
        private GameObject _blocker;

        public DoorDirection Direction => _direction;

        public bool IsConnected { get; private set; }

        public string ConnectedRoomId { get; private set; }

        public void Configure(DoorDirection direction, GameObject blocker)
        {
            _direction = direction;
            _blocker = blocker;
            ClearConnection();
        }

        public void ConnectTo(string roomId)
        {
            IsConnected = true;
            ConnectedRoomId = roomId;

            if (_blocker != null)
            {
                _blocker.SetActive(false);
            }
        }

        public void ClearConnection()
        {
            IsConnected = false;
            ConnectedRoomId = string.Empty;

            if (_blocker != null)
            {
                _blocker.SetActive(true);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = IsConnected ? Color.green : Color.red;
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.15f, 0.2f);
            Gizmos.DrawRay(transform.position + Vector3.up * 0.15f, transform.forward * 1.5f);
        }
    }
}
