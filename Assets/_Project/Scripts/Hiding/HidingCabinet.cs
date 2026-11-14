using System.Collections.Generic;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Hiding
{
    // 플레이어가 걸어 들어가 문을 닫고 숨는 캐비닛. 닫힌 문 콜라이더가 괴물 시야(눈에서 머리까지 Linecast)를 막는다.
    // 쫓기다 숨으면 괴물이 문 앞에서 노려보다 연다. 판정은 MonsterBrain의 전화부스 포위와 같은 흐름이다.
    // 앞(+Z)이 문 쪽이다. 괴물은 앞쪽에 서서 연다.
    public sealed class HidingCabinet : NetworkBehaviour, IInteractable, IHidingSpot
    {
        private static readonly List<HidingCabinet> _all = new List<HidingCabinet>();

        // 문짝은 바깥 모서리(경첩)에 피벗을 둔 Transform이다. 왼쪽은 -, 오른쪽은 + 방향으로 연다.
        [SerializeField]
        private Transform _leftDoor;

        [SerializeField]
        private Transform _rightDoor;

        [SerializeField]
        private float _openAngle = 100f;

        [SerializeField]
        private float _degreesPerSecond = 160f;

        // 숨는 칸의 로컬 범위. 플레이어 발 위치가 이 안이면 숨은 것으로 본다.
        [SerializeField]
        private Vector3 _insideCenter = new Vector3(0f, 0.9f, 0f);

        [SerializeField]
        private Vector3 _insideSize = new Vector3(0.9f, 1.8f, 0.8f);

        [SerializeField]
        private AudioSource _audio;

        [SerializeField]
        private AudioClip _openClip;

        [SerializeField]
        private AudioClip _closeClip;

        private readonly NetworkVariable<bool> _open = new NetworkVariable<bool>();
        private Quaternion _leftClosed;
        private Quaternion _rightClosed;
        private Collider[] _colliders;

        public static IReadOnlyList<HidingCabinet> All => _all;

        public bool IsOpen => _open.Value;

        internal bool HasClearDoorway
        {
            get
            {
                float clearAngle = Mathf.Min(72f, _openAngle - .1f);
                return IsOpen
                    && Quaternion.Angle(_leftClosed, _leftDoor.localRotation) >= clearAngle
                    && Quaternion.Angle(_rightClosed, _rightDoor.localRotation) >= clearAngle;
            }
        }

        public Transform Root => transform;

        // 문이 닫힌 채 다른 사람이 안에 있으면 이름 없이 "누군가 숨어 있음"만 안내하고 밖에서는 열 수 없다
        // (드럼통과 같은 방식, S15P31E107-598). 안에 있는 본인은 그대로 열 수 있다.
        public InteractionInstruction Instruction =>
            new(
                IsOpen ? "interactionCabinetClose" : "interactionCabinetOpen",
                unavailableEntry: IsHidingFrom(LocalPlayer()) ? "interactionCabinetOccupied" : null
            );

        private void Awake()
        {
            _leftClosed = _leftDoor.localRotation;
            _rightClosed = _rightDoor.localRotation;
            _colliders = GetComponentsInChildren<Collider>();
        }

        private void OnEnable()
        {
            _all.Add(this);
            HidingSpots.Register(this);
        }

        private void OnDisable()
        {
            _all.Remove(this);
            HidingSpots.Unregister(this);
        }

        public override void OnNetworkSpawn()
        {
            _leftDoor.localRotation = LeftTarget();
            _rightDoor.localRotation = RightTarget();
            _open.OnValueChanged += OnDoorChanged;
        }

        public override void OnNetworkDespawn()
        {
            _open.OnValueChanged -= OnDoorChanged;
        }

        public bool IsInside(Vector3 position)
        {
            return new Bounds(_insideCenter, _insideSize).Contains(
                transform.InverseTransformPoint(position)
            );
        }

        // 괴물이 문 여는 동작 중에 서버에서 부른다.
        public void OpenByMonster()
        {
            if (IsServer)
            {
                _open.Value = true;
            }
        }

        public bool CanInteract(FirstPersonPlayerController player) =>
            IsSpawned && player != null && !player.IsDead && !IsHidingFrom(player);

        // 문이 닫혀 있고, viewer가 밖에 있으며, 다른 산 사람이 안에 있다. 위치는 모든 피어에 동기화되므로
        // 서버(ToggleRpc의 CanInteract)와 클라이언트(안내)가 같은 답을 낸다.
        private bool IsHidingFrom(FirstPersonPlayerController viewer)
        {
            if (IsOpen || viewer == null || IsInside(viewer.transform.position))
            {
                return false;
            }

            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (
                    target.TryGetComponent(out FirstPersonPlayerController other)
                    && other != viewer
                    && !other.IsDead
                    && IsInside(target.Position)
                )
                {
                    return true;
                }
            }

            return false;
        }

        private FirstPersonPlayerController LocalPlayer()
        {
            NetworkObject local =
                NetworkManager != null ? NetworkManager.LocalClient?.PlayerObject : null;
            return local != null ? local.GetComponent<FirstPersonPlayerController>() : null;
        }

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

            // 대상 고르기는 클라이언트가 했지만 실제 보낸 사람의 손이 닿는지는 서버가 다시 본다.
            Vector3 origin = player.transform.position + Vector3.up;
            if (
                !IsInside(player.transform.position)
                && ClosestDistance(origin) > player.InteractionDistance
            )
            {
                return;
            }

            if (_open.Value)
            {
                foreach (MonsterTarget target in MonsterTarget.Active)
                {
                    if (IsInside(target.Position))
                    {
                        HidingSpots.ReportHidingStarted(target, this);
                    }
                }
            }

            _open.Value = !_open.Value;
        }

        private float ClosestDistance(Vector3 origin)
        {
            float closest = float.MaxValue;
            foreach (Collider collider in _colliders)
            {
                closest = Mathf.Min(
                    closest,
                    Vector3.Distance(origin, collider.ClosestPoint(origin))
                );
            }

            return closest;
        }

        private void OnDoorChanged(bool previous, bool opened)
        {
            AudioClip clip = opened ? _openClip : _closeClip;
            if (_audio != null && clip != null)
            {
                _audio.PlayOneShot(clip);
            }
        }

        private void Update()
        {
            float step = _degreesPerSecond * Time.deltaTime;
            _leftDoor.localRotation = Quaternion.RotateTowards(
                _leftDoor.localRotation,
                LeftTarget(),
                step
            );
            _rightDoor.localRotation = Quaternion.RotateTowards(
                _rightDoor.localRotation,
                RightTarget(),
                step
            );
        }

        private Quaternion LeftTarget()
        {
            return IsOpen ? _leftClosed * Quaternion.Euler(0f, -_openAngle, 0f) : _leftClosed;
        }

        private Quaternion RightTarget()
        {
            return IsOpen ? _rightClosed * Quaternion.Euler(0f, _openAngle, 0f) : _rightClosed;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(_insideCenter, _insideSize);
        }
    }
}
