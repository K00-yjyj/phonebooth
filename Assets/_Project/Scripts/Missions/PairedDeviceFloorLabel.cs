using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    [DisallowMultipleComponent]
    public sealed class PairedDeviceFloorLabel : NetworkBehaviour
    {
        [SerializeField]
        private TMP_Text _floorText;

        private readonly NetworkVariable<int> _pairedFloor = new(-1);

        public override void OnNetworkSpawn()
        {
            _pairedFloor.OnValueChanged += OnFloorChanged;
            ShowFloor(_pairedFloor.Value);
        }

        public override void OnNetworkDespawn()
        {
            _pairedFloor.OnValueChanged -= OnFloorChanged;
            ShowFloor(-1);
        }

        internal static void BindPair(NetworkBehaviour first, NetworkBehaviour second)
        {
            if (!first.IsServer)
            {
                return;
            }

            var director = MissionDirector.Instance;
            if (first.TryGetComponent<PairedDeviceFloorLabel>(out var firstLabel))
            {
                firstLabel._pairedFloor.Value = director.FloorOf(second.transform.position);
            }
            if (second.TryGetComponent<PairedDeviceFloorLabel>(out var secondLabel))
            {
                secondLabel._pairedFloor.Value = director.FloorOf(first.transform.position);
            }
        }

        private void OnFloorChanged(int previous, int current)
        {
            ShowFloor(current);
        }

        private void ShowFloor(int floor)
        {
            if (_floorText != null)
            {
                // Equipment markings stay in English in every language setting.
                _floorText.text = floor >= 0 ? $"{floor + 1}F" : "--";
            }
        }
    }
}
