using System.Collections;
using FactoryEscape.Networking;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class TelephoneLineMission : Mission
    {
        public const int MaxOutput = 12;

        private readonly NetworkVariable<NetworkObjectReference> _first = new();
        private readonly NetworkVariable<NetworkObjectReference> _second = new();
        private readonly NetworkVariable<int> _firstOutput = new(6);
        private readonly NetworkVariable<int> _secondOutput = new(6);
        private readonly NetworkVariable<float> _firstFault = new();
        private readonly NetworkVariable<float> _secondFault = new();
        private readonly int[] _targets = new int[2];
        private readonly double[] _nextInput = new double[2];
        private readonly Transform[] _phoneMarkers = new Transform[2];
        private float _stableSeconds;

        public TelephoneBooth First => Resolve(_first.Value);
        public TelephoneBooth Second => Resolve(_second.Value);

        public override bool CanPlace(Vector3 position)
        {
            return FindPhonePair(position, out _, out _);
        }

        internal bool UsesPhoneMarker(Transform marker)
        {
            return marker != null && (marker == _phoneMarkers[0] || marker == _phoneMarkers[1]);
        }

        private static bool FindPhonePair(
            Vector3 position,
            out Transform first,
            out Transform second
        )
        {
            first = null;
            second = null;
            float nearest = float.MaxValue;
            foreach (var marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
            {
                float distance = (marker.position - position).sqrMagnitude;
                if (distance < nearest && MissionPhonePlacement.IsAvailable(marker))
                {
                    first = marker;
                    nearest = distance;
                }
            }
            if (first != null)
            {
                int floor = MissionDirector.Instance.FloorOf(first.position);
                foreach (var marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
                {
                    if (
                        MissionDirector.Instance.FloorOf(marker.position) != floor
                        && MissionPhonePlacement.IsAvailable(marker)
                    )
                    {
                        second = marker;
                        break;
                    }
                }
            }
            return second != null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer)
            {
                FindPhonePair(transform.position, out _phoneMarkers[0], out _phoneMarkers[1]);
                StartCoroutine(BindBooths());
            }
        }

        private IEnumerator BindBooths()
        {
            // TelephoneSpawner and MissionDirector share the scene-loaded event.
            yield return null;
            var first = MissionPhonePlacement.Resolve(_phoneMarkers[0]);
            var second = MissionPhonePlacement.Resolve(_phoneMarkers[1]);
            if (first == null || second == null)
            {
                Debug.LogError(
                    "[TelephoneLineMission] 서로 다른 층의 전화부스가 없어 수리를 해제합니다."
                );
                Complete();
                yield break;
            }
            _targets[0] = Random.Range(3, 11);
            do
            {
                _targets[1] = Random.Range(3, 11);
            } while (_targets[0] == _targets[1]);
            _firstOutput.Value = _targets[0] <= 6 ? 10 : 2;
            _secondOutput.Value = _targets[1] <= 6 ? 10 : 2;
            _first.Value = first.NetworkObject;
            _second.Value = second.NetworkObject;
            UpdateFaults();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            var first = First;
            var second = Second;
            if (first != null)
            {
                transform.position = first.transform.position;
            }
            if (!IsServer || IsCompleted)
            {
                return;
            }
            bool correct =
                Connected(first, second)
                && first.CanAccessMap(first.Holder)
                && second.CanAccessMap(second.Holder)
                && _firstOutput.Value == _targets[0]
                && _secondOutput.Value == _targets[1];
            _stableSeconds = correct ? _stableSeconds + Time.deltaTime : 0f;
            if (_stableSeconds >= MissionDirector.Instance.Settings.TelephoneStableSeconds)
            {
                Complete();
            }
        }

        public int Output(TelephoneBooth booth)
        {
            return booth == First ? _firstOutput.Value : _secondOutput.Value;
        }

        public TelephoneBooth Partner(TelephoneBooth booth)
        {
            return booth == First ? Second : First;
        }

        public bool CanAdjust(TelephoneBooth booth, ulong clientId)
        {
            return !IsCompleted
                && (booth == First || booth == Second)
                && booth != null
                && booth.Holder == clientId
                && booth.CanAccessMap(clientId)
                && Connected(First, Second);
        }

        public void Adjust(TelephoneBooth booth, int delta)
        {
            if (IsSpawned && CanAdjust(booth, NetworkManager.LocalClientId))
            {
                AdjustRpc(booth == First ? 0 : 1, delta);
            }
        }

        [Rpc(SendTo.Server)]
        private void AdjustRpc(int side, int delta, RpcParams rpcParams = default)
        {
            if (side < 0 || side > 1 || (delta != -1 && delta != 1))
            {
                return;
            }
            var booth = side == 0 ? First : Second;
            var partner = Partner(booth);
            if (
                !CanAdjust(booth, rpcParams.Receive.SenderClientId)
                || partner == null
                || !partner.CanAccessMap(partner.Holder)
                || NetworkManager.ServerTime.Time < _nextInput[side]
            )
            {
                return;
            }
            Credit(rpcParams.Receive.SenderClientId);
            _nextInput[side] = NetworkManager.ServerTime.Time + 0.10;
            var output = side == 0 ? _firstOutput : _secondOutput;
            output.Value = Mathf.Clamp(output.Value + delta, 0, MaxOutput);
            _stableSeconds = 0f;
            UpdateFaults();
        }

        private void UpdateFaults()
        {
            _firstFault.Value = Mathf.Clamp((_firstOutput.Value - _targets[0]) / 5f, -1f, 1f);
            _secondFault.Value = Mathf.Clamp((_secondOutput.Value - _targets[1]) / 5f, -1f, 1f);
        }

        public static TelephoneLineMission ForBooth(TelephoneBooth booth)
        {
            if (booth == null)
            {
                return null;
            }
            foreach (var mission in All)
            {
                if (
                    mission is TelephoneLineMission line
                    && line.IsSpawned
                    && (line.First == booth || line.Second == booth)
                )
                {
                    return line;
                }
            }
            return null;
        }

        public static float ReceivedFault(ulong listener, ulong speaker)
        {
            foreach (var mission in All)
            {
                if (mission is not TelephoneLineMission line || line.IsCompleted)
                {
                    continue;
                }
                var first = line.First;
                var second = line.Second;
                if (!Connected(first, second))
                {
                    continue;
                }
                if (first.Holder == speaker && second.Holder == listener)
                {
                    return line._firstFault.Value;
                }
                if (second.Holder == speaker && first.Holder == listener)
                {
                    return line._secondFault.Value;
                }
            }
            return 0f;
        }

        private static bool Connected(TelephoneBooth first, TelephoneBooth second)
        {
            return first != null
                && second != null
                && first.State == BoothState.InCall
                && second.State == BoothState.InCall
                && first.Peer == second
                && second.Peer == first
                && first.Holder != NoClient
                && second.Holder != NoClient
                && first.Holder != second.Holder;
        }

        private static TelephoneBooth Resolve(NetworkObjectReference reference)
        {
            return reference.TryGet(out var obj) ? obj.GetComponent<TelephoneBooth>() : null;
        }
    }
}
