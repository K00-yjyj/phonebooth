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

        private Mission _mission;
        private Locale _locale;
        private int _lastNumber;
        private bool _completed;
        private bool _working;
        private int _inserted = -1;
        private int _required = -1;

        public void Show(PdaMissionMarker marker)
        {
            var locale = LocalizationSettings.SelectedLocale;
            var generator = marker.Mission as GeneratorMission;
            int inserted = generator != null ? generator.Inserted : -1;
            int required = generator != null ? generator.Required : -1;
            bool working = marker.Mission is RepairMission repair && repair.Progress > 0f;
            if (
                _mission == marker.Mission
                && _locale == locale
                && _lastNumber == marker.Number
                && _completed == marker.Completed
                && _working == working
                && _inserted == inserted
                && _required == required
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

            _icon.Show(marker.Kind, marker.Completed);
            _number.text = marker.Number.ToString("00");
            _title.text = Text(PdaMissionMarker.TitleKey(marker.Kind));
            _floor.text = string.Format(Text("pdaMissionFloor"), marker.Floor + 1);
            string state = "pdaMissionWaiting";
            if (marker.Completed)
            {
                state = "pdaMissionComplete";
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
            var tint = new Color32(159, 198, 170, 255);
            Color textColor = tint;
            if (marker.Completed)
            {
                textColor *= new Color(0.82f, 0.82f, 0.82f, 1f);
            }
            _number.color = textColor;
            _title.color = textColor;
            _floor.color = textColor;
            _status.color = textColor;
        }

        internal static string Text(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
