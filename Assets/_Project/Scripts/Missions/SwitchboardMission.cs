using System.Collections;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class SwitchboardMission : Mission
    {
        [SerializeField]
        private SwitchboardPanel _remotePanelPrefab;

        [SerializeField]
        private SwitchboardNote _notePrefab;
        private readonly SwitchboardPanel[] _panels = new SwitchboardPanel[2];
        private readonly SwitchboardNote[] _notes = new SwitchboardNote[2];
        private readonly Transform[] _phoneMarkers = new Transform[2];

        // Answers never enter replicated state. Only the holder of the bound phone can request them.
        private readonly int[,] _answers = new int[2, 4];

        public override int ExtraSpotCount => 1;

        public override bool AcceptsExtraSpot(Vector3 main, Vector3 candidate)
        {
            return MissionDirector.Instance.FloorOf(main)
                    != MissionDirector.Instance.FloorOf(candidate)
                && FindPhoneMarker(main) != null
                && FindPhoneMarker(candidate) != null;
        }

        internal bool UsesPhoneMarker(Transform marker)
        {
            return marker != null && (marker == _phoneMarkers[0] || marker == _phoneMarkers[1]);
        }

        private static Transform FindPhoneMarker(Vector3 panel)
        {
            Transform result = null;
            float nearest = 24f;
            foreach (var marker in SpawnMarkers.Find("TelephoneSpawnPoint"))
            {
                var offset = marker.position - panel;
                float distance = new Vector2(offset.x, offset.z).magnitude;
                if (
                    Mathf.Abs(offset.y) < 4f
                    && distance >= 4f
                    && distance <= nearest
                    && MissionPhonePlacement.IsAvailable(marker)
                )
                {
                    result = marker;
                    nearest = distance;
                }
            }
            return result;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsServer)
            {
                return;
            }
            for (int side = 0; side < 2; side++)
            {
                int[] sockets = { 1, 2, 3, 4, 5, 6 };
                for (int wire = 0; wire < 4; wire++)
                {
                    int pick = Random.Range(wire, sockets.Length);
                    (sockets[wire], sockets[pick]) = (sockets[pick], sockets[wire]);
                    _answers[side, wire] = sockets[wire];
                }
            }
            _panels[0] = GetComponent<SwitchboardPanel>();
            _panels[0].Bind(this, 0);
            var spot = ExtraSpots[0];
            _panels[1] = Instantiate(_remotePanelPrefab, spot.position, spot.rotation);
            _panels[1].NetworkObject.Spawn(true);
            _panels[1].Bind(this, 1);
            PairedDeviceFloorLabel.BindPair(_panels[0], _panels[1]);
            _phoneMarkers[0] = FindPhoneMarker(_panels[1].transform.position);
            _phoneMarkers[1] = FindPhoneMarker(_panels[0].transform.position);
            StartCoroutine(PlaceNotes());
        }

        private IEnumerator PlaceNotes()
        {
            // TelephoneSpawner handles the same scene-load event after MissionDirector.
            yield return null;
            for (int side = 0; side < 2; side++)
            {
                var phone = MissionPhonePlacement.Resolve(_phoneMarkers[side]);
                if (phone == null)
                {
                    Debug.LogError("[SwitchboardMission] No phone for service note.");
                    yield break;
                }
                Vector3 position = phone.transform.TransformPoint(new Vector3(0.7f, 0.55f, 0.8f));
                _notes[side] = Instantiate(_notePrefab, position, phone.transform.rotation);
                _notes[side].NetworkObject.Spawn(true);
                _notes[side].Bind(this, phone, side);
            }
        }

        internal bool IsCorrect(int side, int wire, int socket)
        {
            return IsServer && _answers[side, wire] == socket;
        }

        internal int NoteCode(int side)
        {
            int result = 0;
            for (int wire = 0; wire < 4; wire++)
            {
                result |= _answers[side, wire] << (wire * 3);
            }
            return result;
        }

        internal int PanelFloor(int side)
        {
            return MissionDirector.Instance.FloorOf(_panels[side].transform.position);
        }

        internal void CheckComplete()
        {
            if (_panels[0].Repaired && _panels[1].Repaired)
            {
                Complete();
            }
        }

        public override void OnNetworkDespawn()
        {
            StopAllCoroutines();
            // Companion network objects use DestroyWithScene; NGO owns scene teardown.
            base.OnNetworkDespawn();
        }
    }
}
