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

        [SerializeField]
        private GameKeyAction _keyAction;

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
            if (_localization == null)
            {
                _localization = GetComponent<LocalizeStringEvent>();
            }

            if (
                _localization.StringReference.TryGetValue("key", out var variable)
                && variable is StringVariable key
            )
            {
                key.Value = GameSettings.FormatKey(
                    _keyAction != null
                        ? GameSettings.GetKey(_keyAction)
                        : GameSettings.GetKey(_action)
                );
                _localization.RefreshString();
            }
        }

        public void SetAction(GameKeyAction action)
        {
            if (_keyAction != action)
            {
                _keyAction = action;
                RefreshKey();
            }
        }
    }
}
