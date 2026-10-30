using System;
using System.Reflection;
using FactoryEscape.Missions;
using UnityEngine;

namespace FactoryEscape.UI
{
    public readonly struct PdaMissionDevice
    {
        public readonly string RoleKey;
        public readonly Vector3 Position;
        public readonly int Floor;
        public readonly bool Known;

        public PdaMissionDevice(PdaMapSource source, Transform device, string roleKey)
        {
            RoleKey = roleKey;
            Position = device != null ? device.position : Vector3.zero;
            Floor = device != null ? MissionDirector.Instance.FloorOf(Position) : -1;
            var room = device != null ? source.RoomAt(Floor, Position) : null;
            Known = room != null && room.Explored;
        }
    }

    public readonly struct PdaMissionPair
    {
        public readonly bool Paired;
        public readonly PdaMissionDevice First;
        public readonly PdaMissionDevice Second;

        public bool Known => First.Known || Second.Known;

        public PdaMissionPair(PdaMissionDevice first, PdaMissionDevice second)
        {
            Paired = true;
            First = first;
            Second = second;
        }
    }

    public readonly struct PdaMissionEntry
    {
        public readonly PdaMissionMarker Marker;
        public readonly PdaMissionPair Pair;

        public PdaMissionEntry(PdaMissionMarker marker, PdaMissionPair pair)
        {
            Marker = marker;
            Pair = pair;
        }
    }

    internal sealed class PdaMissionLinks
    {
        private InfoTerminal[] _terminals = Array.Empty<InfoTerminal>();
        private SwitchboardPanel[] _panels = Array.Empty<SwitchboardPanel>();
        private float _nextSearch;
        private Type _telephoneType;
        private PropertyInfo _firstBooth;
        private PropertyInfo _secondBooth;

        public void Refresh()
        {
            if (Time.unscaledTime < _nextSearch)
            {
                return;
            }
            _nextSearch = Time.unscaledTime + 0.5f;
            _terminals = UnityEngine.Object.FindObjectsByType<InfoTerminal>(
                FindObjectsSortMode.None
            );
            _panels = UnityEngine.Object.FindObjectsByType<SwitchboardPanel>(
                FindObjectsSortMode.None
            );
        }

        public PdaMissionPair Read(PdaMissionMarker marker, PdaMapSource source)
        {
            var mission = marker.Mission;
            if (marker.Kind == PdaMissionKind.SecurityCode || marker.Kind == PdaMissionKind.Valve)
            {
                Transform terminal = null;
                foreach (var candidate in _terminals)
                {
                    if (candidate != null && candidate.SourceMission == mission)
                    {
                        terminal = candidate.transform;
                        break;
                    }
                }
                bool code = marker.Kind == PdaMissionKind.SecurityCode;
                return new PdaMissionPair(
                    new PdaMissionDevice(
                        source,
                        terminal,
                        code ? "pdaPairCodeDisplay" : "pdaPairPressureDisplay"
                    ),
                    new PdaMissionDevice(
                        source,
                        mission.transform,
                        code ? "pdaPairCodeInput" : "pdaPairValve"
                    )
                );
            }
            if (marker.Kind == PdaMissionKind.Switchboard)
            {
                Transform second = null;
                foreach (var panel in _panels)
                {
                    if (panel != null && panel.SourceMission == mission && panel.Side == 1)
                    {
                        second = panel.transform;
                        break;
                    }
                }
                return new PdaMissionPair(
                    new PdaMissionDevice(source, mission.transform, "pdaPairSwitchboardA"),
                    new PdaMissionDevice(source, second, "pdaPairSwitchboardB")
                );
            }
            if (marker.Kind == PdaMissionKind.TelephoneLine)
            {
                // Its public booth references become available when the separate mission is integrated.
                var type = mission.GetType();
                if (_telephoneType != type)
                {
                    _telephoneType = type;
                    _firstBooth = type.GetProperty("First");
                    _secondBooth = type.GetProperty("Second");
                }
                var first = _firstBooth?.GetValue(mission) as Component;
                var second = _secondBooth?.GetValue(mission) as Component;
                return new PdaMissionPair(
                    new PdaMissionDevice(
                        source,
                        first != null ? first.transform : null,
                        "pdaPairTelephoneA"
                    ),
                    new PdaMissionDevice(
                        source,
                        second != null ? second.transform : null,
                        "pdaPairTelephoneB"
                    )
                );
            }
            return default;
        }
    }
}
