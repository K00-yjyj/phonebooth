using System;
using UnityEngine;

namespace FactoryEscape.UI
{
    [Flags]
    public enum DiagnosticMetric
    {
        None = 0,
        Fps = 1,
        Ping = 2,
        Loss = 4,
        FrameTime = 8,
        Jitter = 16,
        Connection = 32,
        Bandwidth = 64,
        PacketRate = 128,
        PacketTotal = 256,
        Basic = Fps | Ping | Loss,
        All = 511,
    }

    public enum GameControlAction
    {
        MoveForward,
        MoveBackward,
        MoveLeft,
        MoveRight,
        Sprint,
        Interact,
        Slot1,
        Slot2,
        Slot3,
        Slot4,
        Crouch,
    }

    [Serializable]
    public struct ActionKeyBinding
    {
        public string Id;
        public KeyCode Key;
    }

    public enum GraphicsQuality
    {
        Low,
        Medium,
        High,
    }

    [Serializable]
    public sealed class GameSettingsData
    {
        public string Language = "en";
        public float MouseSensitivity = 1f;
        public bool ToggleCrouch;
        public float MasterVolume = 0.8f;
        public float MusicVolume = 0.5f;
        public float EffectsVolume = 0.8f;
        public float VoiceVolume = 1f;
        public float MicrophoneVolume = 1f;
        public float Brightness = 0.5f;
        public int FrameRate = 60;
        public GraphicsQuality Quality = GraphicsQuality.High;
        public int DiagnosticsDisplay = 1;
        public DiagnosticMetric DiagnosticsMetrics = DiagnosticMetric.Basic;

        public DiagnosticMetric VisibleDiagnostics =>
            DiagnosticsDisplay switch
            {
                1 => DiagnosticMetric.Basic,
                2 => DiagnosticMetric.All,
                3 => DiagnosticsMetrics,
                _ => DiagnosticMetric.None,
            };

        // 화면 모드(S15P31E107-465): 0 테두리 없는 창(기본), 1 전체 화면, 2 창. 순서는 설정 드롭다운과 같다.
        public int DisplayMode;

        // 해상도. 둘 다 0이면 모니터 기본 해상도를 쓴다.
        public int ResolutionWidth;
        public int ResolutionHeight;
        public string MicrophoneDevice = "";

        // 그래픽 API: 0 DirectX 11(기본), 1 DirectX 12. 실행할 때만 정해져 다음 실행부터 적용된다(GraphicsApiLauncher).
        public int GraphicsApi;
        public KeyCode[] Keys =
        {
            KeyCode.W,
            KeyCode.S,
            KeyCode.A,
            KeyCode.D,
            KeyCode.LeftShift,
            KeyCode.E,
            KeyCode.Alpha1,
            KeyCode.Alpha2,
            KeyCode.Alpha3,
            KeyCode.Alpha4,
            KeyCode.LeftControl,
        };
        public ActionKeyBinding[] ActionKeys = Array.Empty<ActionKeyBinding>();

        public GameSettingsData Copy()
        {
            var copy = (GameSettingsData)MemberwiseClone();
            copy.Keys = (KeyCode[])Keys.Clone();
            copy.ActionKeys = (ActionKeyBinding[])ActionKeys.Clone();
            return copy;
        }

        public KeyCode GetKey(GameKeyAction action)
        {
            foreach (var binding in ActionKeys)
            {
                if (binding.Id == action.Id)
                {
                    return binding.Key;
                }
            }

            return action.DefaultKey;
        }

        public void SetKey(GameKeyAction action, KeyCode key)
        {
            if (GetKey(action) == key)
            {
                return;
            }

            int index = Array.FindIndex(ActionKeys, binding => binding.Id == action.Id);
            if (index >= 0)
            {
                ActionKeys[index].Key = key;
            }
            else
            {
                Array.Resize(ref ActionKeys, ActionKeys.Length + 1);
                ActionKeys[ActionKeys.Length - 1] = new ActionKeyBinding
                {
                    Id = action.Id,
                    Key = key,
                };
            }

            Array.Sort(ActionKeys, (a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        public void Validate()
        {
            Language = Language == "ko" ? "ko" : "en";
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, 0.1f, 2f);
            MasterVolume = Mathf.Clamp01(MasterVolume);
            MusicVolume = Mathf.Clamp01(MusicVolume);
            EffectsVolume = Mathf.Clamp01(EffectsVolume);
            VoiceVolume = Mathf.Clamp01(VoiceVolume);
            MicrophoneVolume = Mathf.Clamp01(MicrophoneVolume);
            Brightness = Mathf.Clamp01(Brightness);
            MicrophoneDevice ??= "";
            if (
                FrameRate != 30
                && FrameRate != 60
                && FrameRate != 120
                && FrameRate != 144
                && FrameRate != -1
            )
            {
                FrameRate = 60;
            }

            DisplayMode = Mathf.Clamp(DisplayMode, 0, 2);
            if (Quality < GraphicsQuality.Low || Quality > GraphicsQuality.High)
            {
                Quality = GraphicsQuality.High;
            }
            DiagnosticsDisplay = Mathf.Clamp(DiagnosticsDisplay, 0, 3);
            DiagnosticsMetrics &= DiagnosticMetric.All;
            if (
                ResolutionWidth < 320
                || ResolutionHeight < 240
                || ResolutionWidth > 7680
                || ResolutionHeight > 4320
            )
            {
                ResolutionWidth = 0;
                ResolutionHeight = 0;
            }

            var defaults = new GameSettingsData();
            ActionKeys ??= Array.Empty<ActionKeyBinding>();
            for (int i = ActionKeys.Length - 1; i >= 0; i--)
            {
                var binding = ActionKeys[i];
                if (
                    string.IsNullOrEmpty(binding.Id)
                    || !Enum.IsDefined(typeof(KeyCode), binding.Key)
                    || binding.Key == KeyCode.None
                    || binding.Key >= KeyCode.Mouse0
                )
                {
                    var valid = new System.Collections.Generic.List<ActionKeyBinding>(ActionKeys);
                    valid.RemoveAt(i);
                    ActionKeys = valid.ToArray();
                }
            }

            if (Keys == null || Keys.Length != defaults.Keys.Length)
            {
                if (Keys != null)
                {
                    Array.Copy(Keys, defaults.Keys, Math.Min(Keys.Length, defaults.Keys.Length));
                }

                Keys = defaults.Keys;
            }
        }
    }
}
