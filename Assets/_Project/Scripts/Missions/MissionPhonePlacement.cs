using FactoryEscape.Telephone;
using UnityEngine;

namespace FactoryEscape.Missions
{
    // Reserve map markers before the scene-loaded callbacks finish spawning actual booths.
    internal static class MissionPhonePlacement
    {
        public static bool IsAvailable(Transform marker)
        {
            foreach (var mission in Mission.All)
            {
                if (
                    mission is SwitchboardMission board && board.UsesPhoneMarker(marker)
                    || mission is TelephoneBatteryMission battery && battery.UsesPhoneMarker(marker)
                )
                {
                    return false;
                }
            }
            return true;
        }

        public static TelephoneBooth Resolve(Transform marker)
        {
            if (marker == null)
            {
                return null;
            }
            foreach (var booth in TelephoneBooth.All)
            {
                var offset = booth.transform.position - marker.position;
                if (
                    new Vector2(offset.x, offset.z).sqrMagnitude < 0.01f
                    && Mathf.Abs(offset.y) < 4f
                )
                {
                    return booth;
                }
            }
            return null;
        }
    }
}
