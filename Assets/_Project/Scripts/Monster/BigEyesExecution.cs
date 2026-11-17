using System;
using FactoryEscape.Hiding;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    internal struct BigEyesExecution : INetworkSerializable, IEquatable<BigEyesExecution>
    {
        internal const float Stare = .70f;
        internal const float Open = 1.45f;
        internal const float Swallow = 1.62f;
        internal const float Inside = 2.30f;
        internal const float GrabStart = .24f;
        internal const float GrabContact = .62f;
        internal const float PullEnd = 1.30f;
        internal const float BiteWindup = 1.34f;
        internal const float BiteLunge = 1.66f;
        internal const float BiteContact = 1.96f;
        internal const float Release = 2.42f;
        internal const float End = 2.76f;

        internal const float BarrelLiftStart = .86f;
        internal const float BarrelLiftTop = 1.32f;
        internal const float BarrelCrossEnd = 1.79f;
        internal const float BarrelPullEnd = 2.16f;

        internal double Started;
        internal NetworkObjectReference Monster;
        internal Vector3 Facing;
        internal Vector3 VictimStart;
        internal Vector3 BitePosition;
        internal bool FromHideout;
        internal Vector3 BarrelRim;

        internal bool FromBarrel => BarrelRim != Vector3.zero;
        internal float ReleaseTime => Release + (FromBarrel ? BarrelPullEnd - PullEnd : 0f);
        internal float EndTime => End + (FromBarrel ? BarrelPullEnd - PullEnd : 0f);

        internal float BiteTime(float time) => FromBarrel ? time - (BarrelPullEnd - PullEnd) : time;

        internal void BarrelPull(float time, out float lift, out float cross, out float lower)
        {
            lift = Ease(time, BarrelLiftStart, BarrelLiftTop);
            cross = Ease(time, BarrelLiftTop, BarrelCrossEnd);
            lower = Ease(time, BarrelCrossEnd - .12f, BarrelPullEnd);
        }

        internal static BigEyesExecution Start(
            NetworkObject monster,
            Vector3 target,
            IHidingSpot hideout,
            Vector3 monsterPosition
        )
        {
            Transform root = monster.transform;
            Vector3 start = target;
            Vector3 bitePosition = target;
            Vector3 rim = Vector3.zero;
            if (hideout is HidingBarrel barrel)
            {
                Transform opening = hideout.Root;
                // Reach over the front rim and pull the victim toward the open side.
                Vector3 exit = barrel.EjectionPosition;
                float edge = Vector3.Distance(opening.position, exit) - .50f;
                bitePosition = Vector3.Lerp(exit, monsterPosition, .47f);
                float side = Vector3.Dot(bitePosition - opening.position, opening.right);
                bitePosition += opening.right * Mathf.Max(0f, edge + .15f - side);
                Vector3 exitDirection = Vector3
                    .ProjectOnPlane(bitePosition - opening.position, Vector3.up)
                    .normalized;
                Vector3 reachDirection = Vector3
                    .ProjectOnPlane(monsterPosition - opening.position, Vector3.up)
                    .normalized;
                start = opening.position + reachDirection * (edge * .41f);
                start.y = barrel.RimHeight - 1.68f;
                rim = opening.position + exitDirection * edge;
                rim.y = barrel.RimHeight;
            }
            else if (hideout != null)
            {
                // Bring the player through the center of the open cabinet doors.
                Transform opening = hideout.Root;
                bitePosition = opening.position + opening.forward * .88f;
            }

            if (
                hideout != null
                && NavMesh.SamplePosition(bitePosition, out var floor, .32f, NavMesh.AllAreas)
                && Vector3.ProjectOnPlane(floor.position - bitePosition, Vector3.up).sqrMagnitude
                    < .04f
            )
            {
                bitePosition.y = floor.position.y;
            }

            Vector3 facing = Vector3
                .ProjectOnPlane(bitePosition - monsterPosition, Vector3.up)
                .normalized;
            if (facing == Vector3.zero)
            {
                facing = root.forward;
            }

            return new BigEyesExecution
            {
                Started = monster.NetworkManager.ServerTime.Time,
                Monster = new NetworkObjectReference(monster),
                Facing = facing,
                VictimStart = start,
                BitePosition = bitePosition,
                FromHideout = hideout != null,
                BarrelRim = rim,
            };
        }

        internal static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref Started);
            serializer.SerializeValue(ref Monster);
            serializer.SerializeValue(ref Facing);
            serializer.SerializeValue(ref VictimStart);
            serializer.SerializeValue(ref BitePosition);
            serializer.SerializeValue(ref FromHideout);
            serializer.SerializeValue(ref BarrelRim);
        }

        public bool Equals(BigEyesExecution other) =>
            Started == other.Started
            && Monster.Equals(other.Monster)
            && Facing.Equals(other.Facing)
            && VictimStart.Equals(other.VictimStart)
            && BitePosition.Equals(other.BitePosition)
            && FromHideout == other.FromHideout
            && BarrelRim.Equals(other.BarrelRim);
    }
}
