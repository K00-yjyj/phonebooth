using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.Missions
{
    public sealed class RestartDisplay : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _header;

        [SerializeField]
        private TMP_Text _state;

        [SerializeField]
        private TMP_Text _channels;

        [SerializeField]
        private TMP_Text _footer;

        [SerializeField]
        private Image[] _segments;

        [SerializeField]
        private Image _decimal;

        private static readonly int[] _digits =
        {
            0x3f,
            0x06,
            0x5b,
            0x4f,
            0x66,
            0x6d,
            0x7d,
            0x07,
            0x7f,
            0x6f,
        };
        private static readonly Color _green = new(.30f, 1f, .70f);
        private static readonly Color _amber = new(1f, .65f, .22f);
        private static readonly Color _dark = new(.025f, .085f, .055f);
        public TMP_Text Status => _state;

        public void Show(
            int side,
            int preparations,
            int firstSide,
            bool completed,
            float remaining,
            float window
        )
        {
            bool ready = preparations == 15;
            bool counting = firstSide >= 0 && !completed;
            string key = "restartDisplayPrepare";
            if (completed)
            {
                key = "restartDone";
            }
            else if (counting)
            {
                key = "restartDisplaySync";
            }
            else if (ready)
            {
                key = "restartDisplayReady";
            }
            _header.text = side == 0 ? "MCC / A     DRIVE CONTROL" : "MCC / B     PRESSURE CONTROL";
            _state.text = Localize(key);
            Color color = ready || completed ? _green : _amber;
            _state.color = color;
            string a = Localize(
                (preparations & 3) == 3 ? "restartChannelReady" : "restartChannelWait"
            );
            string b = Localize(
                (preparations & 12) == 12 ? "restartChannelReady" : "restartChannelWait"
            );
            _channels.text = $"A  {a}     B  {b}";
            _footer.text = Localize(counting ? "restartDisplayCountdown" : "restartDisplayLink");
            int ticks = Mathf.Clamp(Mathf.CeilToInt((counting ? remaining : window) * 10f), 0, 999);
            if (completed)
            {
                ticks = 0;
            }
            for (int digit = 0; digit < 3; digit++)
            {
                int divisor = digit switch
                {
                    0 => 100,
                    1 => 10,
                    _ => 1,
                };
                int mask = ready || completed ? _digits[(ticks / divisor) % 10] : 0x40;
                for (int segment = 0; segment < 7; segment++)
                {
                    _segments[digit * 7 + segment].color =
                        (mask & (1 << segment)) != 0 ? color : _dark;
                }
            }
            _decimal.color = color;
        }

        private static string Localize(string key) =>
            LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
    }
}
