using TMPro;
using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class DossierSupplyKey : MonoBehaviour
    {
        [SerializeField]
        private string _actionId;

        [SerializeField]
        private string _format = "{0}";

        public void Initialize(string id, string format = "{0}")
        {
            _actionId = id;
            _format = format;
        }

        private void OnEnable()
        {
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameSettings.Changed -= Refresh;

        private void Refresh()
        {
            var key = string.IsNullOrEmpty(_actionId)
                ? GameSettings.GetKey(GameControlAction.Interact)
                : GameSettings.GetKey(_actionId);
            GetComponent<TMP_Text>().text = string.Format(_format, GameSettings.FormatKey(key));
        }
    }
}
