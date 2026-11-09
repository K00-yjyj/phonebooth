using System.Collections;
using System.Linq;
using FactoryEscape.Networking;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class SwitchboardMission : Mission
    {
        [SerializeField]
        private SwitchboardNote _notePrefab;

        // 튜토리얼처럼 한 층짜리 맵에서는 같은 층 전화부스에도 쪽지를 둔다.
        [SerializeField]
        private bool _phoneOnAnyFloor;
        private SwitchboardPanel _panel;
        private Transform _phoneMarker;

        // Answers never enter replicated state. Only a holder of an eligible phone can request them.
        private readonly int[] _answers = new int[4];

        // 정답 쪽지는 떨어진 곳(보통 다른 층, MissionDirector.IsSeparated)의 전화부스에 둔다. 배전반 하나가 미션 하나다.
        public override bool CanPlace(Vector3 position)
        {
            return PickPhoneMarker(position) != null;
        }

        internal bool UsesPhoneMarker(Transform marker)
        {
            return marker != null && marker == _phoneMarker;
        }

        private Transform PickPhoneMarker(Vector3 panel)
        {
            var candidates = SpawnMarkers
                .Find("TelephoneSpawnPoint")
                .Where(marker =>
                    (
                        _phoneOnAnyFloor
                        || MissionDirector.Instance.IsSeparated(marker.position, panel)
                    ) && MissionPhonePlacement.IsAvailable(marker)
                )
                .ToList();
            return candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsServer)
            {
                return;
            }
            int[] sockets = { 1, 2, 3, 4, 5, 6 };
            for (int wire = 0; wire < 4; wire++)
            {
                int pick = Random.Range(wire, sockets.Length);
                (sockets[wire], sockets[pick]) = (sockets[pick], sockets[wire]);
                _answers[wire] = sockets[wire];
            }
            _panel = GetComponent<SwitchboardPanel>();
            _panel.Bind(this, 0);
            _phoneMarker = PickPhoneMarker(transform.position);
            StartCoroutine(PlaceNote());
        }

        private IEnumerator PlaceNote()
        {
            // TelephoneSpawner handles the same scene-load event after MissionDirector.
            yield return null;
            var phone = MissionPhonePlacement.Resolve(_phoneMarker);
            if (phone == null)
            {
                Debug.LogError("[SwitchboardMission] No phone for service note.");
                yield break;
            }
            Vector3 position = phone.transform.TransformPoint(new Vector3(0.7f, 0.55f, 0.8f));
            var note = Instantiate(_notePrefab, position, phone.transform.rotation);
            note.NetworkObject.Spawn(true);
            note.Bind(this, phone, 0);
            // 배전반 층 표시판에는 쪽지가 있는 전화부스 층을 띄운다.
            PairedDeviceFloorLabel.BindPair(_panel, phone);
        }

        internal bool IsCorrect(int wire, int socket)
        {
            return IsServer && _answers[wire] == socket;
        }

        internal int NoteCode()
        {
            int result = 0;
            for (int wire = 0; wire < 4; wire++)
            {
                result |= _answers[wire] << (wire * 3);
            }
            return result;
        }

        internal int PanelFloor()
        {
            return MissionDirector.Instance.FloorOf(_panel.transform.position);
        }

        internal void CheckComplete()
        {
            if (_panel.Repaired)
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
