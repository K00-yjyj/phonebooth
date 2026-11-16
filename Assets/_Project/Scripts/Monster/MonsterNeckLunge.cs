using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 목 뻗기 공격(LongNeck)의 연출. 이 컴포넌트가 붙은 괴물만 MonsterBrain이 일반 공격 거리 밖에서 목을 뻗는다.
    // 거리·타격·후딜레이 판정은 서버의 MonsterBrain이 하고, 여기서는 모든 화면에서 머리를 대상까지 보냈다가 거둔다.
    // 헬멧·마스크가 목 뼈에 묶여 있어 뼈를 벌리면 머리가 목을 따라 늘어난다. 그래서 뻗는 동안만 머리를 뺀 몸 메시로 바꾸고,
    // 떼어 둔 머리 메시를 통째로 옮기며 그 사이를 목 통으로 잇는다. 뼈와 원래 메시는 건드리지 않는다.
    // 어느 삼각형이 머리인지와 기준점은 변종 괴물 빌더(MonsterVariantPrefabBuilder)가 넣고, 메시는 등장할 때 한 번 나눈다.
    // 그래서 이 괴물 모델은 임포트 설정의 Read/Write가 켜져 있어야 한다.
    [RequireComponent(typeof(MonsterBrain), typeof(Animator))]
    public sealed class MonsterNeckLunge : NetworkBehaviour
    {
        // 선딜레이의 이 비율까지는 목을 뒤로 당기는 예비 동작이고, 그 뒤 끝까지 뻗는다.
        private const float ThrustStart = 0.6f;
        private const float HoldSeconds = 0.2f;
        private const float RetractSeconds = 0.5f;

        // 대상 머리 높이의 이 비율(얼굴 바로 아래)을 노리고, 머리가 대상 화면에 보이게 이만큼 앞에서 멈춘다.
        private const float AimHeightRatio = 0.95f;
        private const float StopShort = 0.45f;

        private const int NeckSides = 8;

        private static readonly int _attackKindId = Animator.StringToHash("AttackKind");

        [SerializeField]
        private MonsterSettings _settings;

        [SerializeField]
        private SkinnedMeshRenderer _renderer;

        // 원래 메시의 삼각형마다 한 비트. 켜져 있으면 머리 삼각형이다.
        [SerializeField]
        private byte[] _headTriangles;

        [SerializeField]
        private Transform _neckBone;

        [SerializeField]
        private Transform _headBone;

        // 잘린 자리의 가운데. 몸 쪽은 목 뿌리 뼈 기준, 머리 쪽은 머리 뼈 기준이다.
        [SerializeField]
        private Vector3 _bodyCut;

        [SerializeField]
        private Vector3 _headCut;

        // 목 통의 굵기와, 목 살갗 색을 가져올 텍스처 좌표.
        [SerializeField]
        private float _neckRadius = 0.04f;

        [SerializeField]
        private Vector2 _neckUv;

        private MonsterBrain _brain;
        private Animator _animator;
        private Mesh _fullMesh;

        // 머리를 뺀 몸(원래 메시와 정점·뼈가 같다)과, 머리 뼈 기준 좌표로 떼어 둔 머리.
        private Mesh _bodyMesh;
        private Mesh _headMesh;
        private Mesh _neckMesh;
        private Transform _head;
        private Transform _neck;
        private Transform _target;
        private Vector3 _aim;
        private float _startedAt = float.NegativeInfinity;
        private bool _reaching;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _animator = GetComponent<Animator>();
            _fullMesh = _renderer.sharedMesh;
            SplitHead();
            _neckMesh = BuildNeck();
            _head = CreatePart("LungeHead", _headMesh);
            _neck = CreatePart("LungeNeck", _neckMesh);
        }

        private void OnEnable()
        {
            _brain.LungeStarted += OnLungeStarted;
        }

        private void OnDisable()
        {
            _brain.LungeStarted -= OnLungeStarted;
        }

        public override void OnDestroy()
        {
            Destroy(_bodyMesh);
            Destroy(_headMesh);
            Destroy(_neckMesh);
            base.OnDestroy();
        }

        // 뻗던 목을 바로 거두고 원래 모습으로 돌린다. 이 괴물을 그대로 복사하는 사망 점프스케어가 복사 직전에 부른다.
        public void Cancel()
        {
            _startedAt = float.NegativeInfinity;
            Show(false);
        }

        private void Update()
        {
            // 목 뻗기가 끝나면 서버가 일반 공격 모션으로 되돌린다. 클라이언트는 NetworkAnimator로 받는다.
            if (_brain.enabled && !_brain.IsLunging && _animator.GetInteger(_attackKindId) != 0)
            {
                _animator.SetInteger(_attackKindId, 0);
            }
        }

        // 애니메이션이 자세를 정한 뒤, 그 머리 자리에서 대상까지 머리를 옮긴다.
        private void LateUpdate()
        {
            float elapsed = Time.time - _startedAt;
            float weight = Reach(elapsed);
            Show(weight > 0f);
            if (!_reaching)
            {
                return;
            }

            // 다 뻗을 때까지는 대상을 따라가고, 그 뒤에는 닿은 자리에서 거둔다.
            if (_target != null && elapsed < _settings.LungeWindup)
            {
                _aim = AimPoint(_target);
            }

            Vector3 root = _neckBone.TransformPoint(_bodyCut);
            Vector3 reach = Vector3.ClampMagnitude(_aim - root, _settings.LungeHitRange);
            Vector3 direction = reach.normalized;
            // 공격 모션의 머리는 숙여져 정수리가 앞을 본다. 뻗으면서 고개를 들어 얼굴이 대상을 보게 한다.
            // 머리 뼈는 얼굴이 +Z, 정수리가 +Y다.
            _head.SetPositionAndRotation(
                Vector3.Lerp(_headBone.position, root + reach - direction * StopShort, weight),
                Quaternion.Slerp(_headBone.rotation, Quaternion.LookRotation(direction), weight)
            );

            Vector3 span = _head.TransformPoint(_headCut) - root;
            _neck.SetPositionAndRotation(root, Quaternion.LookRotation(span));
            _neck.localScale = new Vector3(1f, 1f, span.magnitude);
        }

        private void Show(bool reaching)
        {
            if (_reaching == reaching)
            {
                return;
            }

            _reaching = reaching;
            _renderer.sharedMesh = reaching ? _bodyMesh : _fullMesh;
            _head.gameObject.SetActive(reaching);
            _neck.gameObject.SetActive(reaching);
        }

        // 0은 원래 목, 1은 다 뻗은 목.
        private float Reach(float elapsed)
        {
            float windup = _settings.LungeWindup;
            if (elapsed < windup)
            {
                float thrust = Mathf.InverseLerp(windup * ThrustStart, windup, elapsed);
                return thrust * thrust;
            }

            return 1f
                - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(HoldSeconds, HoldSeconds + RetractSeconds, elapsed - windup)
                );
        }

        private Vector3 AimPoint(Transform target)
        {
            bool crouching =
                target.TryGetComponent(out MonsterTarget monsterTarget)
                && monsterTarget.IsCrouching;
            float height = crouching ? _settings.CrouchTargetHeight : _settings.TargetHeight;
            return target.position + Vector3.up * (height * AimHeightRatio);
        }

        // 서버의 MonsterBrain에서만 온다. 네트워크 게임이면 모든 화면에, 아니면(샌드박스) 이 화면에만 보인다.
        private void OnLungeStarted(MonsterTarget target)
        {
            if (IsSpawned && target.TryGetComponent(out NetworkObject targetObject))
            {
                PlayLungeRpc(targetObject);
                return;
            }

            Play(target.transform);
        }

        [Rpc(SendTo.Everyone)]
        private void PlayLungeRpc(NetworkObjectReference target)
        {
            if (target.TryGet(out NetworkObject targetObject))
            {
                Play(targetObject.transform);
            }
        }

        // 공격 트리거보다 먼저 온다. 모션 종류를 각 화면에서 바로 정해, 값이 트리거보다 늦게 동기화되어 일반 공격 모션이 나오지 않게 한다.
        private void Play(Transform target)
        {
            _animator.SetInteger(_attackKindId, 1);
            _target = target;
            _aim = AimPoint(target);
            _startedAt = Time.time;
        }

        private Transform CreatePart(string partName, Mesh mesh)
        {
            var part = new GameObject(partName);
            part.layer = _renderer.gameObject.layer;
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = _renderer.sharedMaterials;
            part.SetActive(false);
            return part.transform;
        }

        private void SplitHead()
        {
            int[] triangles = _fullMesh.triangles;
            var bodyTriangles = new List<int>(triangles.Length);
            var headTriangles = new List<int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int triangle = t / 3;
                bool isHead = (_headTriangles[triangle / 8] & (1 << (triangle % 8))) != 0;
                List<int> list = isHead ? headTriangles : bodyTriangles;
                list.Add(triangles[t]);
                list.Add(triangles[t + 1]);
                list.Add(triangles[t + 2]);
            }

            _bodyMesh = Instantiate(_fullMesh);
            _bodyMesh.name = "LungeBody";
            _bodyMesh.SetTriangles(bodyTriangles, 0);

            // 머리 정점을 머리 뼈 기준 좌표로 옮겨 굳힌다. 머리 뼈 자리에 두면 원래 머리와 겹친다.
            Matrix4x4 toHead = _fullMesh.bindposes[
                System.Array.IndexOf(_renderer.bones, _headBone)
            ];
            Vector3[] vertices = _fullMesh.vertices;
            Vector3[] normals = _fullMesh.normals;
            Vector2[] uv = _fullMesh.uv;
            var remap = new int[vertices.Length];
            System.Array.Fill(remap, -1);
            var headVertices = new List<Vector3>();
            var headNormals = new List<Vector3>();
            var headUv = new List<Vector2>();
            for (int i = 0; i < headTriangles.Count; i++)
            {
                int vertex = headTriangles[i];
                if (remap[vertex] < 0)
                {
                    remap[vertex] = headVertices.Count;
                    headVertices.Add(toHead.MultiplyPoint3x4(vertices[vertex]));
                    headNormals.Add(toHead.MultiplyVector(normals[vertex]).normalized);
                    headUv.Add(uv[vertex]);
                }

                headTriangles[i] = remap[vertex];
            }

            _headMesh = new Mesh { name = "LungeHead" };
            _headMesh.SetVertices(headVertices);
            _headMesh.SetNormals(headNormals);
            _headMesh.SetUVs(0, headUv);
            _headMesh.SetTriangles(headTriangles, 0);
        }

        // 앞(+Z)으로 길이 1인 통. 길이는 뻗은 만큼 Z 배율로 늘인다.
        private Mesh BuildNeck()
        {
            var vertices = new Vector3[NeckSides * 2];
            var normals = new Vector3[NeckSides * 2];
            var uv = new Vector2[NeckSides * 2];
            var triangles = new int[NeckSides * 6];
            for (int i = 0; i < NeckSides; i++)
            {
                float angle = i * Mathf.PI * 2f / NeckSides;
                var around = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                vertices[i] = around * _neckRadius;
                vertices[i + NeckSides] = around * _neckRadius + Vector3.forward;
                normals[i] = around;
                normals[i + NeckSides] = around;
                uv[i] = _neckUv;
                uv[i + NeckSides] = _neckUv;
                int next = (i + 1) % NeckSides;
                int at = i * 6;
                triangles[at] = i;
                triangles[at + 1] = next;
                triangles[at + 2] = i + NeckSides;
                triangles[at + 3] = next;
                triangles[at + 4] = next + NeckSides;
                triangles[at + 5] = i + NeckSides;
            }

            return new Mesh
            {
                name = "LungeNeck",
                vertices = vertices,
                normals = normals,
                uv = uv,
                triangles = triangles,
            };
        }
    }
}
