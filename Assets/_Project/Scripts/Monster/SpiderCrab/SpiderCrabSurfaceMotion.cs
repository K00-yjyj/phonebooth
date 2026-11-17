using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // SpiderCrab 표면 이동 자세(키) 계산(S15P31E107-582). 경로망 검사와 이동기가 같은 키를 쓴다.
    // 기둥(SpiderCrabSurfaceNav.Column)은 바닥 자리(벽을 보고 섬)에서 벽까지의 단면이다. 모서리는 몸통 외곽선이
    // 두 면에서 간격만큼 떨어진 자리로 돌고, 벽 위에서는 머리를 위·아래 ↔ 옆으로 돌려 벽을 따라가는 자세(레인)로 바꾼다.
    public static class SpiderCrabSurfaceMotion
    {
        public struct Key
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public SpiderCrabSurfaceNav.Kind Surface;

            // 벽을 타고 내려가는 구간(빠른 하강 속도를 쓴다).
            public bool Down;
        }

        private const float CornerStep = 7.5f;

        public static Vector3 LanePoint(SpiderCrabSurfaceNav.Column column)
        {
            return WallPoint(column, column.LaneHeight);
        }

        public static Quaternion LaneRotation(SpiderCrabSurfaceNav.Column column, float direction)
        {
            return Quaternion.LookRotation(column.Along * Mathf.Sign(direction), column.Normal);
        }

        // 벽·천장 모서리를 넘어 천장에 막 올라선 자리(머리는 방 안쪽).
        public static Vector3 CeilingEntry(SpiderCrabSurfaceNav.Column column)
        {
            Vector2 pose = SpiderCrabBody.CornerPose(
                180f,
                false,
                false,
                column.Distance,
                column.Ceiling
            );
            return SectionPoint(column, pose.x, pose.y);
        }

        // 바닥 자리 → 바닥·벽 모서리 → 벽을 머리 위로 오름 → 옆으로 돌아 레인.
        public static void Climb(
            SpiderCrabSurfaceNav.Column column,
            List<Key> keys,
            float direction = 1f
        )
        {
            // 첫 자세(0도)는 바닥에서 벽을 보고 선 자리다. 머리(앞다리)가 벽에서 간격만큼 떨어진 곳이라 바닥 자리보다 뒤일 수 있다.
            for (float theta = 0f; theta <= 90.01f; theta += CornerStep)
            {
                Vector2 pose = SpiderCrabBody.CornerPose(
                    theta,
                    false,
                    true,
                    column.Distance,
                    column.Ceiling
                );
                SpiderCrabSurfaceNav.Kind surface =
                    theta < 1f ? SpiderCrabSurfaceNav.Kind.Floor : SpiderCrabSurfaceNav.Kind.Wall;
                Add(
                    keys,
                    SectionPoint(column, pose.x, pose.y),
                    SectionRotation(column, theta, false),
                    surface,
                    false
                );
            }

            Quaternion upward = Quaternion.LookRotation(Vector3.up, column.Normal);
            Add(
                keys,
                WallPoint(column, column.TurnUp),
                upward,
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
            Add(
                keys,
                WallPoint(column, column.TurnUp),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
            Add(
                keys,
                LanePoint(column),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
        }

        // 레인 → 머리를 아래로 돌려 벽을 내려감 → 바닥·벽 모서리 → 바닥 자리(벽을 등지고 섬).
        public static void Descend(
            SpiderCrabSurfaceNav.Column column,
            List<Key> keys,
            float direction = 1f
        )
        {
            Add(
                keys,
                LanePoint(column),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                true
            );
            Add(
                keys,
                WallPoint(column, column.TurnDown),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                true
            );
            Quaternion downward = Quaternion.LookRotation(Vector3.down, column.Normal);
            Add(
                keys,
                WallPoint(column, column.TurnDown),
                downward,
                SpiderCrabSurfaceNav.Kind.Wall,
                true
            );
            for (float theta = 90f; theta >= -0.01f; theta -= CornerStep)
            {
                Vector2 pose = SpiderCrabBody.CornerPose(
                    theta,
                    true,
                    true,
                    column.Distance,
                    column.Ceiling
                );
                SpiderCrabSurfaceNav.Kind surface =
                    theta < 1f ? SpiderCrabSurfaceNav.Kind.Floor : SpiderCrabSurfaceNav.Kind.Wall;
                Add(
                    keys,
                    SectionPoint(column, pose.x, pose.y),
                    SectionRotation(column, theta, true),
                    surface,
                    true
                );
            }

            // 마지막 자세(0도)가 착지 자리다. 꼬리가 벽에서 간격만큼 떨어진 곳이다.
        }

        // 바닥에서 벽을 보고 오르기 시작하는 자리.
        public static Vector3 FloorStart(SpiderCrabSurfaceNav.Column column)
        {
            Vector2 pose = SpiderCrabBody.CornerPose(
                0f,
                false,
                true,
                column.Distance,
                column.Ceiling
            );
            return SectionPoint(column, pose.x, pose.y);
        }

        // 레인 → 머리를 위로 돌려 벽을 오름 → 벽·천장 모서리 → 천장(머리는 방 안쪽).
        public static void LaneToCeiling(
            SpiderCrabSurfaceNav.Column column,
            List<Key> keys,
            float direction = 1f
        )
        {
            Quaternion upward = Quaternion.LookRotation(Vector3.up, column.Normal);
            Add(
                keys,
                LanePoint(column),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
            Add(
                keys,
                WallPoint(column, column.TurnUp),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
            Add(
                keys,
                WallPoint(column, column.TurnUp),
                upward,
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
            for (float theta = 90f; theta <= 180.01f; theta += CornerStep)
            {
                Vector2 pose = SpiderCrabBody.CornerPose(
                    theta,
                    false,
                    false,
                    column.Distance,
                    column.Ceiling
                );
                SpiderCrabSurfaceNav.Kind surface =
                    theta > 179f
                        ? SpiderCrabSurfaceNav.Kind.Ceiling
                        : SpiderCrabSurfaceNav.Kind.Wall;
                Add(
                    keys,
                    SectionPoint(column, pose.x, pose.y),
                    SectionRotation(column, theta, false),
                    surface,
                    false
                );
            }
        }

        // 천장(벽을 바라봄) → 벽·천장 모서리 → 머리를 아래로 벽을 내려감 → 옆으로 돌아 레인.
        public static void CeilingToLane(
            SpiderCrabSurfaceNav.Column column,
            List<Key> keys,
            float direction = 1f
        )
        {
            for (float theta = 180f; theta >= 89.99f; theta -= CornerStep)
            {
                Vector2 pose = SpiderCrabBody.CornerPose(
                    theta,
                    true,
                    false,
                    column.Distance,
                    column.Ceiling
                );
                SpiderCrabSurfaceNav.Kind surface =
                    theta > 179f
                        ? SpiderCrabSurfaceNav.Kind.Ceiling
                        : SpiderCrabSurfaceNav.Kind.Wall;
                Add(
                    keys,
                    SectionPoint(column, pose.x, pose.y),
                    SectionRotation(column, theta, true),
                    surface,
                    true
                );
            }

            Quaternion downward = Quaternion.LookRotation(Vector3.down, column.Normal);
            Add(
                keys,
                WallPoint(column, column.TurnDown),
                downward,
                SpiderCrabSurfaceNav.Kind.Wall,
                true
            );
            Add(
                keys,
                WallPoint(column, column.TurnDown),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                true
            );
            Add(
                keys,
                LanePoint(column),
                LaneRotation(column, direction),
                SpiderCrabSurfaceNav.Kind.Wall,
                false
            );
        }

        // 천장에서 벽으로 내려가기 시작하는 자리(벽을 바라봄).
        public static Vector3 CeilingExit(SpiderCrabSurfaceNav.Column column)
        {
            Vector2 pose = SpiderCrabBody.CornerPose(
                180f,
                true,
                false,
                column.Distance,
                column.Ceiling
            );
            return SectionPoint(column, pose.x, pose.y);
        }

        public static Quaternion FacingWallOnCeiling(SpiderCrabSurfaceNav.Column column)
        {
            return Quaternion.LookRotation(-column.Normal, Vector3.down);
        }

        public static Vector3 WallPoint(SpiderCrabSurfaceNav.Column column, float height)
        {
            return SectionPoint(column, column.Distance - SpiderCrabBody.Lift, height);
        }

        private static Vector3 SectionPoint(SpiderCrabSurfaceNav.Column column, float u, float v)
        {
            return column.Anchor - column.Normal * u + Vector3.up * v;
        }

        // 단면에서 θ만큼 젖힌 자세. 앞은 벽 쪽(0도) → 위(90도) → 방 안쪽(180도). reversed면 머리를 반대로 향한다.
        private static Quaternion SectionRotation(
            SpiderCrabSurfaceNav.Column column,
            float theta,
            bool reversed
        )
        {
            float radians = theta * Mathf.Deg2Rad;
            Vector3 toWall = -column.Normal;
            Vector3 forward = toWall * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
            Vector3 up = -toWall * Mathf.Sin(radians) + Vector3.up * Mathf.Cos(radians);
            return Quaternion.LookRotation(reversed ? -forward : forward, up);
        }

        private static void Add(
            List<Key> keys,
            Vector3 position,
            Quaternion rotation,
            SpiderCrabSurfaceNav.Kind surface,
            bool down
        )
        {
            keys.Add(
                new Key
                {
                    Position = position,
                    Rotation = rotation,
                    Surface = surface,
                    Down = down,
                }
            );
        }
    }
}
