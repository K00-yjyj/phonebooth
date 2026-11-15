using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // SpiderCrab이 벽·천장·모서리에 붙어 있거나 떨어지는 동안 다리 8개를 주변 면(바닥·벽·천장)에 맞춘다(S15P31E107-582).
    // 면은 SpiderCrabSurfaceCrawl이 알려 준다. 원본 Walk·Scuttle 애니메이션이 정한 다리 자세 위에 덧씌운다.
    // - 벽을 오르내리는 동안(Climb·Descend): 다리 끝을 표면에 고정해 두었다가, 몸이 멀어지면 크게 들어 올려 진행 방향 앞으로 옮겨 짚는다.
    //   다리는 좌우가 엇갈린 두 무리(L1·R2·L3·R4 / R1·L2·R3·L4)로 번갈아 걷고, 걸음마다 문턱·속도·높이를 조금씩 바꿔 불규칙하게 한다.
    //   모서리를 도는 동안에는 다리를 몸 쪽으로 접고 걸음을 낮췄다가, 벽·천장에 붙으면 다시 넓게 뻗는다.
    // - 천장·떨어지는 중: 디딘 다리만 표면에 닿게 하고 들린 다리는 애니메이션 높이를 둔다.
    // 다리 끝과 관절은 실제 메시에서 잰 다리 굵기만큼 어느 면에서든 떨어지게 하고, 관절은 애니메이션 자세에서 MaxJointBendDegrees까지만 돈다.
    // 바닥 이동(평소)에서는 손대지 않는다. 보이는 모습만 바꾸므로 모든 피어가 각자 계산한다.
    [DefaultExecutionOrder(60)]
    [RequireComponent(typeof(SpiderCrabSurfaceCrawl))]
    public sealed class SpiderCrabLegGrounding : MonoBehaviour
    {
        private const int MaxPlanes = 4;
        private const int Iterations = 6;
        private const float MaxJointStepDegrees = 30f;
        private const float Tolerance = 0.008f;

        // 관절이 애니메이션 자세에서 벗어날 수 있는 최대 각도. 크게 움직여도 다리가 꺾이거나 뒤집히지 않게 한다.
        private const float MaxJointBendDegrees = 90f;

        // 다리 끝을 면에서 띄울 거리. 관절은 메시에서 잰 굵기 + 이 값만큼 띄운다.
        private const float ContactGap = 0.04f;
        private const float JointExtraGap = 0.015f;

        // 다리 끝이 몸 기준으로 이 높이보다 낮으면 디딘 다리로 본다. 애니메이션의 최저 높이를 따라 천천히 맞춘다.
        private const float StanceBand = 0.04f;
        private const float BaselineRise = 0.05f;

        // 벽 걸음. 고정된 다리 끝이 쉬는 자리에서 이만큼 멀어지면 걸음을 뗀다(다리마다·걸음마다 0.75~1.3배).
        private const float StepThreshold = 0.42f;
        private const float MaxLockDistance = 0.95f;
        private const float StepOvershoot = 0.32f;
        private const float MaxStepLength = 1.0f;
        private const float StepHeightMin = 0.28f;
        private const float StepHeightMax = 0.45f;
        private const float KneeLiftRatio = 0.55f;

        // 오를 때는 무겁게 끌어올리고, 내려갈 때는 빠르게 움켜쥔다.
        private static readonly Vector2 _climbStepSeconds = new Vector2(0.17f, 0.27f);
        private static readonly Vector2 _descendStepSeconds = new Vector2(0.12f, 0.19f);

        // 모서리에서 다리를 몸 쪽으로 접는 비율과, 벽·천장에 붙었을 때 넓게 뻗는 비율.
        private const float FoldScale = 0.62f;
        private const float StretchScale = 1.12f;

        // 다른 면이 몸 기준점에서 FoldStartDistance + FoldRange 안으로 들어오면 접기 시작해 FoldStartDistance에서 다 접는다.
        private const float FoldStartDistance = 0.8f;
        private const float FoldRange = 1.0f;

        private sealed class Leg
        {
            public Transform[] Joints;
            public Vector3 TipLocal;
            public float[] Margins;
            public Quaternion[] Animated;
            public int Group;
            public float Baseline = float.MaxValue;
            public bool Planted;
            public Vector3 Plant;
            public bool Stepping;
            public Vector3 StepFrom;
            public Vector3 StepTo;
            public float StepTime;
            public float StepSeconds;
            public float StepHeight;
            public float ThresholdScale = 1f;
        }

        private readonly List<Leg> _legs = new List<Leg>();
        private readonly Plane[] _planes = new Plane[MaxPlanes];
        private readonly int[] _stepping = new int[2];
        private SpiderCrabSurfaceCrawl _crawl;
        private float _weight;
        private float _fold;
        private Vector3 _lastOrigin;

        // 확인용: 지금까지 뗀 걸음 수와 지금 표면을 짚고 있는 다리 수.
        public int StepCount { get; private set; }
        public int PlantedCount { get; private set; }

        // 0이면 벽·천장에 똑바로 붙어 있고, 1이면 모서리 한가운데(두 면 사이 45도)다. 몸통 흔들림·다리 접기에 쓴다.
        public float CornerFactor { get; private set; }

        private void Awake()
        {
            _crawl = GetComponent<SpiderCrabSurfaceCrawl>();
            var renderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            {
                byName[bone.name] = bone;
            }

            foreach (string side in new[] { "L", "R" })
            {
                for (int index = 1; index <= 4; index++)
                {
                    var joints = new Transform[4];
                    bool complete = true;
                    for (int j = 0; j < 4; j++)
                    {
                        complete &= byName.TryGetValue(
                            $"Leg_{side}{index}_0{j + 1}",
                            out joints[j]
                        );
                    }

                    if (!complete)
                    {
                        continue;
                    }

                    Vector3 tip = FindTip(renderer, joints);
                    _legs.Add(
                        new Leg
                        {
                            Joints = joints,
                            TipLocal = tip,
                            Margins = MeasureThickness(renderer, joints, tip),
                            Animated = new Quaternion[joints.Length],
                            // 좌우가 엇갈린 두 무리: L1·R2·L3·R4 / R1·L2·R3·L4.
                            Group = ((side == "L" ? 0 : 1) + index) % 2,
                        }
                    );
                }
            }
        }

        // 마지막 관절에 묶인 정점 중 관절에서 가장 먼 점을 다리 끝으로 쓴다(마지막 관절 뒤로 뼈가 없다).
        private static Vector3 FindTip(SkinnedMeshRenderer renderer, Transform[] joints)
        {
            Transform last = joints[joints.Length - 1];
            Vector3 fallback = last.InverseTransformPoint(
                last.position + (last.position - joints[joints.Length - 2].position) * 0.5f
            );
            if (renderer == null || renderer.sharedMesh == null)
            {
                return fallback;
            }

            Mesh mesh = renderer.sharedMesh;
            int boneIndex = System.Array.IndexOf(renderer.bones, last);
            if (boneIndex < 0)
            {
                return fallback;
            }

            // bindpose는 메시 공간 → 뼈 로컬 공간이므로 곱한 결과를 뼈 로컬 좌표로 바로 쓴다.
            Matrix4x4 bind = mesh.bindposes[boneIndex];
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Vector3 best = fallback;
            float bestDistance = -1f;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != boneIndex || weights[i].weight0 < 0.5f)
                {
                    continue;
                }

                Vector3 local = bind.MultiplyPoint3x4(vertices[i]);
                if (local.sqrMagnitude > bestDistance)
                {
                    bestDistance = local.sqrMagnitude;
                    best = local;
                }
            }

            return best;
        }

        // 관절마다 그 뼈에 묶인 정점이 뼈 축(다음 관절·다리 끝 방향)에서 떨어진 최대 거리 = 그 마디의 굵기(반지름).
        // 관절을 면에서 이 굵기만큼 띄우면 마디 전체(두 관절 사이 원통)가 면 밖에 있다.
        private static float[] MeasureThickness(
            SkinnedMeshRenderer renderer,
            Transform[] joints,
            Vector3 tipLocal
        )
        {
            var margins = new float[joints.Length];
            for (int j = 0; j < joints.Length; j++)
            {
                margins[j] = 0.06f;
            }

            if (renderer == null || renderer.sharedMesh == null)
            {
                return margins;
            }

            Mesh mesh = renderer.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            for (int j = 0; j < joints.Length; j++)
            {
                int boneIndex = System.Array.IndexOf(renderer.bones, joints[j]);
                if (boneIndex < 0)
                {
                    continue;
                }

                Vector3 axis =
                    j < joints.Length - 1
                        ? joints[j].InverseTransformPoint(joints[j + 1].position)
                        : tipLocal;
                if (axis.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                Matrix4x4 bind = mesh.bindposes[boneIndex];
                float radius = 0f;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (weights[i].boneIndex0 != boneIndex || weights[i].weight0 < 0.5f)
                    {
                        continue;
                    }

                    Vector3 local = bind.MultiplyPoint3x4(vertices[i]);
                    float along = Mathf.Clamp(Vector3.Dot(local, axis) / axis.sqrMagnitude, 0f, 1f);
                    radius = Mathf.Max(radius, (local - axis * along).magnitude);
                }

                margins[j] = Mathf.Clamp(radius, 0.03f, 0.2f) + JointExtraGap;
            }

            return margins;
        }

        private void LateUpdate()
        {
            _weight = Mathf.MoveTowards(_weight, _crawl.SurfaceWeight, Time.deltaTime * 4f);
            int planeCount = _weight > 0.001f ? _crawl.GetSurfacePlanes(_planes) : 0;
            Vector3 origin = _crawl.BodyOrigin;
            Vector3 bodyVelocity =
                Time.deltaTime > 0f ? (origin - _lastOrigin) / Time.deltaTime : Vector3.zero;
            _lastOrigin = origin;
            if (planeCount == 0)
            {
                foreach (Leg leg in _legs)
                {
                    leg.Baseline = float.MaxValue;
                    leg.Planted = false;
                    leg.Stepping = false;
                }

                CornerFactor = 0f;
                PlantedCount = 0;
                return;
            }

            Vector3 up = _crawl.BodyUp;

            // 몸이 붙은 면: 법선이 몸 위쪽과 가장 비슷한 면. 모서리 중간·떨어지는 중처럼 어느 면과도 나란하지 않으면 없다.
            int home = -1;
            float best = float.MinValue;
            for (int i = 0; i < planeCount; i++)
            {
                float alignment = Vector3.Dot(_planes[i].normal, up);
                if (alignment > best)
                {
                    best = alignment;
                    home = i;
                }
            }

            CornerFactor = Mathf.Clamp01((1f - best) / (1f - 0.7071f));
            if (best < 0.5f)
            {
                home = -1;
            }

            // 다리를 접는 정도: 모서리 각도뿐 아니라 붙은 면 말고 다른 면(곧 넘어갈 면)에 몸이 가까워지면 미리 접는다.
            _fold = CornerFactor;
            for (int i = 0; i < planeCount; i++)
            {
                if (i == home)
                {
                    continue;
                }

                float distance = _planes[i].GetDistanceToPoint(origin);
                _fold = Mathf.Max(
                    _fold,
                    Mathf.Clamp01(1f - (distance - FoldStartDistance) / FoldRange)
                );
            }

            bool walking =
                _crawl.CurrentMode
                is SpiderCrabSurfaceCrawl.Mode.Climb
                    or SpiderCrabSurfaceCrawl.Mode.Descend
                    or SpiderCrabSurfaceCrawl.Mode.Wall
                    or SpiderCrabSurfaceCrawl.Mode.Ceiling;
            bool descending = _crawl.CurrentMode == SpiderCrabSurfaceCrawl.Mode.Descend;
            _stepping[0] = 0;
            _stepping[1] = 0;
            foreach (Leg leg in _legs)
            {
                if (leg.Stepping)
                {
                    _stepping[leg.Group]++;
                }
            }

            int planted = 0;
            foreach (Leg leg in _legs)
            {
                for (int j = 0; j < leg.Joints.Length; j++)
                {
                    leg.Animated[j] = leg.Joints[j].localRotation;
                }

                Vector3 target;
                float kneeLift = 0f;
                if (walking && home >= 0)
                {
                    target = Walk(
                        leg,
                        origin,
                        up,
                        home,
                        planeCount,
                        bodyVelocity,
                        descending,
                        out kneeLift
                    );
                }
                else
                {
                    leg.Planted = false;
                    leg.Stepping = false;
                    target = Settle(leg, origin, up, home, planeCount);
                }

                Pose(leg, target, kneeLift, planeCount);
                if (!leg.Stepping && IsTouching(leg, planeCount))
                {
                    planted++;
                }
            }

            PlantedCount = planted;
        }

        // 천장·떨어지는 중: 들린 높이만 애니메이션대로 두고 디딘 다리는 붙은 면에 닿게 한다.
        private Vector3 Settle(Leg leg, Vector3 origin, Vector3 up, int home, int planeCount)
        {
            Vector3 tip = TipOf(leg);
            float lift = LiftOf(leg, tip, origin, up);
            Vector3 target = tip;
            if (home >= 0)
            {
                Plane plane = _planes[home];
                target += plane.normal * (lift + ContactGap - plane.GetDistanceToPoint(target));
            }

            return PushOutOfPlanes(target, planeCount, ContactGap);
        }

        // 벽 걸음: 고정 → 크게 들어 올려 앞으로 → 짚고 고정.
        private Vector3 Walk(
            Leg leg,
            Vector3 origin,
            Vector3 up,
            int home,
            int planeCount,
            Vector3 bodyVelocity,
            bool descending,
            out float kneeLift
        )
        {
            kneeLift = 0f;
            Plane plane = _planes[home];
            Vector3 tip = TipOf(leg);
            LiftOf(leg, tip, origin, up);

            // 쉬는 자리: 애니메이션의 다리 끝을 붙은 면에 내린 점을 엉덩이 기준으로 접거나(모서리) 넓게 뻗는다(벽·천장).
            Vector3 hip = leg.Joints[0].position;
            float reach = Mathf.Lerp(StretchScale, FoldScale, _fold);
            Vector3 rest = plane.ClosestPointOnPlane(tip);
            Vector3 fromHip = Vector3.ProjectOnPlane(rest - hip, plane.normal);
            rest = plane.ClosestPointOnPlane(hip) + fromHip * reach + plane.normal * ContactGap;
            rest = PushOutOfPlanes(rest, planeCount, ContactGap);

            Vector3 travel = Vector3.ProjectOnPlane(bodyVelocity, plane.normal);
            // 빨리 움직일수록 걸음을 짧은 시간에, 더 멀리 내딛는다(미끄러지지 않게 고정 거리도 늘린다).
            float pace = Mathf.Clamp(travel.magnitude / 2.4f, 1f, 2f);
            Vector3 lead =
                travel.sqrMagnitude > 0.01f
                    ? travel.normalized * (StepOvershoot * pace)
                    : Vector3.zero;

            if (!leg.Planted)
            {
                leg.Planted = true;
                leg.Plant = rest;
                leg.ThresholdScale = Random.Range(0.75f, 1.3f);
            }

            if (leg.Stepping)
            {
                // 짚을 자리는 몸을 따라 계속 앞으로 옮긴다(걸음 도중 몸이 움직이므로).
                leg.StepTo = ClampStep(leg.StepFrom, rest + lead, pace);
                leg.StepTime += Time.deltaTime / leg.StepSeconds;
                float t = Mathf.Clamp01(leg.StepTime);

                // 처음에는 빠르게 들어 올리고 끝에서 세게 내리찍는다.
                float along = 1f - (1f - t) * (1f - t);
                float arc = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * leg.StepHeight;
                kneeLift = arc * KneeLiftRatio;
                Vector3 position =
                    Vector3.Lerp(leg.StepFrom, leg.StepTo, along) + plane.normal * arc;
                if (t >= 1f)
                {
                    leg.Stepping = false;
                    leg.Plant = leg.StepTo;
                    leg.ThresholdScale = Random.Range(0.75f, 1.3f);
                    _stepping[leg.Group]--;
                }

                return PushOutOfPlanes(position, planeCount, ContactGap);
            }

            // 고정된 다리 끝이 너무 멀어졌으면 걸음을 뗀다. 반대 무리가 걷는 중이면 기다리되 가끔은 겹쳐 엇박을 만든다.
            float drift = Vector3.Distance(leg.Plant, rest);
            int other = 1 - leg.Group;
            bool turn = _stepping[other] == 0 || Random.value < 0.12f;
            bool due = drift > StepThreshold * leg.ThresholdScale && turn;
            if (due || drift > MaxLockDistance * pace)
            {
                leg.Stepping = true;
                leg.StepTime = 0f;
                leg.StepFrom = leg.Plant;
                leg.StepTo = ClampStep(leg.Plant, rest + lead, pace);
                Vector2 seconds = descending ? _descendStepSeconds : _climbStepSeconds;
                leg.StepSeconds = Random.Range(seconds.x, seconds.y) / Mathf.Sqrt(pace);
                leg.StepHeight =
                    Random.Range(StepHeightMin, StepHeightMax) * Mathf.Lerp(1f, 0.4f, _fold);
                _stepping[leg.Group]++;
                StepCount++;
            }

            return PushOutOfPlanes(leg.Plant, planeCount, ContactGap);
        }

        private static Vector3 ClampStep(Vector3 from, Vector3 to, float pace)
        {
            return from + Vector3.ClampMagnitude(to - from, MaxStepLength * Mathf.Min(pace, 1.4f));
        }

        private Vector3 TipOf(Leg leg)
        {
            return leg.Joints[leg.Joints.Length - 1].TransformPoint(leg.TipLocal);
        }

        // 몸 기준 높이에서 애니메이션의 최저 높이를 뺀 만큼이 들린 높이다.
        private static float LiftOf(Leg leg, Vector3 tip, Vector3 origin, Vector3 up)
        {
            float height = Vector3.Dot(tip - origin, up);
            leg.Baseline =
                leg.Baseline == float.MaxValue
                    ? height
                    : Mathf.Min(height, leg.Baseline + BaselineRise * Time.deltaTime);
            return Mathf.Max(0f, height - leg.Baseline - StanceBand);
        }

        // 다리 끝을 목표로 가져가고(무릎은 걸음 높이에 맞춰 들어 올림), 관절이 면을 뚫으면 접고, 관절 각도를 제한한다.
        private void Pose(Leg leg, Vector3 target, float kneeLift, int planeCount)
        {
            Transform[] joints = leg.Joints;
            Vector3 tip = TipOf(leg);
            target = Vector3.Lerp(tip, target, _weight);
            Solve(joints, 0, joints.Length, leg.TipLocal, target);

            // 걸음 중에는 무릎(두 번째 관절)을 들어 올려 다리를 크게 굽히고, 끝 마디로 다리 끝을 다시 맞춘다.
            if (kneeLift > 0.01f)
            {
                Transform knee = joints[1];
                Vector3 up = _crawl.BodyUp;
                Solve(joints, 0, 2, Vector3.zero, knee.position + up * kneeLift * _weight);
                Solve(joints, 1, joints.Length, leg.TipLocal, target);
            }

            for (int round = 0; round < 2; round++)
            {
                bool moved = false;
                for (int j = 1; j < joints.Length; j++)
                {
                    Vector3 joint = joints[j].position;
                    Vector3 outside = PushOutOfPlanes(
                        joint,
                        planeCount,
                        Mathf.Max(leg.Margins[j - 1], leg.Margins[j])
                    );
                    if ((outside - joint).sqrMagnitude > Tolerance * Tolerance)
                    {
                        Solve(
                            joints,
                            0,
                            j + 1,
                            Vector3.zero,
                            Vector3.Lerp(joint, outside, _weight)
                        );
                        moved = true;
                    }
                }

                ClampToAnimation(leg);
                if (!moved)
                {
                    break;
                }

                Solve(joints, 0, joints.Length, leg.TipLocal, target);
            }

            ClampToAnimation(leg);
        }

        private static void ClampToAnimation(Leg leg)
        {
            for (int j = 0; j < leg.Joints.Length; j++)
            {
                Transform joint = leg.Joints[j];
                joint.localRotation = Quaternion.RotateTowards(
                    leg.Animated[j],
                    joint.localRotation,
                    MaxJointBendDegrees
                );
            }
        }

        private bool IsTouching(Leg leg, int planeCount)
        {
            Vector3 tip = TipOf(leg);
            for (int i = 0; i < planeCount; i++)
            {
                if (Mathf.Abs(_planes[i].GetDistanceToPoint(tip)) < 0.04f)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 PushOutOfPlanes(Vector3 point, int planeCount, float margin)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < planeCount; i++)
                {
                    float distance = _planes[i].GetDistanceToPoint(point);
                    if (distance < margin)
                    {
                        point += _planes[i].normal * (margin - distance);
                    }
                }
            }

            return point;
        }

        // joints[first..effectorCount-1]을 끝에서부터 돌려 joints[effectorCount - 1]의 effectorLocal 지점을 target으로 가져간다(CCD).
        // effectorLocal이 0이면 그 관절 자리 자체를 옮기는 것이라 그 관절은 돌리지 않는다.
        private static void Solve(
            Transform[] joints,
            int first,
            int effectorCount,
            Vector3 effectorLocal,
            Vector3 target
        )
        {
            Transform effector = joints[effectorCount - 1];
            int lastJoint = effectorLocal == Vector3.zero ? effectorCount - 2 : effectorCount - 1;
            for (int iteration = 0; iteration < Iterations; iteration++)
            {
                for (int j = lastJoint; j >= first; j--)
                {
                    Transform joint = joints[j];
                    Vector3 toEffector = effector.TransformPoint(effectorLocal) - joint.position;
                    Vector3 toTarget = target - joint.position;
                    if (toEffector.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f)
                    {
                        continue;
                    }

                    Quaternion turn = Quaternion.FromToRotation(toEffector, toTarget);
                    turn.ToAngleAxis(out float angle, out Vector3 axis);
                    if (angle > 180f)
                    {
                        angle -= 360f;
                    }

                    angle = Mathf.Clamp(angle, -MaxJointStepDegrees, MaxJointStepDegrees);
                    joint.rotation = Quaternion.AngleAxis(angle, axis) * joint.rotation;
                }

                if (
                    (effector.TransformPoint(effectorLocal) - target).sqrMagnitude
                    < Tolerance * Tolerance
                )
                {
                    break;
                }
            }
        }
    }
}
