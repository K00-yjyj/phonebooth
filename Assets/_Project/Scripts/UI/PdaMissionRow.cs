using FactoryEscape.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    public sealed class PdaMissionRow : MonoBehaviour
    {
        [SerializeField]
        private PdaMissionIcon _icon;

        [SerializeField]
        private TMP_Text _number;

        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _floor;

        [SerializeField]
        private TMP_Text _status;

        [SerializeField]
        private GameObject _pairDetails;

        [SerializeField]
        private TMP_Text _firstDevice;

        [SerializeField]
        private TMP_Text _secondDevice;

        private Mission _mission;
        private Locale _locale;
        private int _lastNumber;
        private bool _completed;
        private bool _working;
        private int _inserted = -1;
        private int _required = -1;
        private bool _paired;
        private int _firstFloor = -2;
        private int _secondFloor = -2;
        private int _lastFloor = -1;

        public void Show(PdaMissionEntry entry)
        {
            var marker = entry.Marker;
            var pair = entry.Pair;
            var locale = LocalizationSettings.SelectedLocale;
            var generator = marker.Mission as GeneratorMission;
            int inserted = generator != null ? generator.Inserted : -1;
            int required = generator != null ? generator.Required : -1;
            var battery = marker.Mission as TelephoneBatteryMission;
            if (battery != null)
            {
                inserted = battery.InsertedBatteries;
                required = battery.RequiredBatteries;
            }
            bool working = marker.Mission is RepairMission repair && repair.Progress > 0f;
            if (
                _mission == marker.Mission
                && _locale == locale
                && _lastNumber == marker.Number
                && _completed == marker.Completed
                && _working == working
                && _inserted == inserted
                && _required == required
                && _paired == pair.Paired
                && _firstFloor == pair.First.Floor
                && _secondFloor == pair.Second.Floor
                && _lastFloor == marker.Floor
            )
            {
                return;
            }

            _mission = marker.Mission;
            _locale = locale;
            _lastNumber = marker.Number;
            _completed = marker.Completed;
            _working = working;
            _inserted = inserted;
            _required = required;
            _paired = pair.Paired;
            _firstFloor = pair.First.Floor;
            _secondFloor = pair.Second.Floor;
            _lastFloor = marker.Floor;

            _icon.Show(marker.Kind, marker.Completed);
            _number.text = marker.Number.ToString("00");
            _title.text = Text(PdaMissionMarker.TitleKey(marker.Kind));
            _floor.text = string.Format(Text("pdaMissionFloor"), marker.Floor + 1);
            if (battery != null)
            {
                _floor.text += $"  ·  {Text("pdaMissionBattery")} {inserted}/{required}";
            }
            string state = "pdaMissionWaiting";
            if (marker.Completed)
            {
                state = battery != null ? "pdaMissionCharged" : "pdaMissionComplete";
            }
            else if (battery != null)
            {
                state = "pdaMissionNeedsBattery";
            }
            else if (working)
            {
                state = "pdaMissionWorking";
            }
            else if (required > 0)
            {
                state = inserted >= required ? "pdaMissionReady" : "pdaMissionParts";
            }
            _status.text = string.Format(Text(state), inserted, required);
            var tint = new Color32(84, 255, 161, 255);
            Color textColor = tint;
            if (marker.Completed)
            {
                textColor = PdaMissionMarker.CompletedColor(textColor);
            }
            _number.color = textColor;
            _title.color = textColor;
            _floor.color = textColor;
            _status.color = textColor;
            _floor.gameObject.SetActive(!pair.Paired);
            if (_pairDetails != null)
            {
                _pairDetails.SetActive(pair.Paired);
                if (pair.Paired)
                {
                    _firstDevice.text = DeviceText(pair.First);
                    _secondDevice.text = DeviceText(pair.Second);
                    _firstDevice.color = textColor;
                    _secondDevice.color = textColor;
                }
            }
        }

        private static string DeviceText(PdaMissionDevice device)
        {
            string floor =
                device.Floor >= 0
                    ? string.Format(Text("pdaMissionFloor"), device.Floor + 1)
                    : Text("pdaPairLocating");
            return Text(device.RoleKey) + "  <size=26>" + floor + "</size>";
        }

        internal static string Text(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
