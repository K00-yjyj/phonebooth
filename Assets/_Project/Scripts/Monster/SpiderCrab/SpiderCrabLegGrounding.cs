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
    // - 어디서든(바닥 이동 포함): 다리가 실제 벽·장애물을 뚫으려 하면 그 면을 짚게 한다(AvoidObstacles).
    //   공용 NavMesh가 사람 크기(벽에서 0.5 m)라 다리를 넓게 벌린 SpiderCrab이 벽 옆을 지날 때 다리가 벽을 뚫던 것을 막는다.
    // 보이는 모습만 바꾸므로 모든 피어가 각자 계산한다.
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

        // 마디 굵기 상한. 엉덩이 쪽 마디는 몸통 정점이 섞여 더 크게 재지므로 자른다.
        private const float MaxMargin = 0.45f;

        // 다리 끝(가장 바깥 정점)을 짚은 장애물 면에서 띄우는 거리.
        private const float BraceTipGap = 0.06f;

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

        // 다리가 실제 충돌체를 뚫으려 하면 그 면을 짚는다. 미리 알아채도록 마디 굵기에 더하는 여유와, 짚기·떼기 속도(초당).
        private const float BraceLookAhead = 0.06f;
        private const float BraceRate = 12f;

        // 관통 없음 보장 접기(FoldUntilClear). 접은 자세로 섞는 단계 수, 펴는 속도(초당 비율), 접은 자세의 무릎 높이·다리 끝 자리,
        // 겹침 검사 캡슐 반지름 배율(재어 둔 마디 굵기는 가장 굵은 무릎 기준이라 마디 전체에 쓰면 너무 크다).
        private const int FoldSteps = 4;
        private const float FoldRelease = 1.5f;
        private const float FoldedKneeLift = 0.25f;
        private const float FoldedSide = 0.45f;
        private const float FoldedTipHeight = 0.08f;
        private const float CapsuleShrink = 0.9f;
        private const int HookSamples = 24;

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

            // 실제 벽·장애물을 뚫으려는 다리를 그 면에 짚게 하는 정도(0~1)와 그 면.
            public float BraceWeight;
            public Plane BracePlane;

            // 관통을 막으려고 접은 자세로 섞은 비율(0 펼침 ~ 1 다 접음)과 그 계산에 쓰는 자세들.
            public float Fold;
            public Quaternion[] Current;
            public Quaternion[] Folded;

            // 다리 끝 갈고리 쪽 실제 메시 정점(뼈와 그 뼈 로컬 위치). 캡슐 근사로 놓치는 휜 갈고리 끝을 직접 검사한다.
            public Transform[] HookBones;
            public Vector3[] HookPoints;
        }

        private readonly List<Leg> _legs = new List<Leg>();
        private readonly Plane[] _planes = new Plane[MaxPlanes];
        private readonly int[] _stepping = new int[2];
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private readonly Collider[] _overlaps = new Collider[8];
        private SpiderCrabSurfaceCrawl _crawl;
        private Transform _bodyCenter;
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

            byName.TryGetValue("Body_Main", out _bodyCenter);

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
                    Leg built = new Leg
                    {
                        Joints = joints,
                        TipLocal = tip,
                        Margins = MeasureThickness(renderer, joints, tip),
                        Animated = new Quaternion[joints.Length],
                        Current = new Quaternion[joints.Length],
                        Folded = new Quaternion[joints.Length],
                        // 좌우가 엇갈린 두 무리: L1·R2·L3·R4 / R1·L2·R3·L4.
                        Group = ((side == "L" ? 0 : 1) + index) % 2,
                    };
                    SampleHook(renderer, joints, built);
                    _legs.Add(built);
                }
            }
        }

        // 마지막 두 마디에 묶인 정점 중 엉덩이에서 먼 순서로 서로 4 cm 이상 떨어진 것을 HookSamples개 고른다(기본 자세 기준).
        private static void SampleHook(SkinnedMeshRenderer renderer, Transform[] joints, Leg leg)
        {
            leg.HookBones = new Transform[0];
            leg.HookPoints = new Vector3[0];
            if (renderer == null || renderer.sharedMesh == null)
            {
                return;
            }

            Mesh mesh = renderer.sharedMesh;
            Transform[] bones = renderer.bones;
            int last = System.Array.IndexOf(bones, joints[joints.Length - 1]);
            int previous = System.Array.IndexOf(bones, joints[joints.Length - 2]);
            int hipIndex = System.Array.IndexOf(bones, joints[0]);
            if (last < 0 || previous < 0 || hipIndex < 0)
            {
                return;
            }

            Vector3 hip = mesh.bindposes[hipIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            var candidates = new List<int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int bone = weights[i].boneIndex0;
                if (bone == last || bone == previous)
                {
                    candidates.Add(i);
                }
            }

            candidates.Sort(
                (a, b) =>
                    (vertices[b] - hip).sqrMagnitude.CompareTo((vertices[a] - hip).sqrMagnitude)
            );
            var picked = new List<int>();
            foreach (int index in candidates)
            {
                bool far = true;
                foreach (int other in picked)
                {
                    if ((vertices[index] - vertices[other]).sqrMagnitude < 0.04f * 0.04f)
                    {
                        far = false;
                        break;
                    }
                }

                if (far)
                {
                    picked.Add(index);
                    if (picked.Count >= HookSamples)
                    {
                        break;
                    }
                }
            }

            leg.HookBones = new Transform[picked.Count];
            leg.HookPoints = new Vector3[picked.Count];
            for (int k = 0; k < picked.Count; k++)
            {
                int bone = weights[picked[k]].boneIndex0;
                leg.HookBones[k] = bones[bone];
                leg.HookPoints[k] = mesh.bindposes[bone].MultiplyPoint3x4(vertices[picked[k]]);
            }
        }

        // 다리 끝 = 마지막 두 마디에 묶인 정점 중 엉덩이(첫 관절)에서 가장 먼 점(기본 자세 기준), 마지막 관절 로컬 좌표.
        // 앞다리(L1·R1)는 마지막 관절(_04)에 묶인 정점이 없고 집게 끝이 _03에 묶여 있어, _04 정점만 보면 끝을 놓친다.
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
            int lastIndex = System.Array.IndexOf(renderer.bones, last);
            int previousIndex = System.Array.IndexOf(renderer.bones, joints[joints.Length - 2]);
            int hipIndex = System.Array.IndexOf(renderer.bones, joints[0]);
            if (lastIndex < 0 || previousIndex < 0 || hipIndex < 0)
            {
                return fallback;
            }

            // bindpose는 메시 공간 → 뼈 로컬 공간이다. 엉덩이 위치(메시 공간)는 그 역행렬의 원점이다.
            Vector3 hip = mesh.bindposes[hipIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            Matrix4x4 bind = mesh.bindposes[lastIndex];
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Vector3 best = fallback;
            float bestDistance = -1f;
            for (int i = 0; i < vertices.Length; i++)
            {
                int bone = weights[i].boneIndex0;
                if ((bone != lastIndex && bone != previousIndex) || weights[i].weight0 < 0.5f)
                {
                    continue;
                }

                float distance = (vertices[i] - hip).sqrMagnitude;
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = bind.MultiplyPoint3x4(vertices[i]);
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
                // 관절 사이(무릎) 정점은 두 뼈에 나눠 묶여 있어 가장 큰 가중치가 0.5보다 작기도 하다. 이 부분이 가장 굵으므로 모두 센다.
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (weights[i].boneIndex0 != boneIndex)
                    {
                        continue;
                    }

                    Vector3 local = bind.MultiplyPoint3x4(vertices[i]);
                    float along = Mathf.Clamp(Vector3.Dot(local, axis) / axis.sqrMagnitude, 0f, 1f);
                    radius = Mathf.Max(radius, (local - axis * along).magnitude);
                }

                margins[j] = Mathf.Clamp(radius, 0.03f, MaxMargin) + JointExtraGap;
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
            foreach (Leg leg in _legs)
            {
                for (int j = 0; j < leg.Joints.Length; j++)
                {
                    leg.Animated[j] = leg.Joints[j].localRotation;
                }
            }

            if (planeCount == 0)
            {
                foreach (Leg leg in _legs)
                {
                    leg.Baseline = float.MaxValue;
                    leg.Planted = false;
                    leg.Stepping = false;
                    AvoidObstacles(leg);
                    FoldUntilClear(leg);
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
                AvoidObstacles(leg);
                FoldUntilClear(leg);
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

        // 바닥·벽·천장 어디서든 다리 마디(몸 가운데 → 엉덩이 → 관절 → 다리 끝, 마디 굵기 포함)가 실제 충돌체를 넘으려 하면,
        // 부딪힌 그 면을 짚게 한다(좁은 복도에서 벽을 버티며 걷는 모습). 다리 끝을 그 면 위로 옮기고 관절도 면 밖으로 접는다.
        // 면은 다리마다 실제 레이로 찾으므로 문틀·기둥·배관처럼 작은 물체도 따른다. 짚기·떼기는 다리마다 부드럽게 바뀐다.
        private void AvoidObstacles(Leg leg)
        {
            bool found = FindCrossing(leg, out Plane plane);
            if (found)
            {
                leg.BracePlane = plane;
            }

            leg.BraceWeight = Mathf.MoveTowards(
                leg.BraceWeight,
                found ? 1f : 0f,
                Time.deltaTime * BraceRate
            );
            if (leg.BraceWeight <= 0.001f)
            {
                return;
            }

            Transform[] joints = leg.Joints;
            plane = leg.BracePlane;
            Vector3 tip = TipOf(leg);
            float tipGap = BraceTipGap;
            float tipDistance = plane.GetDistanceToPoint(tip);
            if (tipDistance < tipGap)
            {
                Vector3 onSurface = tip + plane.normal * (tipGap - tipDistance);
                Solve(
                    joints,
                    0,
                    joints.Length,
                    leg.TipLocal,
                    Vector3.Lerp(tip, onSurface, leg.BraceWeight)
                );
            }

            for (int round = 0; round < 2; round++)
            {
                for (int j = 1; j < joints.Length; j++)
                {
                    Vector3 joint = joints[j].position;
                    float margin = Mathf.Max(leg.Margins[j - 1], leg.Margins[j]);
                    float distance = plane.GetDistanceToPoint(joint);
                    if (distance < margin)
                    {
                        Vector3 outside = joint + plane.normal * (margin - distance);
                        Solve(
                            joints,
                            0,
                            j + 1,
                            Vector3.zero,
                            Vector3.Lerp(joint, outside, leg.BraceWeight)
                        );
                    }
                }

                ClampToAnimation(leg);
            }
        }

        // 모든 보정이 끝난 실제 자세에서 다리가 벽·장애물을 넘거나 메시 굵기만큼 겹치면, 관절 회전을 몸통 아래로 접은 자세로
        // 25%씩 섞어 관통이 없어지는 가장 작은 비율을 쓴다. 끝까지 접은 자세는 몸통 폭 안쪽이라 몸통이 벽 앞에 있는 한
        // 다리만 벽 너머로 나가지 않는다. 접을 때는 바로 접고(튀어나오는 프레임이 없게) 펼 때는 천천히 편다.
        // 벽 직전에서 다리 끝·관절을 하나씩 밀어내는 IK(AvoidObstacles)만으로는 관절 90도 한도와 무릎이 반대로 튀어나가는
        // 문제 때문에 문틀·모서리에서 관통이 남았다.
        private void FoldUntilClear(Leg leg)
        {
            Transform[] joints = leg.Joints;
            for (int j = 0; j < joints.Length; j++)
            {
                leg.Current[j] = joints[j].localRotation;
            }

            float needed = 0f;
            bool built = false;
            if (!IsLegClear(leg))
            {
                BuildFoldedPose(leg);
                built = true;
                needed = 1f;
                for (int step = 1; step < FoldSteps; step++)
                {
                    float t = (float)step / FoldSteps;
                    ApplyFold(leg, t);
                    if (IsLegClear(leg))
                    {
                        needed = t;
                        break;
                    }
                }
            }

            leg.Fold = Mathf.Max(
                needed,
                Mathf.MoveTowards(leg.Fold, 0f, Time.deltaTime * FoldRelease)
            );
            if (leg.Fold <= 0.001f)
            {
                ApplyFold(leg, 0f);
                return;
            }

            if (!built)
            {
                BuildFoldedPose(leg);
            }

            ApplyFold(leg, leg.Fold);

            // 천천히 펴는 중에 다시 닿으면 그 자리에서 더 접는다.
            while (leg.Fold < 1f && !IsLegClear(leg))
            {
                leg.Fold = Mathf.Min(1f, leg.Fold + 1f / FoldSteps);
                ApplyFold(leg, leg.Fold);
            }
        }

        private static void ApplyFold(Leg leg, float t)
        {
            for (int j = 0; j < leg.Joints.Length; j++)
            {
                leg.Joints[j].localRotation = Quaternion.Slerp(leg.Current[j], leg.Folded[j], t);
            }
        }

        // 접은 자세: 무릎은 엉덩이 바로 위로 들고, 다리 끝은 몸통 아래(몸 가운데 선에서 옆으로 FoldedSide, 엉덩이와 같은 앞뒤)에 둔다.
        private void BuildFoldedPose(Leg leg)
        {
            Transform[] joints = leg.Joints;
            Vector3 up = _crawl.BodyUp;
            Vector3 origin = _crawl.BodyOrigin;

            // 정면 벽 앞에서 몸을 뒤로 물렸을 수 있어(보이는 것만) 몸통 가운데 아래를 기준으로 접는다.
            if (_bodyCenter != null)
            {
                origin += Vector3.ProjectOnPlane(_bodyCenter.position - origin, up);
            }

            Vector3 forward = Vector3.ProjectOnPlane(_crawl.BodyRotation * Vector3.forward, up);
            forward =
                forward.sqrMagnitude > 1e-4f
                    ? forward.normalized
                    : Vector3.Cross(up, Vector3.right);
            Vector3 right = Vector3.Cross(up, forward);
            Vector3 hip = joints[0].position;
            float side = Mathf.Sign(Vector3.Dot(hip - origin, right));
            float ahead = Vector3.Dot(hip - origin, forward);
            Vector3 knee = hip + up * FoldedKneeLift - right * side * 0.15f;
            Vector3 tip =
                origin + right * (side * FoldedSide) + forward * ahead + up * FoldedTipHeight;
            Solve(joints, 0, 2, Vector3.zero, knee);
            Solve(joints, 1, joints.Length, leg.TipLocal, tip);
            for (int j = 0; j < joints.Length; j++)
            {
                leg.Folded[j] = joints[j].localRotation;
                joints[j].localRotation = leg.Current[j];
            }
        }

        // 다리가 장애물을 넘거나(몸 가운데 → 엉덩이 → 관절 → 다리 끝 중심선) 마디 굵기만큼 겹치지 않는지.
        private bool IsLegClear(Leg leg)
        {
            Transform[] joints = leg.Joints;
            Vector3 origin = _crawl.BodyOrigin;
            Vector3 up = _crawl.BodyUp;
            Vector3 from = _bodyCenter != null ? _bodyCenter.position : joints[0].position;
            for (int j = 0; j <= joints.Length; j++)
            {
                Vector3 to = j < joints.Length ? joints[j].position : TipOf(leg);
                if (Crosses(from, to, origin, up))
                {
                    return false;
                }

                // 마디(관절 j-1 ~ j) 굵기만큼의 캡슐. 엉덩이 마디는 몸통 정점이 섞여 재어진 굵기 대신 무릎 굵기를 쓴다.
                if (
                    j >= 1
                    && Overlaps(
                        from,
                        to,
                        leg.Margins[Mathf.Max(1, j - 1)] * CapsuleShrink,
                        origin,
                        up
                    )
                )
                {
                    return false;
                }

                from = to;
            }

            for (int k = 0; k < leg.HookPoints.Length; k++)
            {
                Transform bone = leg.HookBones[k];
                if (Crosses(bone.position, bone.TransformPoint(leg.HookPoints[k]), origin, up))
                {
                    return false;
                }
            }

            return true;
        }

        private bool Crosses(Vector3 from, Vector3 to, Vector3 origin, Vector3 up)
        {
            Vector3 segment = to - from;
            float length = segment.magnitude;
            if (length < 1e-4f)
            {
                return false;
            }

            int count = Physics.RaycastNonAlloc(
                from,
                segment / length,
                _hits,
                length,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < count; i++)
            {
                if (!IsIgnored(_hits[i], origin, up))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Overlaps(Vector3 a, Vector3 b, float radius, Vector3 origin, Vector3 up)
        {
            int count = Physics.OverlapCapsuleNonAlloc(
                a,
                b,
                radius,
                _overlaps,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            Vector3 middle = (a + b) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                Collider collider = _overlaps[i];
                if (
                    collider.GetComponentInParent<MonsterTarget>() != null
                    || collider is MeshCollider { convex: false }
                )
                {
                    continue;
                }

                Vector3 closest = collider.ClosestPoint(middle);
                Vector3 away = middle - closest;
                bool home =
                    away.sqrMagnitude > 1e-6f
                    && Vector3.Dot(away.normalized, up) > 0.7f
                    && Vector3.Dot(closest - origin, up) < 0.25f;
                if (!home)
                {
                    return true;
                }
            }

            return false;
        }

        // 몸이 서 있는 면(법선이 몸 위쪽과 같고 발 높이에 있는 바닥·벽·천장)과 플레이어는 다리가 피할 장애물이 아니다.
        private static bool IsIgnored(RaycastHit hit, Vector3 origin, Vector3 up)
        {
            bool home =
                Vector3.Dot(hit.normal, up) > 0.7f && Vector3.Dot(hit.point - origin, up) < 0.25f;
            return home || hit.collider.GetComponentInParent<MonsterTarget>() != null;
        }

        // 다리가 넘었거나 닿은 장애물 면. 플레이어·괴물 자신과 몸이 서 있는 면(법선이 몸 위쪽과 같고 발 높이에 있는
        // 바닥·벽·천장, 원래 짚는 면)은 장애물로 보지 않는다. 두 가지로 찾는다.
        // 1) 몸 가운데 → 엉덩이 → 관절 → 다리 끝 마디 중심선이 넘은 면(굵은 구를 쏘면 시작부터 벽에 겹친 마디는 Unity가 무시한다).
        // 2) 관절마다 마디 굵기만큼 겹친 물체의 가장 가까운 점(이미 벽에 붙어 있는 무릎 등).
        private bool FindCrossing(Leg leg, out Plane plane)
        {
            plane = default;
            Vector3 origin = _crawl.BodyOrigin;
            Vector3 up = _crawl.BodyUp;
            Transform[] joints = leg.Joints;
            for (int j = 1; j < joints.Length; j++)
            {
                Vector3 joint = joints[j].position;
                int count = Physics.OverlapSphereNonAlloc(
                    joint,
                    Mathf.Max(leg.Margins[j - 1], leg.Margins[j]),
                    _overlaps,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                );
                for (int i = 0; i < count; i++)
                {
                    Collider collider = _overlaps[i];
                    if (
                        collider.GetComponentInParent<MonsterTarget>() != null
                        || collider is MeshCollider { convex: false }
                    )
                    {
                        continue;
                    }

                    Vector3 closest = collider.ClosestPoint(joint);
                    Vector3 away = joint - closest;
                    if (away.sqrMagnitude < 1e-6f)
                    {
                        continue;
                    }

                    away.Normalize();
                    bool home =
                        Vector3.Dot(away, up) > 0.7f && Vector3.Dot(closest - origin, up) < 0.25f;
                    if (!home)
                    {
                        plane = new Plane(away, closest);
                        return true;
                    }
                }
            }

            Vector3 from = _bodyCenter != null ? _bodyCenter.position : joints[0].position;
            for (int j = 0; j <= joints.Length; j++)
            {
                Vector3 to = j < joints.Length ? joints[j].position : TipOf(leg);
                Vector3 segment = to - from;
                float length = segment.magnitude + BraceLookAhead;
                if (segment.sqrMagnitude > 1e-6f)
                {
                    int count = Physics.RaycastNonAlloc(
                        from,
                        segment.normalized,
                        _hits,
                        length,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    );
                    float nearest = float.MaxValue;
                    for (int i = 0; i < count; i++)
                    {
                        RaycastHit hit = _hits[i];
                        if (
                            hit.distance <= 0f
                            || hit.distance >= nearest
                            || IsIgnored(hit, origin, up)
                        )
                        {
                            continue;
                        }

                        nearest = hit.distance;
                        plane = new Plane(hit.normal, hit.point);
                    }

                    if (nearest < float.MaxValue)
                    {
                        return true;
                    }
                }

                from = to;
            }

            return false;
        }

        private static void ClampToAnimation(Leg leg)
        {
            float limit = MaxJointBendDegrees;
            for (int j = 0; j < leg.Joints.Length; j++)
            {
                Transform joint = leg.Joints[j];
                joint.localRotation = Quaternion.RotateTowards(
                    leg.Animated[j],
                    joint.localRotation,
                    limit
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
