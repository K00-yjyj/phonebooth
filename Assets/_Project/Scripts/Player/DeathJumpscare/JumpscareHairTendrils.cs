using System;
using UnityEngine;

namespace FactoryEscape.Player
{
    // OfficeGirl 점프스케어의 머리카락 촉수. 머리에서 나온 Bone 체인 Skinned Mesh를 매 프레임 곡선에 맞춰 늘이고, 휘고,
    // 화면 가장자리를 감고, 카메라가 끌려가면 줄어든다. 단면(링)마다 Bone 하나에만 묶여 있어 Bone 간격이 벌어지면
    // 굵기는 그대로 길이만 늘어난다. 한 가닥은 가는 머리카락 세 올을 꼬아 만든다.
    public sealed class JumpscareHairTendrils : MonoBehaviour, IJumpscareMotion
    {
        [Serializable]
        public struct Strand
        {
            // 머리 뼈 기준 시작점(모델 축, m). 머리카락 속에서 나온다.
            public Vector3 Root;

            // 붙잡는 점. x·y는 화면 반폭·반높이 비율(-1~1), z는 카메라 앞 거리(m).
            public Vector3 Grip;

            // 붙잡은 뒤 끝이 감겨 들어가는 점(같은 형식). 화면 밖으로 나가 머리를 감싸는 것처럼 보인다.
            public Vector3 Hook;

            public float Delay;
        }

        private const int BoneCount = 30;
        private const int HookBones = 6;
        private const int Sides = 5;
        private const int HairsPerStrand = 3;
        private const float BindSpacing = 0.02f;

        [SerializeField]
        private Material _material;

        [SerializeField]
        private string _headBone = "Head";

        // 텍스처에서 머리카락 색을 가져올 자리.
        [SerializeField]
        private Vector2 _uvCenter = new(0.5f, 0.5f);

        [SerializeField]
        private float _uvSpan = 0.02f;

        [SerializeField]
        private float _rootRadius = 0.006f;

        [SerializeField]
        private float _tipRadius = 0.0015f;

        [SerializeField]
        private float _bundleRadius = 0.008f;

        [SerializeField]
        private float _restLength = 0.1f;

        [SerializeField]
        private float _reachStart = 0.3f;

        [SerializeField]
        private float _reachEnd = 0.7f;

        [SerializeField]
        private float _gripEnd = 1.1f;

        [SerializeField]
        private float _pullEnd = 1.5f;

        [SerializeField]
        private Strand[] _strands = Array.Empty<Strand>();

        private readonly Vector3[] _points = new Vector3[BoneCount];
        private Transform _head;
        private Transform[][] _bones = Array.Empty<Transform[]>();
        private Material _instance;
        private Mesh _mesh;

        private void Awake()
        {
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == _headBone)
                {
                    _head = bone;
                    break;
                }
            }

