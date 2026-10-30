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
        TelephoneLine,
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
            : this(mission, number, mission.transform.position) { }

        public PdaMissionMarker(Mission mission, int number, Vector3 position)
        {
            Mission = mission;
            Number = number;
            Floor = MissionDirector.Instance.FloorOf(position);
            Position = position;
            Kind = mission switch
            {
                RepairMission => PdaMissionKind.Repair,
                ValveMission => PdaMissionKind.Valve,
                SecurityCodeMission => PdaMissionKind.SecurityCode,
                GeneratorMission => PdaMissionKind.Generator,
                GlassMazeMission => PdaMissionKind.GlassMaze,
                SwitchboardMission => PdaMissionKind.Switchboard,
                // The new mission is developed separately and is not yet part of this branch.
                _ when mission.GetType().FullName
                        == "FactoryEscape.Missions.TelephoneLineMission" =>
                    PdaMissionKind.TelephoneLine,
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
                PdaMissionKind.Repair => new Color32(240, 232, 210, 255),
                PdaMissionKind.Valve => new Color32(66, 178, 215, 255),
                PdaMissionKind.SecurityCode => new Color32(255, 216, 74, 255),
                PdaMissionKind.Generator => new Color32(64, 153, 255, 255),
                PdaMissionKind.GlassMaze => new Color32(169, 155, 221, 255),
                PdaMissionKind.Switchboard => new Color32(183, 222, 98, 255),
                PdaMissionKind.TelephoneLine => new Color32(240, 95, 85, 255),
                _ => new Color32(84, 255, 161, 255),
            };
        }
    }
}
