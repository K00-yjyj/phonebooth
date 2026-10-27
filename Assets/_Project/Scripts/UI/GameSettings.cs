using System;
using UnityEngine;

namespace FactoryEscape.UI
{
    public static class GameSettings
    {
        public const string PreferenceKey = "FactoryEscape.Settings.v1";
        private static GameSettingsData _saved;
        private static GameSettingsData _current;

        public static event Action Changed;

        public static GameSettingsData Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _saved = null;
            _current = null;
            Changed = null;
        }

        public static GameSettingsData GetSaved()
        {
            EnsureLoaded();
            return _saved.Copy();
        }

        public static KeyCode GetKey(GameControlAction action)
        {
            return Current.Keys[(int)action];
        }

        public static KeyCode GetKey(GameKeyAction action)
        {
            return action != null ? Current.GetKey(action) : KeyCode.None;
        }

        public static KeyCode GetKey(string actionId)
        {
            return GetKey(GameKeyAction.Find(actionId));
        }

        public static bool HasKeyConflict(
            GameSettingsData settings,
            KeyCode key,
            int legacyIndex = -1,
            GameKeyAction action = null
        )
        {
            var spectatorOnly = action != null && action.SpectatorOnly;
            for (int i = 0; i < settings.Keys.Length; i++)
            {
                if (
                    !spectatorOnly
                    && i != legacyIndex
                    && !(
                        action?.Id == GameKeyAction.ItemUse && i == (int)GameControlAction.Interact
                    )
                    && IsConfigurableAction((GameControlAction)i)
                    && settings.Keys[i] == key
                )
                {
                    return true;
                }
            }

            foreach (var other in GameKeyAction.All)
            {
                if (
                    other != action
                    && !(
                        other.Id == GameKeyAction.ItemUse
                        && legacyIndex == (int)GameControlAction.Interact
                    )
                    && other.SpectatorOnly == spectatorOnly
                    && settings.GetKey(other) == key
                )
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsConfigurableAction(GameControlAction action)
        {
            // Slot1-4 retain their saved indices but no longer represent gameplay actions.
            return (action >= GameControlAction.MoveForward && action <= GameControlAction.Interact)
                || action == GameControlAction.Crouch;
        }

        public static string FormatKey(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
            {
                return ((int)key - (int)KeyCode.Alpha0).ToString();
            }

            return key switch
            {
                KeyCode.LeftShift => "L SHIFT",
                KeyCode.RightShift => "R SHIFT",
                KeyCode.LeftControl => "L CTRL",
                KeyCode.RightControl => "R CTRL",
                KeyCode.LeftAlt => "L ALT",
                KeyCode.RightAlt => "R ALT",
                _ => key.ToString().ToUpperInvariant(),
            };
        }

        public static void Preview(GameSettingsData settings)
        {
            EnsureLoaded();
            settings.Validate();
            _current = settings.Copy();
            Changed?.Invoke();
        }

        public static bool HasUnsavedChanges(GameSettingsData settings)
        {
            EnsureLoaded();
            return JsonUtility.ToJson(settings) != JsonUtility.ToJson(_saved);
        }

        public static void Save(GameSettingsData settings)
        {
            Preview(settings);
            _saved = _current.Copy();
            PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(_saved));
            PlayerPrefs.Save();
        }

        public static void SaveLanguage(string language)
        {
            EnsureLoaded();
            language = language == "ko" ? "ko" : "en";
            _saved.Language = language;
            _current.Language = language;
            PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(_saved));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_saved != null)
            {
                return;
            }

            _saved = new GameSettingsData();
            var json = PlayerPrefs.GetString(PreferenceKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(json, _saved);
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("Saved settings could not be read. Defaults will be used.");
                    _saved = new GameSettingsData();
                }
            }

            _saved.Validate();
            _current = _saved.Copy();
        }
    }
}
