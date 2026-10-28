using System;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using UnityEngine;

namespace FactoryEscape.Missions
{
    internal static class RestartDevicePlacement
    {
        private const float SideOffset = 1.8f;
        private const float WallClearance = 0.43f;

        public static bool TryPose(Vector3 phonePosition, Quaternion phoneRotation, out Pose pose)
        {
            pose = default;
            Vector3 forward = phoneRotation * Vector3.forward;
            Vector3 origin = phonePosition + phoneRotation * new Vector3(SideOffset, 1.5f, 1f);
            if (!FindWall(origin, forward, out var wall))
            {
                return false;
            }
            foreach (float x in new[] { 0.85f, 2.55f })
            {
                foreach (float y in new[] { 0.4f, 2.75f })
                {
                    Vector3 sample = phonePosition + phoneRotation * new Vector3(x, y, 1f);
                    if (
                        !FindWall(sample, forward, out var support)
                        || Mathf.Abs(Vector3.Dot(support.point - wall.point, forward)) > 0.08f
                    )
                    {
                        return false;
                    }
                }
            }
            // Reserve the cabinet footprint and the path from the door to the controls.
            if (
                !Clear(
                    phonePosition,
                    phoneRotation,
                    new Vector3(1.55f, 1.3f, 0.15f),
                    new Vector3(0.8f, 1.05f, 0.3f)
                )
                || !Clear(
                    phonePosition,
                    phoneRotation,
                    new Vector3(1.1f, 1.1f, 1.25f),
                    new Vector3(1.05f, 0.8f, 0.6f)
                )
            )
            {
                return false;
            }
            pose = new Pose(
                wall.point - Vector3.up * 1.5f + forward * WallClearance,
                phoneRotation * Quaternion.Euler(0, 180, 0)
            );
            return true;
        }

        private static bool FindWall(Vector3 origin, Vector3 forward, out RaycastHit wall)
        {
            wall = default;
            float nearest = float.MaxValue;
            foreach (
                var hit in Physics.RaycastAll(
                    origin,
                    -forward,
                    2f,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (
                    hit.collider.name.StartsWith("Wall_Part", StringComparison.Ordinal)
                    && Vector3.Dot(hit.normal, forward) > 0.98f
                    && hit.distance < nearest
                )
                {
                    wall = hit;
                    nearest = hit.distance;
                }
            }
            return nearest < float.MaxValue;
        }

        private static bool Clear(
            Vector3 position,
            Quaternion rotation,
            Vector3 center,
            Vector3 halfSize
        )
        {
            foreach (
                var collider in Physics.OverlapBox(
                    position + rotation * center,
                    halfSize,
                    rotation,
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (
                    collider.GetComponentInParent<TelephoneBooth>() == null
                    && collider.GetComponentInParent<FirstPersonPlayerController>() == null
                )
                {
                    return false;
                }
            }
            return true;
        }
    }
}
