using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 오피스녀 긴 머리(OfficeGirl_LongHair)의 뼈 사슬 3줄(L·C·R)을 끈 물리로 움직인다.
    // 머리 뿌리(LongHair_Root)는 머리 뼈를 따라가고, 나머지 마디는 중력으로 늘어져 바닥에 눌린 채 끌린다.
    // 판이 흐를수록 바닥 꼬리 마디가 차례로 펴져 길어진다. 서버는 자란 정도(0~1)만 보내고 모양은 피어마다 계산한다.
    public sealed class OfficeGirlHairGrowth : NetworkBehaviour
    {
        private const int ConstraintIterations = 6;
        private const float TeleportDistance = 3f;
        private static readonly string[] _sides = { "L", "C", "R" };

        // 이 시간(초)이 지나면 꼬리가 다 자란다.
        [SerializeField, Min(1f)]
        private float _secondsToFullLength = 300f;

        // 처음부터 펴져 있는 마디 수. 기둥(머리~바닥)까지는 처음부터 있고 바닥 꼬리만 자란다.
        [SerializeField, Min(1)]
        private int _alwaysGrownBones = 9;

        // 처음 자란 정도. 0이면 꼬리 없이 시작한다.
        [SerializeField, Range(0f, 1f)]
        private float _startGrowth = 0.15f;

        // 무거운 머리카락처럼 출렁임을 빨리 죽인다. 작을수록 차분하다.
        [SerializeField, Range(0f, 1f)]
        private float _damping = 0.6f;

        // 무겁게 처지도록 중력을 키운다.
        [SerializeField, Min(1f)]
        private float _gravityScale = 2.5f;

        // 바닥에 닿은 마디가 미끄러지지 않는 정도. 1이면 끌려갈 때만 움직인다.
        [SerializeField, Range(0f, 1f)]
        private float _floorFriction = 1f;

        // 마디가 바닥 위에 떠 있는 높이(머리카락 두께의 절반쯤).
        [SerializeField, Min(0f)]
        private float _floorOffset = 0.04f;

        // 몸을 뚫지 않게 이 거리만큼은 괴물 등 뒤에 둔다(괴물 기준 앞뒤 거리). 허리 아래 기준이다.
        [SerializeField]
        private float _behindBody = 0.36f;

        // 머리 높이에서의 등 뒤 거리. 머리는 정수리에서 시작해 원래 머리카락 안을 지나므로 머리 쪽은 거의 붙어 있다.
        [SerializeField]
        private float _behindHead = 0.0f;

        // 이 높이(발 기준)부터 머리 높이까지 등 뒤 거리가 _behindBody에서 _behindHead로 바뀐다.
        [SerializeField, Min(0f)]
        private float _waistHeight = 1.0f;

        // 기둥이 등에서 이보다 멀어지지 않게 해, 머리에서 바닥까지 등을 따라 곧게 떨어지게 한다.
        [SerializeField, Min(0f)]
        private float _backSlack = 0.14f;

        // 머리 쪽 기둥이 머리 기준 원래 모양을 기억해 따라가는 세기(뿌리 쪽 값, 바닥으로 갈수록 0에 가깝게 줄어든다).
        // 걸으며 몸을 숙여도 정수리 부분이 꺾여 튀어나오지 않고 머리를 따라간다.
        [SerializeField, Range(0f, 1f)]
        private float _shapeHold = 0.6f;

        // 좌우 줄기가 가운데 줄기와의 처음 간격을 지키는 세기. 0이면 따로 놀고 1이면 처음 간격 그대로다.
        [SerializeField, Range(0f, 1f)]
        private float _spreadStiffness = 0.5f;

        private sealed class Chain
        {
            public Transform[] Bones;
            public Vector3[] Points;
            public Vector3[] Previous;
            public float[] RestLengths;
            public Vector3[] RestDirections; // 뿌리 기준
            public Quaternion[] RestRotations; // 뿌리 기준
            public float[] RestSpread; // 가운데 줄기와의 거리
            public float[] PathLength; // 뿌리에서 각 점까지 펴진 길이
            public Vector3[] RestLocal; // 바인드 자세의 점 위치(뿌리 기준)
        }

        private readonly NetworkVariable<float> _growth = new NetworkVariable<float>();
        private readonly List<Chain> _chains = new List<Chain>();
        private Transform _root;
        private float _spawnedAt;

        public float Growth => _growth.Value;

        private void Awake()
        {
            _root = FindDeep(transform, "LongHair_Root");
            if (_root == null)
            {
                return;
            }

            foreach (string side in _sides)
            {
                var bones = new List<Transform>();
                for (int i = 1; ; i++)
                {
                    var bone = FindDeep(_root, $"LongHair_{side}_{i:00}");
                    if (bone == null)
                    {
                        break;
                    }

                    bones.Add(bone);
                }

                if (bones.Count > 1)
                {
                    _chains.Add(CaptureRest(bones.ToArray()));
                }
            }

            if (_chains.Count == 3)
            {
                Chain center = _chains[1];
                foreach (var chain in _chains)
                {
                    int count = Mathf.Min(chain.Points.Length, center.Points.Length);
                    chain.RestSpread = new float[count];
                    for (int i = 0; i < count; i++)
                    {
                        chain.RestSpread[i] = Vector3.Distance(chain.Points[i], center.Points[i]);
                    }
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            _spawnedAt = Time.time;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (var child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        // 지금(바인드 자세)의 마디 위치·방향을 뿌리 기준으로 기억한다. 점은 마디 수 + 끝점 하나다.
        private Chain CaptureRest(Transform[] bones)
        {
            int count = bones.Length;
            var chain = new Chain
            {
                Bones = bones,
                Points = new Vector3[count + 1],
                Previous = new Vector3[count + 1],
                RestLengths = new float[count],
                RestDirections = new Vector3[count],
                RestRotations = new Quaternion[count],
                RestLocal = new Vector3[count + 1],
            };
            Quaternion toRoot = Quaternion.Inverse(_root.rotation);
            for (int i = 0; i < count; i++)
            {
                Vector3 head = bones[i].position;
                Vector3 tail =
                    i + 1 < count ? bones[i + 1].position : head + (head - bones[i - 1].position);
                chain.RestLengths[i] = Vector3.Distance(head, tail);
                chain.RestDirections[i] = toRoot * (tail - head).normalized;
                chain.RestRotations[i] = toRoot * bones[i].rotation;
                chain.Points[i] = head;
                chain.Previous[i] = head;
                chain.RestLocal[i] = _root.InverseTransformPoint(head);
                if (i == count - 1)
                {
                    chain.Points[count] = tail;
                    chain.Previous[count] = tail;
                    chain.RestLocal[count] = _root.InverseTransformPoint(tail);
                }
            }

            return chain;
        }

        private void Update()
        {
            if (IsSpawned && IsServer)
            {
                _growth.Value = Mathf.Clamp01(
                    _startGrowth + (Time.time - _spawnedAt) / _secondsToFullLength
                );
            }
        }

        private void LateUpdate()
        {
            if (_root == null || _chains.Count == 0)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector3 gravity = Physics.gravity * (_gravityScale * dt * dt);
            float floor = transform.position.y + _floorOffset;
            foreach (var chain in _chains)
            {
                Integrate(chain, gravity, floor);
            }

            for (int iteration = 0; iteration < ConstraintIterations; iteration++)
            {
                foreach (var chain in _chains)
                {
                    SolveLengths(chain);
                }

                KeepSpread();
                foreach (var chain in _chains)
                {
                    SolveCollisions(chain, floor);
                }
            }

            foreach (var chain in _chains)
            {
                ApplyToBones(chain);
            }
        }

        private float GrownLength(Chain chain, int index)
        {
            int count = chain.Bones.Length;
            int growing = Mathf.Max(1, count - _alwaysGrownBones);
            float grown = _alwaysGrownBones + _growth.Value * growing;
            // 아직 안 자란 마디는 길이 0(끝에 접힌 채)으로, 자라는 중인 마디는 그 비율만큼 편다.
            return chain.RestLengths[index] * Mathf.Clamp01(grown - index);
        }

        private void Integrate(Chain chain, Vector3 gravity, float floor)
        {
            Vector3[] points = chain.Points;
            Vector3[] previous = chain.Previous;
            Vector3 root = _root.position;
            if ((points[0] - root).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                Vector3 jump = root - points[0];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] += jump;
                    previous[i] += jump;
                }
            }

            points[0] = root;
            previous[0] = root;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 velocity = (points[i] - previous[i]) * _damping;
                if (points[i].y <= floor + 0.01f)
                {
                    // 바닥에 눌린 마디는 미끄러지지 않고, 위로 튀지도 않는다.
                    velocity.x *= 1f - _floorFriction;
                    velocity.z *= 1f - _floorFriction;
                    velocity.y = Mathf.Min(velocity.y, 0f);
                }

                previous[i] = points[i];
                points[i] += velocity + gravity;
            }
        }

        // 앞 마디를 따라가며 마디 길이를 정확히 맞춘다. 늘어나거나 뭉쳐 꺾이지 않는다.
        private void SolveLengths(Chain chain)
        {
            Vector3[] points = chain.Points;
            points[0] = _root.position;
            chain.PathLength ??= new float[points.Length];
            chain.PathLength[0] = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                float length = GrownLength(chain, i - 1);
                chain.PathLength[i] = chain.PathLength[i - 1] + length;
                Vector3 delta = points[i] - points[i - 1];
                float current = delta.magnitude;
                points[i] =
                    current > 1e-5f
                        ? points[i - 1] + delta * (length / current)
                        : points[i - 1] + Vector3.down * length;
            }
        }

        // 좌우 줄기가 가운데 줄기 옆(진행 방향의 수직)에서 처음 간격을 대략 지키게 한다.
        private void KeepSpread()
        {
            if (_chains.Count < 3 || _spreadStiffness <= 0f)
            {
                return;
            }

            Chain center = _chains[1];
            for (int side = 0; side < 3; side += 2)
            {
                Chain chain = _chains[side];
                float sign = side == 0 ? -1f : 1f;
                for (int i = 1; i < chain.RestSpread.Length; i++)
                {
                    Vector3 tangent = center.Points[i] - center.Points[i - 1];
                    Vector3 across = Vector3.Cross(tangent, Vector3.up);
                    across = across.sqrMagnitude > 1e-6f ? across.normalized : transform.right;
                    Vector3 target = center.Points[i] + across * (sign * chain.RestSpread[i]);
                    chain.Points[i] = Vector3.Lerp(chain.Points[i], target, _spreadStiffness);
                }
            }
        }

        private void SolveCollisions(Chain chain, float floor)
        {
            Vector3[] points = chain.Points;
            Vector3 back = -transform.forward;
            Vector3 origin = transform.position;
            float headHeight = _root.position.y - origin.y;
            for (int i = 1; i < points.Length; i++)
            {
                // 뿌리에서 펴진 길이가 머리 높이를 넘는 마디부터는 바닥에 닿은 것이다.
                // 높이를 바닥에 고정해 흩날리지 않고 바닥에 눌린 채 끌린다(괴물이 숙이면 더 앞에서 닿는다).
                if (points[i].y < floor || chain.PathLength[i] >= headHeight)
                {
                    points[i].y = floor;
                    continue;
                }

                // 기둥 위쪽은 머리 기준 원래 모양 쪽으로 당긴다. 아래로 갈수록 약하게 해 자연스럽게 늘어지게 둔다.
                float along = chain.PathLength[i] / Mathf.Max(headHeight, 0.01f);
                float hold = _shapeHold * (1f - along) * (1f - along);
                points[i] = Vector3.Lerp(points[i], _root.TransformPoint(chain.RestLocal[i]), hold);

                // 허리 아래는 등 뒤 일정 거리 안에 두어, 다리·치마를 뚫지 않고 곧게 떨어지게 한다.
                float height = points[i].y - origin.y;
                if (height > 0.25f && height < _waistHeight)
                {
                    float behind = Vector3.Dot(points[i] - origin, back);
                    float minimum = Mathf.Lerp(
                        _behindBody,
                        _behindHead,
                        Mathf.InverseLerp(_waistHeight, headHeight, height)
                    );
                    float clamped = Mathf.Clamp(behind, minimum, minimum + _backSlack);
                    points[i] += back * (clamped - behind);
                }
            }
        }

        // 마디마다 위치를 점에 두고, 바인드 자세 방향이 지금 방향을 보도록 돌린다.
        private void ApplyToBones(Chain chain)
        {
            Quaternion rootRotation = _root.rotation;
            for (int i = 0; i < chain.Bones.Length; i++)
            {
                Vector3 direction = chain.Points[i + 1] - chain.Points[i];
                Quaternion rest = rootRotation * chain.RestRotations[i];
                if (direction.sqrMagnitude > 1e-8f)
                {
                    Vector3 restDirection = rootRotation * chain.RestDirections[i];
                    rest = Quaternion.FromToRotation(restDirection, direction) * rest;
                }

                chain.Bones[i].SetPositionAndRotation(chain.Points[i], rest);
            }
        }
    }
}
