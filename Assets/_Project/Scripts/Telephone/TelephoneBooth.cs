using System;
using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Exploration;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Voice;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    public enum BoothState : byte
    {
        Idle, // 수화기가 걸려 있음
        OffHook, // 누가 수화기를 들고 있음. 이때 전화기에서 발신할 수 있다
        Dialing, // 건 쪽. 상대 부스 벨이 울리는 중
        Ringing, // 받는 쪽. 벨이 울리는 중
        InCall, // 통화 연결됨
        Busy, // 상대가 통화 중이라 통화 중 신호만 들림
    }

    // 전화부스 하나. 상태는 서버가 정해 모두에게 동기화하고, 통화가 연결되면 VoiceChannelState로 두 사람 음성을 잇는다.
    // E키(IInteractable)로 수화기를 들고 내려놓는다. 발신 UI는 RequestDial을 사용한다.
    public class TelephoneBooth : NetworkBehaviour, IInteractable
    {
        public const ulong NoClient = ulong.MaxValue;
        public const ulong AllBroadcastFloors = ulong.MaxValue;
        private const int BroadcastDeathSeconds = 10;

        private const float RingSeconds = 30f;
        private const float RingNoiseInterval = 2f;
        private const float BusySeconds = 3f;

        private static readonly List<TelephoneBooth> _all = new List<TelephoneBooth>();

        // Server-only team archive. Every booth accesses the same uploaded snapshot union.
        private static readonly HashSet<int> _registeredMap = new HashSet<int>();
        private static readonly Color _idleColor = new Color(0.25f, 0.25f, 0.25f);
        private static readonly Color _ringColor = new Color(1f, 0.1f, 0.05f);
        private static readonly Color _callColor = new Color(0.1f, 1f, 0.2f);

        [SerializeField]
        private MonsterSettings _monsterSettings;

        // 부스 로컬 좌표의 내부 공간. 플레이어 발 위치가 문턱 안에 들어와야 사용할 수 있다.
        [SerializeField]
        private Bounds _useBounds = new Bounds(
            new Vector3(0f, 1.2f, 0.0455f),
            new Vector3(0.96f, 2.16f, 0.88f)
        );

        [SerializeField]
        private Renderer _lamp;

        // 걸려 있는 수화기 모델. 누가 들고 있으면 숨긴다.
        [SerializeField]
        private GameObject _handset;

        [SerializeField]
        private TelephoneReceiver _receiverPresentation;

        // 벨: 부스 위치에서 3D로 울린다.
        [SerializeField]
        private AudioSource _bell;

        // 수화기 소리(연결음·통화 중 신호): 수화기를 든 사람에게만 2D로 들린다.
        [SerializeField]
        private AudioSource _earpiece;

        [SerializeField]
        private AudioClip _bellClip;

        [SerializeField]
        private AudioClip _outgoingHumClip;

        [SerializeField]
        private AudioClip _ringbackClip;

        [SerializeField]
        private AudioSource _dialButtonAudio;

        [SerializeField]
        private AudioClip _dialButtonClip;

        [SerializeField]
        private AudioClip _handsetUpClip;

        [SerializeField]
        private AudioClip _handsetDownClip;

        [SerializeField, Min(0f)]
        private float _handsetDownGain = 4f;

        [SerializeField]
        private AudioClip _callConnectClip;

        [SerializeField]
        private AudioClip _callDisconnectClip;

        [SerializeField]
        private AudioClip _missedCallClip;

        private readonly NetworkVariable<BoothState> _state = new NetworkVariable<BoothState>();
        private readonly NetworkVariable<ulong> _holder = new NetworkVariable<ulong>(NoClient);
        private readonly NetworkVariable<NetworkObjectReference> _peer =
            new NetworkVariable<NetworkObjectReference>();
        private readonly NetworkVariable<ulong> _broadcastFloors = new NetworkVariable<ulong>();
        private readonly NetworkVariable<uint> _broadcastSession = new NetworkVariable<uint>();
        private readonly NetworkVariable<ulong> _broadcastSpeaker = new NetworkVariable<ulong>(
            NoClient
        );
        private readonly NetworkVariable<double> _broadcastDeadline = new NetworkVariable<double>();
        private TelephoneBroadcastAudio _broadcastAudio;

        internal static event Action BroadcastRoutingChanged;

        // 받지 못한 마지막 전화를 건 부스. 이 부스에서 걸거나 통화가 연결되거나 새 벨이 오면 지운다.
        // 수화기만 드는 건 지우지 않아서 지도에서 걸어온 부스를 보고 바로 다시 걸 수 있다.
        private readonly NetworkVariable<NetworkObjectReference> _missedFrom =
            new NetworkVariable<NetworkObjectReference>();

        private MaterialPropertyBlock _lampBlock;
        private float _ringStartedAt;
        private float _nextRingNoise;
        private float _busyUntil;
        private AudioSource _boothOneShot;
        private AudioSource _earpieceOneShot;
        private BoothState _lastPresentedState;
        private ulong _lastPresentedHolder = NoClient;
        private bool _presentationInitialized;

        public static IReadOnlyList<TelephoneBooth> All => _all;

        public BoothState State => _state.Value;
        public ulong Holder => _holder.Value;
        public bool NeedsBattery => Missions.TelephoneBatteryMission.ForBooth(this) != null;
        public int Floor => _monsterSettings.FloorOf(transform.position);
        public bool IsBroadcasting =>
            IsSpawned
            && BroadcastFloors != 0
            && (
                _broadcastDeadline.Value == 0d
                || NetworkManager.ServerTime.Time < _broadcastDeadline.Value
            );
        public ulong BroadcastFloors => _broadcastFloors.Value;

        public TelephoneBooth Peer =>
            _peer.Value.TryGet(out var peer) ? peer.GetComponent<TelephoneBooth>() : null;

        public TelephoneBooth MissedFrom =>
            _missedFrom.Value.TryGet(out var caller) ? caller.GetComponent<TelephoneBooth>() : null;

        public bool HasMissedCall => MissedFrom != null;

        internal bool IsOnSameFloor(Vector3 position) =>
            Floor == _monsterSettings.FloorOf(position);

        public override void OnNetworkSpawn()
        {
            if (IsServer && _all.Count == 0)
            {
                _registeredMap.Clear();
            }
            _all.Add(this);
            _lampBlock = new MaterialPropertyBlock();
            if (_boothOneShot == null)
            {
                _boothOneShot = CreateEffectsSource("BoothOneShotAudio", _bell);
                _earpieceOneShot = CreateEffectsSource("EarpieceOneShotAudio", _earpiece);
            }
            _presentationInitialized = false;
            // 부스 자리는 방장이 시간제한 미션 옆으로 옮기지만 참가자 맵의 표시는 옛 자리에 남는다. 그래서 부스 근처만이 아니라 전부 숨긴다.
            SpawnMarkers.HideAll("TelephoneSpawnPoint");
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
            StopBroadcastAudio();
            if (IsServer && _broadcastSpeaker.Value != NoClient)
            {
                BroadcastRoutingChanged?.Invoke();
            }
            if (IsServer && _all.Count == 0)
            {
                _registeredMap.Clear();
            }
        }

        public bool CanAccessMap(ulong clientId)
        {
            return IsSpawned && CanUse(clientId);
        }

        internal static TelephoneBooth BroadcastBy(ulong clientId)
        {
            foreach (var booth in _all)
            {
                if (
                    booth.Holder == clientId
                    && booth.IsBroadcasting
                    && booth._broadcastDeadline.Value == 0d
                )
                {
                    return booth;
                }
            }
            return null;
        }

        internal static ulong BroadcastFloorMask(int floor) => (uint)floor < 64 ? 1UL << floor : 0;

        private static bool HasBroadcastFloors(ulong floors)
        {
            if (floors == AllBroadcastFloors)
            {
                return true;
            }

            ulong available = 0;
            foreach (var booth in _all)
            {
                available |= BroadcastFloorMask(booth.Floor);
            }
            return (floors & available) == floors;
        }

        internal ulong BusyBroadcastFloors
        {
            get
            {
                ulong busy = 0;
                foreach (var booth in _all)
                {
                    if (booth != this && booth.IsBroadcasting)
                    {
                        busy |= booth.BroadcastFloors;
                    }
                }
                return busy;
            }
        }

        public void RequestBroadcast(ulong floors)
        {
            if (IsSpawned && Holder == NetworkManager.LocalClientId && State == BoothState.OffHook)
            {
                StartBroadcastRpc(floors);
            }
        }

        public void RequestStopBroadcast()
        {
            if (IsBroadcasting && Holder == NetworkManager.LocalClientId)
            {
                StopBroadcastRpc(_broadcastSession.Value);
            }
        }

        [Rpc(SendTo.Server)]
        private void StartBroadcastRpc(ulong floors, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                sender != Holder
                || State != BoothState.OffHook
                || BroadcastFloors != 0
                || NeedsBattery
                || !CanUse(sender)
                || floors == 0
                || !HasBroadcastFloors(floors)
                || (floors & BusyBroadcastFloors) != 0
            )
            {
                return;
            }

            _broadcastSession.Value++;
            _broadcastSpeaker.Value = sender;
            _broadcastFloors.Value = floors;
            BroadcastRoutingChanged?.Invoke();
        }

        [Rpc(SendTo.Server)]
        private void StopBroadcastRpc(uint session, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == Holder && session == _broadcastSession.Value)
            {
                StopBroadcast();
            }
        }

        private void StopBroadcast()
        {
            if (BroadcastFloors == 0)
            {
                return;
            }

            _broadcastDeadline.Value = 0d;
            _broadcastFloors.Value = 0;
            _broadcastSpeaker.Value = NoClient;
            BroadcastRoutingChanged?.Invoke();
        }

        internal void SendBroadcastFrame(byte[] samples, long timestamp)
        {
            RelayBroadcastFrameRpc(_broadcastSession.Value, samples, timestamp);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void RelayBroadcastFrameRpc(
            uint session,
            byte[] samples,
            long timestamp,
            RpcParams rpcParams = default
        )
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (
                sender != Holder
                || session != _broadcastSession.Value
                || _broadcastDeadline.Value != 0d
                || !IsBroadcasting
                || NeedsBattery
                || !CanUse(sender)
                || samples == null
                || samples.Length == 0
                || samples.Length > TelephoneBroadcastAudio.MaxPacketSize
            )
            {
                return;
            }

            // 외부 관전자(S15P31E107-617)는 캐릭터가 없어 서버가 층을 모른다. 프레임을 보내고 관전자 화면이 카메라 층으로 판정한다.
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (
                    client.ClientId != sender
                    && (
                        IsBroadcastListener(client.PlayerObject)
                        || SpectatorSlot.IsSpectator(client.ClientId)
                    )
                )
                {
                    ReceiveBroadcastFrameRpc(
                        session,
                        samples,
                        timestamp,
                        RpcTarget.Single(client.ClientId, RpcTargetUse.Temp)
                    );
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable, RequireOwnership = true)]
        private void ReceiveBroadcastFrameRpc(
            uint session,
            byte[] samples,
            long timestamp,
            RpcParams rpcParams = default
        )
        {
            if (
                rpcParams.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId
                || session != _broadcastSession.Value
                || !CanHearBroadcast()
            )
            {
                return;
            }

            BroadcastOutput().Feed(_broadcastSpeaker.Value, samples, timestamp);
        }

        private bool IsBroadcastListener(NetworkObject viewer)
        {
            var channels = VoiceChannelState.Instance;
            var player = channels != null ? channels.BroadcastListener(viewer) : viewer;
            if (
                player == null
                || player.OwnerClientId == _broadcastSpeaker.Value
                || !player.TryGetComponent(out MonsterTarget target)
                || !target.IsAlive
            )
            {
                return false;
            }

            int floor = _monsterSettings.FloorOf(player.transform.position);
            return (BroadcastFloors & BroadcastFloorMask(floor)) != 0;
        }

        private bool CanHearBroadcast()
        {
            // 외부 관전자는 관전 카메라가 있는 층이 방송 층이면 생존자처럼 듣는다(층 규칙은 그대로).
            var observer = SpectatorSlot.IsLocalSpectator ? SpectatorObserver.Current : null;
            if (observer != null)
            {
                int floor = _monsterSettings.FloorOf(observer.HearingPosition);
                return IsBroadcasting && (BroadcastFloors & BroadcastFloorMask(floor)) != 0;
            }

            return IsBroadcasting && IsBroadcastListener(NetworkManager.LocalClient?.PlayerObject);
        }

        private TelephoneBroadcastAudio BroadcastOutput()
        {
            if (_broadcastAudio != null && _broadcastAudio.Session != _broadcastSession.Value)
            {
                StopBroadcastAudio();
            }
            return _broadcastAudio ??= new TelephoneBroadcastAudio(
                transform,
                _broadcastSession.Value
            );
        }

        private void UpdateBroadcastAudio()
        {
            if (_broadcastAudio != null && _broadcastAudio.Session != _broadcastSession.Value)
            {
                StopBroadcastAudio();
            }
            if (_broadcastAudio == null && _broadcastDeadline.Value == 0d)
            {
                return;
            }
            if (!CanHearBroadcast())
            {
                StopBroadcastAudio();
                return;
            }
            if (
                _broadcastDeadline.Value > 0d
                && (_broadcastAudio == null || !_broadcastAudio.DeathHandled)
            )
            {
                float elapsed = (float)(
                    NetworkManager.ServerTime.Time
                    - (_broadcastDeadline.Value - BroadcastDeathSeconds)
                );
                if (elapsed < PlayerSfx.DeathSoundDuration)
                {
                    foreach (var spawned in NetworkManager.SpawnManager.SpawnedObjectsList)
                    {
                        if (
                            spawned.IsPlayerObject
                            && spawned.OwnerClientId == _broadcastSpeaker.Value
                            && spawned.TryGetComponent(out PlayerSfx sfx)
                        )
                        {
                            BroadcastOutput().PlayDeath(sfx, elapsed, _broadcastSpeaker.Value);
                            break;
                        }
                    }
                }
            }
            _broadcastAudio?.UpdateVolume();
        }

        private void StopBroadcastAudio()
        {
            _broadcastAudio?.Dispose();
            _broadcastAudio = null;
        }

        internal static void RegisterMap(NetworkList<int> rooms)
        {
            for (int index = 0; index < rooms.Count; index++)
            {
                _registeredMap.Add(rooms[index]);
            }
        }

        internal static void DownloadMap(NetworkList<int> rooms)
        {
            foreach (int room in _registeredMap)
            {
                if (!rooms.Contains(room))
                {
                    rooms.Add(room);
                }
            }
        }

        public FactoryEscape.UI.InteractionInstruction Instruction
        {
            get
            {
                var repair = Missions.TelephoneBatteryMission.ForBooth(this);
                if (repair != null)
                {
                    return repair.Instruction;
                }
                if (_holder.Value != NoClient)
                {
                    return new("interactionBoothHangUp");
                }
                if (State == BoothState.Ringing)
                {
                    return new("interactionBoothAnswer");
                }
                return new(HasMissedCall ? "interactionBoothMissed" : "interactionBoothSync");
            }
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            var repair = Missions.TelephoneBatteryMission.ForBooth(this);
            if (repair != null)
            {
                return repair.CanInteract(player);
            }
            return IsSpawned
                && player != null
                && !player.IsDead
                && (
                    _holder.Value == player.OwnerClientId
                    || (
                        _holder.Value == NoClient
                        && !IsBroadcasting
                        && IsInside(player.transform.position)
                    )
                );
        }

        public void Interact(FirstPersonPlayerController player)
        {
            var repair = Missions.TelephoneBatteryMission.ForBooth(this);
            if (repair != null)
            {
                repair.Interact(player);
                return;
            }
            if (!CanInteract(player))
            {
                return;
            }

            ToggleReceiverRpc();
        }

        // 발신 UI가 부른다. 이 부스 수화기를 든 사람만 걸 수 있고, 서버가 다시 확인한다.
        public void RequestDial(TelephoneBooth target)
        {
            if (
                !IsSpawned
                || NeedsBattery
                || target == null
                || !target.IsSpawned
                || target == this
                || _holder.Value != NetworkManager.LocalClientId
                || _state.Value != BoothState.OffHook
                || IsBroadcasting
                || !CanUse(NetworkManager.LocalClientId)
            )
            {
                return;
            }

            PlayLoop(_earpiece, null);
            PlayOneShot(_dialButtonAudio, _dialButtonClip);
            DialRpc(target.NetworkObject);
        }

        [Rpc(SendTo.Server)]
        private void ToggleReceiverRpc(RpcParams rpcParams = default)
        {
            if (NeedsBattery)
            {
                return;
            }
            ulong sender = rpcParams.Receive.SenderClientId;
            if (_holder.Value == sender)
            {
                HangUp();
                return;
            }

            if (_holder.Value != NoClient || IsBroadcasting || !CanUse(sender))
            {
                return;
            }

            _holder.Value = sender;
            var player = NetworkManager.ConnectedClients[sender].PlayerObject;
            if (player.TryGetComponent(out PlayerExploration exploration))
            {
                exploration.SyncAtBooth(this);
            }
            if (_state.Value == BoothState.Ringing)
            {
                Connect();
            }
            else
            {
                _state.Value = BoothState.OffHook;
            }
        }

        [Rpc(SendTo.Server)]
        private void DialRpc(NetworkObjectReference targetReference, RpcParams rpcParams = default)
        {
            if (
                NeedsBattery
                || rpcParams.Receive.SenderClientId != _holder.Value
                || !CanUse(rpcParams.Receive.SenderClientId)
                || _state.Value != BoothState.OffHook
                || IsBroadcasting
                || !targetReference.TryGet(out var targetObject)
                || !targetObject.TryGetComponent(out TelephoneBooth target)
                || target == this
            )
            {
                return;
            }

            // 상대 부스를 누가 쓰고 있거나 벨이 울리는 중이면 연결하지 않고 통화 중 신호만 낸다.
            if (
                target._state.Value != BoothState.Idle
                || target.IsBroadcasting
                || Missions.TelephoneBatteryMission.ForBooth(target) != null
            )
            {
                _state.Value = BoothState.Busy;
                _busyUntil = Time.time + BusySeconds;
                return;
            }

            _peer.Value = target.NetworkObject;
            target._peer.Value = NetworkObject;
            _missedFrom.Value = default;
            target._missedFrom.Value = default;
            _state.Value = BoothState.Dialing;
            target._state.Value = BoothState.Ringing;
            target._ringStartedAt = Time.time;
            target._nextRingNoise = Time.time;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                UpdateServer();
            }

            UpdateBroadcastAudio();
            UpdatePresentation();
        }

        private void UpdateServer()
        {
            if (_holder.Value != NoClient && (NeedsBattery || !CanUse(_holder.Value)))
            {
                bool diedWhileBroadcasting =
                    IsBroadcasting
                    && !NeedsBattery
                    && NetworkManager.ConnectedClients.TryGetValue(Holder, out var client)
                    && client.PlayerObject != null
                    && client.PlayerObject.TryGetComponent(out MonsterTarget target)
                    && !target.IsAlive;
                if (diedWhileBroadcasting)
                {
                    _broadcastDeadline.Value =
                        NetworkManager.ServerTime.Time + BroadcastDeathSeconds;
                }
                HangUp(diedWhileBroadcasting);
                if (diedWhileBroadcasting)
                {
                    BroadcastRoutingChanged?.Invoke();
                }
            }
            else if (!IsBroadcasting)
            {
                StopBroadcast();
            }

            if (_state.Value == BoothState.Busy && Time.time >= _busyUntil)
            {
                _state.Value = BoothState.OffHook;
            }

            if (_state.Value != BoothState.Ringing)
            {
                return;
            }

            if (Time.time - _ringStartedAt >= RingSeconds)
            {
                StopRinging();
                return;
            }

            // 벨은 괴물을 부른다(기획서 전화벨 35 m).
            if (Time.time >= _nextRingNoise)
            {
                _nextRingNoise = Time.time + RingNoiseInterval;
                NoiseEvents.Emit(NoiseType.PhoneRing, transform.position, Floor);
            }
        }

        private void Connect()
        {
            var caller = Peer;
            if (caller == null)
            {
                _state.Value = BoothState.OffHook;
                return;
            }

            _missedFrom.Value = default;
            _state.Value = BoothState.InCall;
            caller._state.Value = BoothState.InCall;
            VoiceChannelState.Instance?.StartCall(caller._holder.Value, _holder.Value);
        }

        // 어느 쪽이든 수화기를 내려놓거나 부스를 벗어나면 통화가 끝난다.
        private void HangUp(bool keepBroadcast = false)
        {
            if (!keepBroadcast)
            {
                StopBroadcast();
            }
            var peer = Peer;
            if (_state.Value == BoothState.InCall)
            {
                VoiceChannelState.Instance?.EndCall(_holder.Value);
            }

            if (
                peer != null
                && (_state.Value == BoothState.InCall || _state.Value == BoothState.Dialing)
            )
            {
                // 벨이 울리는 중에 끊으면 받는 쪽에 부재중으로 남긴다.
                if (peer._state.Value == BoothState.Ringing)
                {
                    peer._missedFrom.Value = NetworkObject;
                }

                peer._peer.Value = default;
                peer._state.Value =
                    peer._holder.Value != NoClient ? BoothState.OffHook : BoothState.Idle;
            }

            _holder.Value = NoClient;
            _peer.Value = default;
            _state.Value = BoothState.Idle;
        }

        // 30초 동안 아무도 받지 않았다. 건 쪽은 다시 걸 수 있는 상태로 돌아간다.
        private void StopRinging()
        {
            var caller = Peer;
            if (caller != null)
            {
                _missedFrom.Value = caller.NetworkObject;
                caller._peer.Value = default;
                caller._state.Value = BoothState.OffHook;
            }

            _peer.Value = default;
            _state.Value = BoothState.Idle;
        }

        private bool CanUse(ulong clientId)
        {
            NetworkObject player;
            if (IsServer)
            {
                player = NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)
                    ? client.PlayerObject
                    : null;
            }
            else
            {
                player =
                    clientId == NetworkManager.LocalClientId
                        ? NetworkManager.LocalClient?.PlayerObject
                        : null;
            }
            if (player == null)
            {
                return false;
            }

            var target = player.GetComponent<MonsterTarget>();
            if (target != null && !target.IsAlive)
            {
                return false;
            }

            return IsInside(player.transform.position);
        }

        // 괴물도 쫓던 플레이어가 부스 안에 숨었는지 이걸로 본다.
        public bool IsInside(Vector3 position)
        {
            return _useBounds.Contains(transform.InverseTransformPoint(position));
        }

        private void UpdatePresentation()
        {
            var state = _state.Value;
            bool unpowered = NeedsBattery;
            Color lamp = unpowered ? Color.black : _idleColor;
            if (!unpowered && state == BoothState.Ringing)
            {
                lamp = Mathf.Repeat(Time.time, 0.5f) < 0.25f ? _ringColor : _idleColor;
            }
            else if (!unpowered && state == BoothState.InCall)
            {
                lamp = _callColor;
            }
            else if (
                !unpowered
                && HasMissedCall
                && (state == BoothState.Idle || state == BoothState.OffHook)
            )
            {
                // 벨(0.5초)보다 느린 깜빡임. 멀리서도 받지 못한 전화가 있었다는 걸 알린다.
                lamp = Mathf.Repeat(Time.time, 1.5f) < 0.75f ? _ringColor : _idleColor;
            }

            _lamp.GetPropertyBlock(_lampBlock);
            _lampBlock.SetColor("_BaseColor", lamp);
            _lampBlock.SetColor("_EmissionColor", lamp);
            _lamp.SetPropertyBlock(_lampBlock);
            if (_receiverPresentation == null)
            {
                _handset.SetActive(_holder.Value == NoClient);
            }

            if (unpowered)
            {
                PlayLoop(_bell, null);
                PlayLoop(_earpiece, null);
                if (_dialButtonAudio != null)
                {
                    _dialButtonAudio.Stop();
                }
                _boothOneShot.Stop();
                _earpieceOneShot.Stop();
                _lastPresentedState = state;
                _lastPresentedHolder = _holder.Value;
                _presentationInitialized = true;
                return;
            }

            PlayLoop(_bell, state == BoothState.Ringing ? _bellClip ?? PhoneTones.Bell : null);
            bool holdingHere = _holder.Value == NetworkManager.LocalClientId;
            UpdateOneShots(state, holdingHere);
            if (holdingHere && _dialButtonAudio != null && _dialButtonAudio.isPlaying)
            {
                PlayLoop(_earpiece, null);
                return;
            }

            AudioClip earpiece = null;
            if (holdingHere && state == BoothState.OffHook && !IsBroadcasting)
            {
                earpiece = _outgoingHumClip;
            }
            else if (holdingHere && state == BoothState.Dialing)
            {
                earpiece = _ringbackClip ?? PhoneTones.Ringback;
            }
            else if (holdingHere && state == BoothState.Busy)
            {
                earpiece = PhoneTones.BusySignal;
            }

            PlayLoop(_earpiece, earpiece);
        }

        private void UpdateOneShots(BoothState state, bool holdingHere)
        {
            if (!_presentationInitialized)
            {
                _lastPresentedState = state;
                _lastPresentedHolder = _holder.Value;
                _presentationInitialized = true;
                return;
            }

            if (_lastPresentedHolder == NoClient && _holder.Value != NoClient)
            {
                PlayOneShot(_boothOneShot, _handsetUpClip);
            }
            else if (_lastPresentedHolder != NoClient && _holder.Value == NoClient)
            {
                PlayOneShot(_boothOneShot, _handsetDownClip, _handsetDownGain);
            }

            bool heldHereBefore = _lastPresentedHolder == NetworkManager.LocalClientId;
            if (
                (heldHereBefore && _lastPresentedState == BoothState.Dialing)
                || (!heldHereBefore && holdingHere && _lastPresentedState == BoothState.Ringing)
            )
            {
                if (state == BoothState.InCall)
                {
                    PlayOneShot(_earpieceOneShot, _callConnectClip);
                }
                else if (heldHereBefore && state == BoothState.OffHook)
                {
                    PlayOneShot(_earpieceOneShot, _missedCallClip);
                }
            }

            if (
                heldHereBefore
                && _lastPresentedState == BoothState.InCall
                && state != BoothState.InCall
            )
            {
                PlayOneShot(_earpieceOneShot, _callDisconnectClip);
            }

            _lastPresentedState = state;
            _lastPresentedHolder = _holder.Value;
        }

        private AudioSource CreateEffectsSource(string name, AudioSource template)
        {
            var audioObject = new GameObject(name);
            audioObject.transform.SetParent(transform, false);
            var source = audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = template.spatialBlend;
            source.rolloffMode = template.rolloffMode;
            source.minDistance = template.minDistance;
            source.maxDistance = template.maxDistance;
            source.outputAudioMixerGroup = template.outputAudioMixerGroup;
            // The template already includes the user's Effects volume.
            source.volume = 1f;
            audioObject.AddComponent<AudioVolumeBinding>();
            return source;
        }

        private static void PlayOneShot(AudioSource source, AudioClip clip, float gain = 1f)
        {
            if (source != null && clip != null)
            {
                float volumeScale = source.volume > 0f ? Mathf.Min(gain, 1f / source.volume) : 0f;
                source.PlayOneShot(clip, volumeScale);
            }
        }

        private static void PlayLoop(AudioSource source, AudioClip clip)
        {
            if (clip == null)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }

                return;
            }

            if (source.clip != clip || !source.isPlaying)
            {
                source.clip = clip;
                source.loop = true;
                source.Play();
            }
        }
    }
}
