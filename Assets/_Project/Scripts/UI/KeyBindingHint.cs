using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LocalizeStringEvent))]
    public sealed class KeyBindingHint : MonoBehaviour
    {
        [SerializeField]
        private GameControlAction _action = GameControlAction.Interact;

        private LocalizeStringEvent _localization;

        private void Awake()
        {
            _localization = GetComponent<LocalizeStringEvent>();
        }

        private void OnEnable()
        {
            GameSettings.Changed += RefreshKey;
            RefreshKey();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= RefreshKey;
        }

        private void RefreshKey()
        {
            if (
                _localization.StringReference.TryGetValue("key", out var variable)
                && variable is StringVariable key
            )
            {
                key.Value = GameSettings.FormatKey(GameSettings.GetKey(_action));
                _localization.RefreshString();
            }
        }
    }
}
