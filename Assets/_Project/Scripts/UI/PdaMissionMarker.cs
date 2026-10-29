using FactoryEscape.Missions;
using UnityEngine;

namespace FactoryEscape.UI
{
    public enum PdaMissionKind
    {
        Repair,
        Valve,
        SecurityCode,
        Generator,
        GlassMaze,
        Switchboard,
        Restart,
        Other,
    }

    public readonly struct PdaMissionMarker
    {
        public readonly Mission Mission;
        public readonly int Number;
        public readonly int Floor;
        public readonly Vector3 Position;
        public readonly PdaMissionKind Kind;

        public bool Completed => Mission != null && Mission.IsCompleted;

        public PdaMissionMarker(Mission mission, int number)
        {
            Mission = mission;
            Number = number;
            Floor = mission.Floor;
            Position = mission.transform.position;
            Kind = mission switch
            {
                RepairMission => PdaMissionKind.Repair,
                ValveMission => PdaMissionKind.Valve,
                SecurityCodeMission => PdaMissionKind.SecurityCode,
                GeneratorMission => PdaMissionKind.Generator,
                GlassMazeMission => PdaMissionKind.GlassMaze,
                SwitchboardMission => PdaMissionKind.Switchboard,
                SynchronizedRestartMission => PdaMissionKind.Restart,
                _ => PdaMissionKind.Other,
            };
        }

        public static string TitleKey(PdaMissionKind kind)
        {
            return "pdaMission" + kind;
        }

        public static Color Tint(PdaMissionKind kind)
        {
            return kind switch
            {
                PdaMissionKind.Repair => new Color32(143, 180, 186, 255),
                PdaMissionKind.Valve => new Color32(147, 173, 145, 255),
                PdaMissionKind.SecurityCode => new Color32(203, 173, 128, 255),
                PdaMissionKind.Generator => new Color32(196, 160, 126, 255),
                PdaMissionKind.GlassMaze => new Color32(163, 158, 187, 255),
                PdaMissionKind.Switchboard => new Color32(164, 173, 160, 255),
                PdaMissionKind.Restart => new Color32(176, 163, 154, 255),
                _ => new Color32(155, 175, 163, 255),
            };
        }
    }
}
