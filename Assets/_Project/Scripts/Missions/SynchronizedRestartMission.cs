using System.Collections;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class SynchronizedRestartMission : Mission
    {
        [SerializeField]
        private RestartDevice _devicePrefab;

        [SerializeField]
        private RestartDevice _pressureDevicePrefab;

        [SerializeField, Min(0.5f)]
        private float _restartWindow = 5f;
        private readonly NetworkVariable<int> _preparations = new();
        private readonly NetworkVariable<int> _firstSide = new(-1);
        private readonly NetworkVariable<double> _deadline = new();
        private readonly RestartDevice[] _devices = new RestartDevice[2];
        private ulong _firstPlayer = NoClient;
        public int Preparations => _preparations.Value;
        public int FirstSide => _firstSide.Value;
        public double Deadline => _deadline.Value;
        public float RestartWindow => _restartWindow;
        public override int ExtraSpotCount => 1;

        public override bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
        {
            return MissionDirector.Instance.FloorOf(main)
                    != MissionDirector.Instance.FloorOf(candidate)
                && HasPhone(main)
                && HasPhone(candidate);
        }

        private static bool HasPhone(Vector3 position)
        {
            foreach (var marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
            {
                Vector3 phonePosition = SpawnMarkers.Ground(marker.position);
                Quaternion phoneRotation =
                    SpawnMarkers.FacingAwayFromWall(phonePosition) * Quaternion.Euler(0, 180, 0);
                if (
                    Mathf.Abs(phonePosition.y - position.y) < 4f
                    && RestartDevicePlacement.TryPose(phonePosition, phoneRotation, out _)
                )
                {
                    return true;
                }
            }
            return false;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer)
            {
                StartCoroutine(PlaceDevices());
            }
        }

        private IEnumerator PlaceDevices()
        {
            yield return null;
            for (int side = 0; side < 2; side++)
            {
                Vector3 position = side == 0 ? transform.position : ExtraSpots[0].position;
                TelephoneBooth phone = null;
                Pose wallPose = default;
                float nearest = float.MaxValue;
                foreach (var booth in TelephoneBooth.All)
                {
                    var offset = booth.transform.position - position;
                    if (
                        Mathf.Abs(offset.y) < 3f
                        && offset.sqrMagnitude < nearest
                        && RestartDevicePlacement.TryPose(
                            booth.transform.position,
                            booth.transform.rotation,
                            out var pose
                        )
                    )
                    {
                        phone = booth;
                        nearest = offset.sqrMagnitude;
                        wallPose = pose;
                    }
                }
                if (phone == null)
                {
                    Debug.LogError(
                        "[SynchronizedRestart] Missing telephone with a clear adjacent wall."
                    );
                    yield break;
                }
                _devices[side] = Instantiate(
                    side == 0 ? _devicePrefab : _pressureDevicePrefab,
                    wallPose.position,
                    wallPose.rotation
                );
                _devices[side].NetworkObject.Spawn(true);
                _devices[side].Bind(this, phone, side);
            }
        }

        internal void Operate(int side, int step, ulong playerId)
        {
            if (
                !IsServer
                || IsCompleted
                || side < 0
                || side > 1
                || step < 0
                || step > 2
                || _devices[side] == null
                || !_devices[side].IsCallOperator(playerId)
            )
            {
                return;
            }
            if (step < 2)
            {
                int bit = 1 << (side * 2 + step);
                if (step == 1 && (_preparations.Value & (1 << (side * 2))) == 0)
                {
                    return;
                }
                _preparations.Value |= bit;
                return;
            }
            if (_preparations.Value != 15)
            {
                return;
            }
            if (_firstSide.Value >= 0 && !FirstPressValid())
            {
                ClearAttempt();
            }
            if (_firstSide.Value < 0)
            {
                _firstSide.Value = side;
                _firstPlayer = playerId;
                _deadline.Value = NetworkManager.ServerTime.Time + _restartWindow;
            }
            else if (_firstSide.Value != side && _firstPlayer != playerId)
            {
                Complete();
                ClearAttempt();
            }
        }

        private bool FirstPressValid()
        {
            if (
                NetworkManager.ServerTime.Time > _deadline.Value
                || _devices[_firstSide.Value] == null
                || !_devices[_firstSide.Value].IsCallOperator(_firstPlayer)
                || !NetworkManager.ConnectedClients.TryGetValue(_firstPlayer, out var client)
                || client.PlayerObject == null
            )
            {
                return false;
            }
            var player = client.PlayerObject.GetComponent<FirstPersonPlayerController>();
            return player != null
                && !player.IsDead
                && Vector3.Distance(
                    player.transform.position,
                    _devices[_firstSide.Value].transform.position
                ) < 3f;
        }

        private void Update()
        {
            if (IsSpawned && IsServer && _firstSide.Value >= 0 && !FirstPressValid())
            {
                ClearAttempt();
            }
        }

        private void ClearAttempt()
        {
            _firstSide.Value = -1;
            _firstPlayer = NoClient;
            _deadline.Value = 0;
        }

        public override void OnNetworkDespawn()
        {
            StopAllCoroutines();
            base.OnNetworkDespawn();
        }
    }
}
