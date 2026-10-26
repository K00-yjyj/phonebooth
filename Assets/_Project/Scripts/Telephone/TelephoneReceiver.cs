using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    // The existing server-owned holder drives this presentation on every peer.
    [DefaultExecutionOrder(100)]
    public sealed class TelephoneReceiver : MonoBehaviour
    {
        [SerializeField]
        private TelephoneBooth _booth;

        [SerializeField]
        private Transform _receiver;

        [SerializeField]
        private Transform _socket;

        [SerializeField]
        private Transform _grip;

        [SerializeField]
        private Transform _earpiece;

        [SerializeField]
        private Transform _cordStart;

        [SerializeField]
        private Transform _cordGuide;

        [SerializeField]
        private Transform _cordEnd;

        [SerializeField]
        private GameObject _restCord;

        [SerializeField]
        private LineRenderer _liveCord;

        private const int CordSegments = 160;
        private readonly Vector3[] _points = new Vector3[CordSegments];
        private ulong _holder = TelephoneBooth.NoClient;
        private Transform _anchor;
        private bool _local;
        private bool _hand;
        private TelephoneCallPose _callPose;
        private Vector3 _restScale = Vector3.one;

        private void Awake()
        {
            _restScale = _receiver.localScale;
        }

        private void LateUpdate()
        {
            if (!_booth.IsSpawned || _booth.Holder == TelephoneBooth.NoClient)
            {
                Dock();
                return;
            }

            if (_holder != _booth.Holder || _anchor == null)
            {
                BindHolder();
            }

            if (_anchor == null)
            {
                return;
            }

            _restCord.SetActive(false);
            // The local player holds the receiver beside their ear, outside their view.
            // Each peer has its own visual, so observers still see the full handset and cord.
            _receiver.gameObject.SetActive(!_local);
            _liveCord.enabled = !_local;
            _receiver.localScale = _restScale;
            if (_local)
            {
                return;
            }
            if (_callPose != null)
            {
                _callPose.AlignReceiver();
            }
            else if (_hand)
            {
                _receiver.rotation = _anchor.rotation * Quaternion.Inverse(_grip.localRotation);
                _receiver.position += _anchor.position - _grip.position;
            }
            else
            {
                _receiver.SetPositionAndRotation(
                    _anchor.TransformPoint(new Vector3(0.2f, 1.45f, 0.2f)),
                    _anchor.rotation * Quaternion.Euler(0f, 0f, -12f)
                );
            }

            UpdateCord();
        }

        private void BindHolder()
        {
            ReleaseCallPose();
            _holder = _booth.Holder;
            _anchor = null;
            _receiver.localScale = _restScale;
            _hand = false;
            var network = _booth.NetworkManager;
            NetworkObject player = null;
            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsPlayerObject && spawned.OwnerClientId == _holder)
                {
                    player = spawned;
                    break;
                }
            }
            if (player == null)
            {
                return;
            }

            _local = _holder == network.LocalClientId;
            if (_local)
            {
                _anchor = player.transform;
                return;
            }

            var animator = player.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                _anchor = animator.GetBoneTransform(HumanBodyBones.RightHand);
                _hand = _anchor != null;
                var pose = animator.GetComponent<TelephoneCallPose>();
                if (pose == null)
                {
                    pose = animator.gameObject.AddComponent<TelephoneCallPose>();
                }
                if (pose.BeginHold(_receiver, _grip, _earpiece))
                {
                    _callPose = pose;
                }
            }

            if (_anchor == null)
            {
                _anchor = player.transform;
            }
        }

        private void Dock()
        {
            ReleaseCallPose();
            _holder = TelephoneBooth.NoClient;
            _anchor = null;
            _receiver.gameObject.SetActive(true);
            _receiver.localScale = _restScale;
            _receiver.SetPositionAndRotation(_socket.position, _socket.rotation);
            _restCord.SetActive(true);
            _liveCord.enabled = false;
        }

        private void ReleaseCallPose()
        {
            if (_callPose != null)
            {
                _callPose.EndHold(_receiver);
                _callPose = null;
            }
        }

        private void UpdateCord()
        {
            Vector3 start = _cordGuide.position;
            Vector3 end = _cordEnd.position;
            Vector3 direction = (end - start).normalized;
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            if (side.sqrMagnitude < 0.001f)
            {
                side = Vector3.Cross(direction, Vector3.right);
            }

            side.Normalize();
            Vector3 other = Vector3.Cross(direction, side).normalized;
            for (int i = 0; i < CordSegments; i++)
            {
                float t = i / (float)(CordSegments - 1);
                if (t < 0.12f)
                {
                    _points[i] = Vector3.Lerp(_cordStart.position, start, t / 0.12f);
                    continue;
                }

                t = (t - 0.12f) / 0.88f;
                float fade = Mathf.Sin(t * Mathf.PI);
                float angle = t * Mathf.PI * 64f;
                _points[i] =
                    Vector3.Lerp(start, end, t)
                    + Vector3.down * (0.8f * t * (1f - t))
                    + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * (0.009f * fade);
            }

            _liveCord.SetPositions(_points);
        }

        private void OnDisable()
        {
            if (_receiver != null && _socket != null)
            {
                Dock();
            }
        }
    }
}
