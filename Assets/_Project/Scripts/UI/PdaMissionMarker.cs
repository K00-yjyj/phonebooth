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
        TelephoneBattery,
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
                TelephoneBatteryMission => PdaMissionKind.TelephoneBattery,
                _ => PdaMissionKind.Other,
            };
        }

        public static string TitleKey(PdaMissionKind kind)
        {
            return "pdaMission" + kind;
        }

        // 완료한 미션은 색을 거의 빼고 어둡게 해서 한눈에 끝난 것을 알게 한다.
        public static Color CompletedColor(Color color)
        {
            float gray = color.grayscale;
            var faded = Color.Lerp(color, new Color(gray, gray, gray), 0.75f) * 0.42f;
            faded.a = color.a;
            return faded;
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
                PdaMissionKind.TelephoneBattery => new Color32(240, 190, 85, 255),
                _ => new Color32(84, 255, 161, 255),
            };
        }
    }
}
