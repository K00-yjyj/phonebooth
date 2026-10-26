using FactoryEscape.Escape;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    public sealed class RoundResultPlayerRow : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _outcome;

        public void Show(RoundPlayerResult result)
        {
            _name.text = PlayerNames.FromMember(result.Member);
            _outcome.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                EscapeResultScreen.OutcomeEntry(result.Outcome)
            );
            _outcome.color = EscapeResultScreen.OutcomeColor(result.Outcome);
        }
    }
}
