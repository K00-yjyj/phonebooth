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