            // 촉수 메시는 감기는 동안 안쪽 면도 보여야 해서 양면으로 그린다.
            _instance = new Material(_material);
            _instance.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            _mesh = BuildMesh();
            _bones = new Transform[_strands.Length][];
            for (int i = 0; i < _strands.Length; i++)
            {
                _bones[i] = BuildStrand(i);
            }
        }

        private void OnDestroy()
        {
            Destroy(_instance);
            Destroy(_mesh);
        }

        public Vector3 ViewOffset(float time)
        {
            float grab = time - _reachEnd;
            if (grab < 0f || time > _pullEnd)
            {
                return Vector3.zero;
            }

            // 붙잡힌 순간 앞으로 확 당겨졌다가, 끌려가기 전까지 버티며 버둥댄다.
            float jolt = Mathf.Exp(-grab * 8f) * Mathf.Sin(grab * 28f) * 0.06f;
            float struggle = 1f - Mathf.InverseLerp(_gripEnd, _pullEnd, time);
            return new Vector3(
                (Mathf.PerlinNoise(time * 9f, 1.3f) - 0.5f) * 0.05f * struggle,
                (Mathf.PerlinNoise(time * 9f, 7.1f) - 0.5f) * 0.035f * struggle,
                jolt + (Mathf.Sin(time * Mathf.PI * 12f) * 0.012f * struggle)
            );
        }

        public void Apply(float time, Camera camera)
        {
            if (_head == null)
            {
                return;
            }

            var eye = camera.transform.position;
            var view = camera.transform.rotation;
            float halfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * camera.aspect;
            for (int i = 0; i < _strands.Length; i++)
            {
                var strand = _strands[i];
                var grip = eye + (view * ViewPoint(strand.Grip, halfWidth, halfHeight));
                var hook = eye + (view * ViewPoint(strand.Hook, halfWidth, halfHeight));
                Shape(i, time, strand, grip, hook, view);
                Pose(_bones[i], view);
            }
        }

        private static Vector3 ViewPoint(Vector3 point, float halfWidth, float halfHeight)
        {
            return new Vector3(
                point.x * halfWidth * point.z,
                point.y * halfHeight * point.z,
                point.z
            );
        }

        private static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - (2f * x));
        }

        // 머리에서 나와 붙잡는 점까지 뱀처럼 굽이치는 곡선, 그 뒤로 화면 밖으로 감기는 끝부분을 만든다.
        private void Shape(
            int index,
            float time,
            Strand strand,
            Vector3 grip,
            Vector3 hook,
            Quaternion view
        )
        {
            float t = time - strand.Delay;
            var rootOffset = transform.rotation * strand.Root;
            var root = _head.position + rootOffset;
            var outward = rootOffset.normalized;
            // 처음에 빠르게 튀어나와 끝에서 느려진다. 0.3초부터 바로 뻗는 것이 보인다.
            float reach =
                1f
                - Mathf.Pow(1f - Mathf.Clamp01(Mathf.InverseLerp(_reachStart, _reachEnd, t)), 2.2f);
            float wrap = Ease(Mathf.InverseLerp(_reachEnd - 0.05f, _reachEnd + 0.2f, t));
            float taut = Ease(Mathf.InverseLerp(_gripEnd, _gripEnd + 0.15f, time));

            // 뻗기 전에는 머리카락 끝처럼 머리 옆에서 천천히 꿈틀댄다.
            var sway =
                (view * Vector3.right * Mathf.Sin((time * 2.1f) + index) * 0.02f)
                + (view * Vector3.up * Mathf.Sin((time * 1.7f) + (index * 2f)) * 0.015f);
            var restTip = root + ((outward * 0.7f) - (transform.up * 0.7f)) * _restLength + sway;
            var tip = Vector3.Lerp(restTip, grip, reach);

            var span = tip - root;
            float length = span.magnitude;
            var direction = length > 1e-4f ? span / length : outward;
            var side = Vector3.Cross(direction, view * Vector3.forward);
            if (side.sqrMagnitude < 1e-6f)
            {
                side = view * Vector3.right;
            }

            side.Normalize();
            var lift = Vector3.Cross(side, direction);
            float amplitude = Mathf.Min(0.14f, length * 0.12f) * (1f - (0.9f * taut));
            float tremble = 0.004f * wrap * (1f - taut);
            int main = BoneCount - HookBones;
            for (int k = 0; k < main; k++)
            {
                float u = k / (float)(main - 1);
                float envelope = Mathf.Sin(u * Mathf.PI);
                float phase = (u * 1.6f) - (t * 2.4f) + (index * 0.37f);
                var point = Vector3.Lerp(root, tip, u);
                point += outward * (length * 0.2f * envelope * (1f - u) * (1f - taut));
                point += side * (amplitude * envelope * Mathf.Sin(phase * Mathf.PI * 2f));
                point += lift * (amplitude * 0.5f * envelope * Mathf.Cos(phase * Mathf.PI * 2f));
                point += side * (tremble * Mathf.Sin((time * 70f) + (k * 1.3f)));
                _points[k] = point;
            }

            // 붙잡기 전에는 끝 마디가 한 점에 모여 있다가, 닿으면 바깥으로 휘감긴다.
            var bend = Vector3.Lerp(tip, hook, 0.5f) + ((tip - root).normalized * 0.04f);
            for (int k = main; k < BoneCount; k++)
            {
                float v = (k - main + 1) / (float)HookBones;
                var curl = Vector3.Lerp(Vector3.Lerp(tip, bend, v), Vector3.Lerp(bend, hook, v), v);
                _points[k] = Vector3.Lerp(tip, curl, wrap);
            }
        }

        private void Pose(Transform[] bones, Quaternion view)
        {
            var up = view * Vector3.up;
            for (int k = 0; k < BoneCount; k++)
            {
                var forward =
                    k < BoneCount - 1 ? _points[k + 1] - _points[k] : _points[k] - _points[k - 1];
                if (forward.sqrMagnitude < 1e-10f)
                {
                    forward = k > 0 ? bones[k - 1].forward : view * Vector3.forward;
                }

                bones[k].SetPositionAndRotation(_points[k], Quaternion.LookRotation(forward, up));
            }
        }

        private Transform[] BuildStrand(int index)
        {
            var holder = new GameObject($"HairTendril_{index}").transform;
            holder.SetParent(transform, false);
            var bones = new Transform[BoneCount];
            for (int k = 0; k < BoneCount; k++)
            {
                bones[k] = new GameObject($"Bone_{k}").transform;
                bones[k].SetParent(holder, false);
                bones[k].localPosition = new Vector3(0f, 0f, k * BindSpacing);
            }

            var renderer = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = _mesh;
            renderer.bones = bones;
            renderer.rootBone = bones[0];
            renderer.sharedMaterial = _instance;
            renderer.updateWhenOffscreen = true;
            return bones;
        }

        // 머리카락 세 올을 꼬아 만든 가닥. 링마다 Bone 하나에 전부 묶는다.
        private Mesh BuildMesh()
        {
            int ring = Sides + 1;
            int perHair = BoneCount * ring;
            var vertices = new Vector3[perHair * HairsPerStrand];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var weights = new BoneWeight[vertices.Length];
            var triangles = new int[HairsPerStrand * (BoneCount - 1) * Sides * 6];
            int tri = 0;
            for (int h = 0; h < HairsPerStrand; h++)
            {
                for (int k = 0; k < BoneCount; k++)
                {
                    float along = k / (float)(BoneCount - 1);
                    float radius = Mathf.Lerp(_rootRadius, _tipRadius, along);
                    float twist = (h * Mathf.PI * 2f / HairsPerStrand) + (k * 0.35f);
                    float bundle = _bundleRadius * Mathf.Lerp(1f, 0.3f, along);
                    var center = new Vector3(
                        Mathf.Cos(twist) * bundle,
                        Mathf.Sin(twist) * bundle,
                        k * BindSpacing
                    );
                    for (int s = 0; s <= Sides; s++)
                    {
                        float angle = s * Mathf.PI * 2f / Sides;
                        var normal = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                        int v = (h * perHair) + (k * ring) + s;
                        vertices[v] = center + (normal * radius);
                        normals[v] = normal;
                        uvs[v] =
                            _uvCenter
                            + new Vector2(
                                _uvSpan * ((s / (float)Sides) - 0.5f),
                                _uvSpan * 3f * (along - 0.5f)
                            );
                        weights[v] = new BoneWeight { boneIndex0 = k, weight0 = 1f };
                    }
                }

                for (int k = 0; k < BoneCount - 1; k++)
                {
                    for (int s = 0; s < Sides; s++)
                    {
                        int a = (h * perHair) + (k * ring) + s;
                        int b = a + ring;
                        triangles[tri++] = a;
                        triangles[tri++] = b;
                        triangles[tri++] = a + 1;
                        triangles[tri++] = a + 1;
                        triangles[tri++] = b;
                        triangles[tri++] = b + 1;
                    }
                }
            }

            var bindposes = new Matrix4x4[BoneCount];
            for (int k = 0; k < BoneCount; k++)
            {
                bindposes[k] = Matrix4x4.Translate(new Vector3(0f, 0f, -k * BindSpacing));
            }

            var mesh = new Mesh
            {
                name = "HairTendril",
                vertices = vertices,
                normals = normals,
                uv = uvs,
                boneWeights = weights,
                triangles = triangles,
                bindposes = bindposes,
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
