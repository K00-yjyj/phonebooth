using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 오피스녀 원래 머리카락 뼈(Hair_*)와 촉수 뼈(Tentacle_*)를 애니메이션 위에 살짝 흔들리게 한다.
    // 마디 끝이 용수철처럼 애니메이션 자세를 늦게 따라가고, 그 차이만큼 마디를 최대 몇 도만 돌린다. 보이는 연출이라 피어마다 각자 계산한다.
    // 긴 머리(OfficeGirlHairGrowth)와 같은 느낌으로 걸을 때 차분하게 따라오게 맞춘다.
    [DefaultExecutionOrder(100)]
    public sealed class OfficeGirlHairSway : MonoBehaviour
    {
        private static readonly string[] _chainPrefixes =
        {
            "Hair_Back_Center_",
            "Hair_Back_L_",
            "Hair_Back_R_",
            "Hair_Side_L_",
            "Hair_Side_R_",
            "Hair_Tail_L_",
            "Hair_Tail_R_",
            "Hair_Face_L_",
            "Hair_Face_R_",
            "Tentacle_L_Upper_",
            "Tentacle_R_Upper_",
            "Tentacle_L_Mid_",
            "Tentacle_R_Mid_",
        };

        // 용수철 세기와 감쇠. 세기가 클수록 빨리 제자리로 오고, 감쇠가 클수록 출렁임 없이 멈춘다.
        [SerializeField, Min(1f)]
        private float _stiffness = 70f;

        [SerializeField, Min(0f)]
        private float _damping = 12f;

        // 마디마다 애니메이션에서 벗어날 수 있는 최대 각도. 머리카락과 촉수를 따로 둔다.
        [SerializeField, Range(0f, 45f)]
        private float _maxHairAngle = 9f;

        [SerializeField, Range(0f, 45f)]
        private float _maxTentacleAngle = 5f;

        private sealed class Joint
        {
            public Transform Bone;
            public Transform Child;
            public Vector3 Position;
            public Vector3 Velocity;
            public float MaxAngle;
        }

        private readonly List<Joint> _joints = new List<Joint>();
        private bool _started;

        private void Awake()
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                bones[bone.name] = bone;
            }

            foreach (string prefix in _chainPrefixes)
            {
                float maxAngle = prefix.StartsWith("Tentacle") ? _maxTentacleAngle : _maxHairAngle;
                for (int i = 1; bones.TryGetValue($"{prefix}{i:00}", out var bone); i++)
                {
                    if (bones.TryGetValue($"{prefix}{i + 1:00}", out var child))
                    {
                        _joints.Add(
                            new Joint
                            {
                                Bone = bone,
                                Child = child,
                                MaxAngle = maxAngle,
                            }
                        );
                    }
                }
            }
        }

        private void OnEnable()
        {
            _started = false;
        }

        // 애니메이션이 뼈를 놓은 뒤 돌린다. 사슬은 뿌리에서 끝 순서로 들어 있어 부모를 먼저 돌린다.
        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            foreach (var joint in _joints)
            {
                Vector3 target = joint.Child.position;
                if (!_started || (joint.Position - target).sqrMagnitude > 1f)
                {
                    joint.Position = target;
                    joint.Velocity = Vector3.zero;
                    continue;
                }

                Vector3 acceleration =
                    (target - joint.Position) * _stiffness - joint.Velocity * _damping;
                joint.Velocity += acceleration * dt;
                joint.Position += joint.Velocity * dt;

                Vector3 origin = joint.Bone.position;
                Vector3 animated = target - origin;
                Vector3 lagged = joint.Position - origin;
                if (animated.sqrMagnitude < 1e-8f || lagged.sqrMagnitude < 1e-8f)
                {
                    continue;
                }

                Quaternion offset = Quaternion.FromToRotation(animated, lagged);
                offset.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f)
                {
                    angle -= 360f;
                }

                if (Mathf.Abs(angle) < 0.01f)
                {
                    continue;
                }

                angle = Mathf.Clamp(angle, -joint.MaxAngle, joint.MaxAngle);
                joint.Bone.rotation = Quaternion.AngleAxis(angle, axis) * joint.Bone.rotation;
            }

            _started = true;
        }
    }
}
