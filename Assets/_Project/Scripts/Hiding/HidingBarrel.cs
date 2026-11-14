using FactoryEscape.Monster;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Hiding
{
    // 플레이어가 E로 들어가 숨는 드럼통. 들어가면 몸을 통 안에 고정하고 눈을 테두리 바로 아래에 둔 채
    // 뚜껑 틈처럼 가는 띠로만 밖을 본다. 통 충돌체가 괴물 시야(눈에서 머리까지 Linecast)를 막는다.
    // 쫓기다 숨으면 괴물이 앞에서 노려보다 뚜껑을 날리고, 안에 있던 사람은 괴물 앞으로 밀려 나온다.
    // 판정은 캐비닛과 같은 HidingSpots 흐름이다. 앞(+Z)이 괴물이 서고 사람이 나오는 쪽이다.
    public sealed class HidingBarrel : NetworkBehaviour, IInteractable, IHidingSpot
    {
        private const ulong NoOccupant = ulong.MaxValue;

        // 들어갈 때 손이 닿아야 하는 거리 여유. 통 지름이 커서 플레이어 기본 거리에 통 반지름을 더한다.
        private const float ReachMargin = 0.4f;

        private const float LidSettleSharpness = 12f;
        private const float ClosedLidGap = 0.24f;

        [SerializeField]
        private Transform _lid;

        // 통 높이와 반지름(로컬). 생성기가 모델 크기로 채운다.
        [SerializeField]
        private float _height = 1f;

        [SerializeField]
        private float _radius = 0.35f;

        // 눈을 몸통과 닫힌 뚜껑 사이의 틈 높이에 둔다.
        [SerializeField]
        private float _eyeBelowRim = -0.005f;

        [SerializeField]
        private float _pitchLimit = 8f;

        // 엿보는 띠의 화면 높이 비율. 나머지 위아래는 어둡게 가린다.
        [SerializeField, Range(0.05f, 1f)]
        private float _peekBand = 0.35f;

        [SerializeField]
        private AudioSource _audio;

        [SerializeField]
        private AudioClip _enterClip;

        // 괴물이 뚜껑을 날릴 때 모든 피어에서 나는 소리. 안에 있던 사람에게는 놀람 소리를 한 번 더 낸다.
        [SerializeField]
        private AudioClip _lidBurstClip;

        [SerializeField]
        private AudioClip _scareClip;

        [SerializeField]
        private float _lidFlySeconds = 0.35f;

        // 비어 있을 때 뚜껑이 앞쪽으로 밀리고 들린 정도와 기울기. 빈 통만 열려 있어 숨는 통인 것이 보인다.
        [SerializeField]
        private Vector3 _lidAjarOffset = new Vector3(0.06f, 0.04f, 0.14f);

        [SerializeField]
        private float _lidAjarTilt = -9f;

        // 뚜껑 상태를 먼저 둔다. 같은 틱에 바뀌면 선언 순서로 적용되어, 사람이 나올 때 이미 뚜껑이 날아간 것을 안다.
        private readonly NetworkVariable<bool> _lidBlown = new NetworkVariable<bool>();
        private readonly NetworkVariable<ulong> _occupant = new NetworkVariable<ulong>(NoOccupant);

        private Collider[] _colliders;
        private Vector3 _lidClosedPosition;
        private Quaternion _lidClosedRotation;
        private float _lidFlyTime;
        private GameObject _peekOverlay;
        private Transform _hintAnchor;
        private Vector3 _hintAnchorRest;
        private FirstPersonPlayerController _localHidden;

        public bool IsOpen => _occupant.Value == NoOccupant;

        public Transform Root => transform;

        public Vector3 PeekFace => new Vector3(0f, _height - _eyeBelowRim + .023f, _radius + .08f);

        public Vector3 PeekLook => new Vector3(0f, _height - _eyeBelowRim, 0f);

        // 다른 사람이 들어 있으면 이름 없이 "누군가 숨어 있음"만 안내한다. 이때 E는 실행되지 않는다(S15P31E107-596).
        public InteractionInstruction Instruction =>
            new(
                IsLocalOccupant() ? "interactionBarrelExit" : "interactionBarrelHide",
                unavailableEntry: IsOccupiedByOther() ? "interactionBarrelOccupied" : null
            );

        private bool IsOccupiedByOther()
        {
            return IsSpawned && _occupant.Value != NoOccupant && !IsLocalOccupant();
        }

        // 평소에는 앞으로 나온다. 괴물이 뚜껑을 날렸으면 괴물이 앞에 서 있으므로 옆으로 밀려 나온다.
        internal float RimHeight => transform.TransformPoint(Vector3.up * _height).y;

        internal Vector3 EjectionPosition =>
            transform.position + transform.right * (_radius + 0.5f);

        private Vector3 StandPosition =>
            _lidBlown.Value
                ? EjectionPosition
                : transform.position + transform.forward * (_radius + 0.5f);

        private void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>();
            _hintAnchor = transform.Find("HintAnchor");
            if (_hintAnchor != null)
            {
                _hintAnchorRest = _hintAnchor.localPosition;
            }
            if (_lid != null)
            {
                _lidClosedPosition = _lid.localPosition;
                _lidClosedRotation = _lid.localRotation;
            }
        }

        private void OnEnable()
        {
            HidingSpots.Register(this);
        }

        private void OnDisable()
        {
            HidingSpots.Unregister(this);
            HidePeek();
        }

        public override void OnNetworkSpawn()
        {
            _occupant.OnValueChanged += OnOccupantChanged;
            _lidBlown.OnValueChanged += OnLidBlownChanged;
            OnOccupantChanged(NoOccupant, _occupant.Value);
        }

        public override void OnNetworkDespawn()
        {
            _occupant.OnValueChanged -= OnOccupantChanged;
            _lidBlown.OnValueChanged -= OnLidBlownChanged;
            HidePeek();
        }

        public bool IsInside(Vector3 position)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            // 통이 키보다 낮으면 눈을 테두리에 맞춘 몸 기준점이 바닥 아래로 내려가므로 아래쪽을 넉넉히 본다.
            return new Vector2(local.x, local.z).sqrMagnitude <= _radius * _radius
                && local.y >= -2f
                && local.y <= _height + 0.5f;
        }

        internal bool Holds(MonsterTarget target) =>
            _occupant.Value != NoOccupant
            && target.TryGetComponent(out NetworkObject player)
            && player.OwnerClientId == _occupant.Value;

        // 괴물이 노려본 뒤 서버에서 부른다. 뚜껑을 날리고 안에 있던 사람을 괴물 앞으로 내보낸다.
        public void OpenByMonster()
        {
            if (!IsServer || IsOpen)
            {
                return;
            }

            _lidBlown.Value = true;
            _occupant.Value = NoOccupant;
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            if (!IsSpawned || player == null || player.IsDead)
            {
                return false;
            }

            return _occupant.Value == player.OwnerClientId
                || (_occupant.Value == NoOccupant && !player.IsHiding);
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
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                !NetworkManager.ConnectedClients.TryGetValue(sender, out var client)
                || client.PlayerObject == null
                || !client.PlayerObject.TryGetComponent(out FirstPersonPlayerController player)
                || player.IsDead
            )
            {
                return;
            }

            if (_occupant.Value == sender)
            {
                _occupant.Value = NoOccupant;
                return;
            }

            // 대상 고르기는 클라이언트가 했지만 실제 보낸 사람의 손이 닿는지는 서버가 다시 본다.
            Vector3 origin = player.transform.position + Vector3.up;
            if (
                _occupant.Value != NoOccupant
                || ClosestDistance(origin) > player.InteractionDistance + ReachMargin
            )
            {
                return;
            }

            if (player.TryGetComponent(out MonsterTarget target))
            {
                HidingSpots.ReportHidingStarted(target, this);
            }

            _lidBlown.Value = false;
            _occupant.Value = sender;
        }

        private float ClosestDistance(Vector3 origin)
        {
            float closest = float.MaxValue;
            foreach (Collider collider in _colliders)
            {
                if (collider.enabled && !collider.isTrigger)
                {
                    closest = Mathf.Min(
                        closest,
                        Vector3.Distance(origin, collider.ClosestPoint(origin))
                    );
                }
            }

            return closest;
        }

        // 숨은 사람이 죽거나 나가면 자리를 비운다(서버).
        // 안에 숨은 본인에게는 E 나오기 안내가 뚜껑 위(화면 밖)에 뜨지 않게, 보는 방향 띠 안에 띄운다.
        private void LateUpdate()
        {
            if (_localHidden == null || _hintAnchor == null)
            {
                return;
            }

            Transform view = _localHidden.FlashlightAimTransform;
            if (view != null)
            {
                _hintAnchor.position = view.position + view.forward * 0.8f + Vector3.down * 0.25f;
            }
        }

        private void Update()
        {
            AnimateLid();
            if (!IsServer || _occupant.Value == NoOccupant)
            {
                return;
            }

            FirstPersonPlayerController occupant = FindPlayer(_occupant.Value);
            if (occupant == null || occupant.IsDead)
            {
                _occupant.Value = NoOccupant;
            }
        }

        private void OnOccupantChanged(ulong previous, ulong current)
        {
            if (previous != NoOccupant)
            {
                Release(FindPlayer(previous));
            }

            if (current != NoOccupant)
            {
                Hold(FindPlayer(current));
            }
        }

        // 숨은 사람은 다른 피어에게 안 보이게 하고, 본인은 통 안 눈높이로 옮겨 틈으로 본다.
        private void Hold(FirstPersonPlayerController player)
        {
            if (player == null)
            {
                return;
            }

            PlayOneShot(_enterClip);
            if (!player.HasInputAuthority)
            {
                player.SetCharacterVisible(false);
                return;
            }

            Vector3 eye = transform.TransformPoint(PeekLook);
            player.BeginHiding(eye, _pitchLimit, GetComponent<Collider>());
            ShowPeek();
            _localHidden = player;
        }

        private void Release(FirstPersonPlayerController player)
        {
            if (player == null)
            {
                return;
            }

            if (!player.HasInputAuthority)
            {
                if (!player.IsDead)
                {
                    player.SetCharacterVisible(true);
                }

                return;
            }

            HidePeek();
            _localHidden = null;
            if (_hintAnchor != null)
            {
                _hintAnchor.localPosition = _hintAnchorRest;
            }

            player.EndHiding(StandPosition);
            if (!_lidBlown.Value)
            {
                PlayOneShot(_enterClip);
                return;
            }

            // 뚜껑이 날아가 밀려 나온 사람에게만 귀 바로 옆에서 놀람 소리를 한 번 더 낸다.
            if (_scareClip != null)
            {
                AudioSource.PlayClipAtPoint(
                    _scareClip,
                    player.transform.position + Vector3.up * 1.6f
                );
            }
        }

        private void OnLidBlownChanged(bool previous, bool blown)
        {
            if (!blown)
            {
                return;
            }

            _lidFlyTime = 0f;
            PlayOneShot(_lidBurstClip);
        }

        // 빈 통은 뚜껑이 옆으로 조금 밀려 비뚤게 열려 있어 들어갈 수 있는 통인 것을 알린다. 사람이 들어가면 닫힌다.
        // 날린 뚜껑은 앞으로 튀어 바닥에 떨어진다. 다음 사람이 들어가면 제자리로 돌아온다.
        private void AnimateLid()
        {
            if (_lid == null)
            {
                return;
            }

            if (!_lidBlown.Value)
            {
                bool ajar = _occupant.Value == NoOccupant;
                Vector3 rest =
                    _lidClosedPosition + (ajar ? _lidAjarOffset : Vector3.up * ClosedLidGap);
                Quaternion tilt = ajar
                    ? _lidClosedRotation * Quaternion.Euler(_lidAjarTilt, 0f, 0f)
                    : _lidClosedRotation;
                float blend = 1f - Mathf.Exp(-LidSettleSharpness * Time.deltaTime);
                _lid.localPosition = Vector3.Lerp(_lid.localPosition, rest, blend);
                _lid.localRotation = Quaternion.Slerp(_lid.localRotation, tilt, blend);
                return;
            }

            _lidFlyTime += Time.deltaTime;
            float t = Mathf.Clamp01(_lidFlyTime / Mathf.Max(0.01f, _lidFlySeconds));
            Vector3 landed = new Vector3(0f, 0.03f, _radius * 2.2f);
            Vector3 position = Vector3.Lerp(_lidClosedPosition, landed, t);
            position.y += Mathf.Sin(t * Mathf.PI) * 0.6f;
            _lid.localPosition = position;
            _lid.localRotation = _lidClosedRotation * Quaternion.Euler(t * 160f, 0f, t * 25f);
        }

        private void HidePeek()
        {
            if (_peekOverlay != null)
            {
                Destroy(_peekOverlay);
                _peekOverlay = null;
            }
        }

        // 위아래를 어둡게 가리고 가운데 가는 띠만 남겨 뚜껑 틈으로 엿보는 느낌을 낸다. HUD보다 아래에 그린다.
        private void ShowPeek()
        {
            if (_peekOverlay != null)
            {
                return;
            }

            _peekOverlay = new GameObject("BarrelPeekOverlay");
            var canvas = _peekOverlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50;
            float edge = (1f - _peekBand) * 0.5f;
            AddBand(_peekOverlay.transform, "Top", new Vector2(0f, 1f - edge), Vector2.one);
            AddBand(_peekOverlay.transform, "Bottom", Vector2.zero, new Vector2(1f, edge));
        }

        private static void AddBand(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var band = new GameObject(name, typeof(RectTransform), typeof(Image));
            band.transform.SetParent(parent, false);
            var rect = (RectTransform)band.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = band.GetComponent<Image>();
            image.color = new Color(0.01f, 0.01f, 0.012f, 0.97f);
            image.raycastTarget = false;
        }

        private void PlayOneShot(AudioClip clip)
        {
            if (_audio != null && clip != null)
            {
                _audio.PlayOneShot(clip);
            }
        }

        private bool IsLocalOccupant()
        {
            return NetworkManager != null
                && _occupant.Value != NoOccupant
                && _occupant.Value == NetworkManager.LocalClientId;
        }

        private static FirstPersonPlayerController FindPlayer(ulong clientId)
        {
            foreach (
                FirstPersonPlayerController player in FindObjectsByType<FirstPersonPlayerController>(
                    FindObjectsSortMode.None
                )
            )
            {
                if (player.IsSpawned && player.OwnerClientId == clientId)
                {
                    return player;
                }
            }

            return null;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(
                new Vector3(0f, _height / 2f, 0f),
                new Vector3(_radius * 2f, _height, _radius * 2f)
            );
        }
    }
}
