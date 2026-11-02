using FactoryEscape.Missions;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneLineView : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _minus;

        [SerializeField]
        private RectTransform _plus;

        [SerializeField]
        private RectTransform _call;

        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private TMP_Text _floors;

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private TMP_Text _callLabel;

        [SerializeField]
        private UnityEngine.UI.Image[] _segments;

        [SerializeField]
        private TelephoneInterferenceGraphic _interference;

        private TelephoneBooth _booth;
        private TelephoneLineMission _mission;
        private PdaView _map;
        private Camera _camera;
        private float _nextRefresh;

        public bool IsAvailable => _mission != null && !_mission.IsCompleted;
        public bool IsOpen => IsAvailable && _content.activeSelf;

        public void OpenPhone(TelephoneBooth booth, Camera camera, PdaView map)
        {
            _booth = booth;
            _camera = camera;
            _map = map;
            _mission = TelephoneLineMission.ForBooth(booth);
            gameObject.SetActive(true);
            _content.SetActive(_mission != null && !_mission.IsCompleted);
            _nextRefresh = 0f;
            Refresh();
        }

        public void ClosePhone()
        {
            _content.SetActive(false);
            gameObject.SetActive(false);
        }

        public void ShowMap()
        {
            var partner = _mission != null ? _mission.Partner(_booth) : null;
            if (_content.activeSelf && IsAvailable && partner != null)
            {
                _map.SelectFloor(partner.Floor);
            }
            _content.SetActive(false);
        }

        public void ShowRepair()
        {
            _content.SetActive(IsAvailable);
        }

        public bool HandleInput()
        {
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.10f;
                Refresh();
            }
            bool click = Input.GetMouseButtonDown(0);
            if (_mission == null)
            {
                return false;
            }
            if (!_content.activeSelf)
            {
                return false;
            }
            if (click)
            {
                if (Hits(_minus))
                {
                    _mission.Adjust(_booth, -1);
                }
                else if (Hits(_plus))
                {
                    _mission.Adjust(_booth, 1);
                }
                else if (Hits(_call))
                {
                    _booth.RequestDial(_mission.Partner(_booth));
                }
            }
            return true;
        }

        private void Refresh()
        {
            _mission = TelephoneLineMission.ForBooth(_booth);
            bool broken = _mission != null && !_mission.IsCompleted;
            _interference.SetStrength(broken ? 1f : 0f);
            if (!broken)
            {
                _content.SetActive(false);
                return;
            }
            var partner = _mission.Partner(_booth);
            _floors.text =
                partner != null
                    ? string.Format(Text("lineFloors"), _booth.Floor + 1, partner.Floor + 1)
                    : Text("linePreparing");
            bool connected = _booth.State == BoothState.InCall && _booth.Peer == partner;
            _status.text = Text(_mission.IsCompleted ? "lineRestored" : "lineFault");
            _status.color = _mission.IsCompleted
                ? new Color(0.40f, 0.92f, 0.64f)
                : new Color(0.87f, 0.66f, 0.34f);
            string callKey = _booth.State switch
            {
                BoothState.InCall when connected => "lineConnected",
                BoothState.Dialing => "lineCalling",
                BoothState.Busy => "lineBusy",
                _ => "lineCallPartner",
            };
            _callLabel.text = Text(callKey);
            _callLabel.color = connected
                ? new Color(0.45f, 0.86f, 0.61f)
                : new Color(0.70f, 0.83f, 0.74f);
            int output = _mission.Output(_booth);
            for (int i = 0; i < _segments.Length; i++)
            {
                _segments[i].color =
                    i < output ? new Color(0.58f, 0.76f, 0.57f) : new Color(0.09f, 0.17f, 0.13f);
            }
            bool adjustable =
                NetworkManager.Singleton != null
                && _mission.CanAdjust(_booth, NetworkManager.Singleton.LocalClientId);
            _minus.GetComponent<UnityEngine.UI.Image>().color = ButtonColor(
                adjustable && output > 0
            );
            _plus.GetComponent<UnityEngine.UI.Image>().color = ButtonColor(
                adjustable && output < TelephoneLineMission.MaxOutput
            );
        }

        private bool Hits(RectTransform rect)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(
                rect,
                Input.mousePosition,
                _camera
            );
        }

        private static Color ButtonColor(bool active)
        {
            return active ? new Color(0.16f, 0.30f, 0.23f) : new Color(0.06f, 0.12f, 0.10f);
        }

        private static string Text(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
