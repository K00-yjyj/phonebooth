using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(TMP_Text))]
    public sealed class DossierText : MonoBehaviour
    {
        [SerializeField]
        private string _korean;

        [SerializeField]
        private string _english;
        private TMP_Text _text;

        public static bool Korean => LocalizationSettings.SelectedLocale?.Identifier.Code == "ko";

        public void Set(string korean, string english)
        {
            _korean = korean;
            _english = english;
            Refresh(null);
        }

        private void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += Refresh;
            Refresh(null);
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= Refresh;
        }

        private void Refresh(Locale locale)
        {
            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }
            _text.text = Korean ? _korean : _english;
        }
    }
}
