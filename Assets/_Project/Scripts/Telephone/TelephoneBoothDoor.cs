using FactoryEscape.Audio;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneBoothDoor : NetworkBehaviour, IInteractable
    {
        [SerializeField]
        private Transform _openPose;

        [SerializeField]
        private Collider _collider;

        [SerializeField]
        private float _degreesPerSecond = 110f;

        [SerializeField]
        private AudioSource _doorAudio;

        [SerializeField]
        private AudioClip _openClip;

        [SerializeField]
        private AudioClip _closingHingeClip;

        [SerializeField]
        private AudioClip _closeClip;

        private readonly NetworkVariable<bool> _open = new NetworkVariable<bool>();
        private TelephoneBooth _booth;
        private Quaternion _closedRotation;
        private Quaternion _openedRotation;
        private bool _closeSoundPending;

        public bool IsOpen => _open.Value;
        public InteractionInstruction Instruction =>
            new(IsOpen ? "interactionBoothDoorClose" : "interactionBoothDoorOpen");

        private void Awake()
        {
            _booth = GetComponentInParent<TelephoneBooth>();
            _closedRotation = transform.localRotation;
            _openedRotation = Quaternion.Inverse(transform.parent.rotation) * _openPose.rotation;
        }

        public override void OnNetworkSpawn()
        {
            transform.localRotation = IsOpen ? _openedRotation : _closedRotation;
            _closeSoundPending = false;
            _open.OnValueChanged += OnDoorStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            _open.OnValueChanged -= OnDoorStateChanged;
            _closeSoundPending = false;
            _doorAudio.Stop();
        }

        private void OnDoorStateChanged(bool previous, bool opened)
        {
            _doorAudio.Stop();
            _closeSoundPending = !opened;
            _doorAudio.clip = opened ? _openClip : _closingHingeClip;
            UpdateDoorAudioMute();
            _doorAudio.Play();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation,
                IsOpen ? _openedRotation : _closedRotation,
                _degreesPerSecond * Time.deltaTime
            );

            // The latch sounds at contact, not when the closing swing starts.
            if (
                _closeSoundPending
                && Quaternion.Angle(transform.localRotation, _closedRotation) < 0.1f
            )
            {
                _closeSoundPending = false;
                _doorAudio.Stop();
                UpdateDoorAudioMute();
                _doorAudio.PlayOneShot(_closeClip);
            }
            else if (
                IsOpen
                && _doorAudio.isPlaying
                && Quaternion.Angle(transform.localRotation, _openedRotation) < 0.1f
            )
            {
                _doorAudio.Stop();
            }
        }

        private void LateUpdate()
        {
            if (IsSpawned && _doorAudio.isPlaying)
            {
                UpdateDoorAudioMute();
            }
        }

        private void UpdateDoorAudioMute()
        {
            var listener = ActiveAudioListener.Current;
            if (listener == null)
            {
                _doorAudio.mute = true;
                return;
            }

            Vector3 listenerPosition = listener.transform.position;
            float range = _doorAudio.maxDistance;
            // Logarithmic rolloff leaves the sound audible beyond Max Distance.
            _doorAudio.mute =
                (listenerPosition - _doorAudio.transform.position).sqrMagnitude > range * range
                || !_booth.IsOnSameFloor(listenerPosition);
        }

        // 괴물이 문 여는 동작 중에 서버에서 부른다. 열림은 NetworkVariable로 모든 피어에 퍼진다.
        public void OpenByMonster()
        {
            if (IsServer)
            {
                _open.Value = true;
            }
        }

        public bool CanInteract(FirstPersonPlayerController player) =>
            IsSpawned && player != null && !player.IsDead;

        public void Interact(FirstPersonPlayerController player)
        {
            if (CanInteract(player))
            {
                ToggleRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void ToggleRpc(RpcParams rpcParams = default)
        {
            if (
                !NetworkManager.ConnectedClients.TryGetValue(
                    rpcParams.Receive.SenderClientId,
                    out var client
                )
                || client.PlayerObject == null
                || !client.PlayerObject.TryGetComponent(out FirstPersonPlayerController player)
                || !CanInteract(player)
            )
            {
                return;
            }

            // Client targeting handles aim/occlusion; the server still checks the real sender's reach.
            Vector3 origin = player.transform.position + Vector3.up;
            if (
                Vector3.Distance(origin, _collider.ClosestPoint(origin))
                > player.InteractionDistance
            )
            {
                return;
            }

            _open.Value = !_open.Value;
        }
    }
}
