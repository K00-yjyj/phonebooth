using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Monster;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration
{
    // 백룸 모드 맵(GeneratedMap)에 TempMapGenerator가 붙인다. 맵 가장자리를 넘은 플레이어·괴물을 반대편으로 옮겨
    // 끝없이 이어진 것처럼 보이게 한다. 맵 자체는 유한하므로 미션·아이템·탈출은 다른 맵과 같다.
    //   - 가장자리 너머에 맵 가장자리 부분의 메시·충돌체만 복사해 둔다(Mirror). 순간이동 전후 화면이 같아 이음새가 안 보인다.
    //     복사본에는 네트워크 오브젝트(플레이어·괴물·미션·아이템)가 없다. 대신 매 프레임 그 메시만 가까운 복사 위치에 그린다(DrawImages).
    //     안 그리면 눈앞 아이템이 이음새를 넘는 순간 사라지고, 이음새 너머 괴물이 안 보이다가 넘어오자마자 때린다.
    //   - 플레이어는 소유자 PC가, 괴물은 서버가 옮긴다. 다른 PC에서 미끄러져 보이지 않게 NetworkTransform.Teleport를 쓴다.
    //   - 괴물(서버)은 목적지를 가장 가까운 복사 위치로 바꿔, 이음새를 넘는 길이 더 짧으면 그쪽으로 간다.
    //   - 조명은 방 조명 대신 그림자 없는 밝은 환경광과 옅은 안개를 쓴다. 맵이 사라지면 원래 값으로 돌린다.
    public sealed class BackroomsMap : MonoBehaviour
    {
        // 복사해 둘 가장자리 폭(칸). 복사본 끝(둘레 판)이 안개에 다 덮여야 끝없이 이어진 것처럼 보인다.
        public const int MirrorCells = 5;
        private const float Tile = 6f;
        private const float MirrorBand = MirrorCells * Tile;

        // URP 안개는 카메라와의 직선거리가 아니라 앞쪽 깊이로 잰다. 화면 모서리(가로 시야 약 90도)에서는
        // 직선거리의 0.65배쯤만 깊이로 잡혀, 복사본 폭만큼 안개를 두면 옆쪽 둘레 판이 덜 가려진 벽으로 보인다.
        private const float FogStart = 4f;
        private const float FogEnd = MirrorBand * 0.6f;
        private const float MonsterSearchInterval = 1f;

        // 1층뿐이라 "다른 층"에 둬야 하는 미션 자리(정보 단말기 등)를 이만큼 떨어진 곳으로 대신한다.
        // 14칸 맵에서 가장자리 너머로 잰 가장 먼 거리가 약 59m라 그보다 넉넉히 작게 둔다.
        public const float SeparatedDistance = 40f;

        private static readonly Color _ambientColor = new Color(1.15f, 1.08f, 0.85f);
        private static readonly Color _fogColor = new Color(0.93f, 0.88f, 0.64f);

        private Vector2 _size;
        private Transform _mirror;
        private MonsterBrain[] _monsters = System.Array.Empty<MonsterBrain>();
        private float _nextMonsterSearch;
        private RenderSettingsSnapshot _saved;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly HashSet<Renderer> _farLods = new HashSet<Renderer>();
        private readonly Dictionary<SkinnedMeshRenderer, Mesh> _baked =
            new Dictionary<SkinnedMeshRenderer, Mesh>();
        private readonly Dictionary<SkinnedMeshRenderer, int> _bakedFrame =
            new Dictionary<SkinnedMeshRenderer, int>();
        private NetworkObject[] _networkObjects = System.Array.Empty<NetworkObject>();
        private float _nextObjectSearch;

        public static BackroomsMap Current { get; private set; }
        public Transform Mirror => _mirror;

        public void Init(Vector2 size, IEnumerable<Transform> sources)
        {
            _size = size;
            Current = this;
            _saved = RenderSettingsSnapshot.Capture();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = _ambientColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;

            // GeneratedMap 아래에 두면 방 목록을 읽는 다른 기능(PDA·환풍구·기록)이 복사본을 방으로 착각한다.
            _mirror = new GameObject("BackroomsMirror").transform;
            float band = MirrorBand;
            var region = Rect.MinMaxRect(-band, -band, size.x + band, size.y + band);
            foreach (var source in sources)
            {
                CopyRenderers(source, region);
                CopyColliders(source, region);
            }

            AddHaze(region);
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }

            _saved?.Restore();
            if (_mirror != null)
            {
                Destroy(_mirror.gameObject);
            }

            foreach (var mesh in _baked.Values)
            {
                Destroy(mesh);
            }
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                return;
            }

            var player = network.LocalClient?.PlayerObject;
            if (player != null)
            {
                WrapPlayer(player);
            }
        }

        // 괴물 AI가 Update에서 목적지를 정한 뒤에 바꿔야 덮어쓰이지 않는다.
        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                return;
            }

            DrawImages(network);
            if (!network.IsServer)
            {
                return;
            }

            if (Time.time >= _nextMonsterSearch)
            {
                _nextMonsterSearch = Time.time + MonsterSearchInterval;
                _monsters = FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None);
            }

            foreach (var monster in _monsters)
            {
                if (monster != null && !monster.IsInVent)
                {
                    WrapMonster(monster);
                }
            }
        }

        // 맵 밖이면 반대편으로 옮길 거리. 맵 안이면 0이다.
        private Vector3 WrapOffset(Vector3 position) =>
            new Vector3(WrapAxis(position.x, _size.x), 0f, WrapAxis(position.z, _size.y));

        private static float WrapAxis(float value, float size)
        {
            if (value < 0f)
            {
                return size;
            }

            return value >= size ? -size : 0f;
        }

        // 가장자리를 넘어가는 길까지 쳐서 잰 수평 거리.
        public float Distance(Vector3 a, Vector3 b)
        {
            var nearest = NearestImage(b, a);
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(nearest.x, nearest.z));
        }

        // target을 맵 크기만큼 옮긴 위치 중 from에서 가장 가까운 것.
        private Vector3 NearestImage(Vector3 target, Vector3 from)
        {
            float x = target.x + _size.x * Mathf.Round((from.x - target.x) / _size.x);
            float z = target.z + _size.y * Mathf.Round((from.z - target.z) / _size.y);
            return new Vector3(x, target.y, z);
        }

        private void WrapPlayer(NetworkObject player)
        {
            var offset = WrapOffset(player.transform.position);
            if (offset == Vector3.zero)
            {
                return;
            }

            // CharacterController는 켜진 채로 위치를 바꾸면 무시되므로 잠깐 끈다(ElevatorShaft와 같은 방식).
            var controller = player.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            Teleport(player.transform, player.transform.position + offset);
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

        private void WrapMonster(MonsterBrain monster)
        {
            var agent = monster.GetComponent<NavMeshAgent>();
            if (agent == null || !agent.isOnNavMesh)
            {
                return;
            }

            bool moving = agent.hasPath || agent.pathPending;
            var destination = agent.destination;
            var offset = WrapOffset(monster.transform.position);
            if (offset != Vector3.zero)
            {
                agent.Warp(monster.transform.position + offset);
                Teleport(monster.transform, monster.transform.position);
            }

            if (!moving)
            {
                return;
            }

            // 목적지가 이음새 너머로 더 가까우면 복사본 쪽 위치로 바꾼다. 복사본 NavMesh 밖이면 그대로 둔다.
            var image = NearestImage(destination, monster.transform.position);
            if (
                (offset != Vector3.zero || (image - destination).sqrMagnitude > 1f)
                && NavMesh.SamplePosition(image, out var hit, 1.5f, NavMesh.AllAreas)
            )
            {
                agent.SetDestination(hit.position);
            }
        }

        // 네트워크 오브젝트의 메시를 보는 사람 근처의 복사 위치에 그린다. 그림일 뿐이라 충돌·상호작용은 없다(넘어가야 집을 수 있다).
        // 움직임·애니메이션이 매 프레임 바뀌므로 복사해 두지 않고 그때그때 그린다. 스킨 메시(플레이어·괴물)는 그 프레임 모양을 굳혀 그린다.
        private void DrawImages(NetworkManager network)
        {
            var camera = Camera.main;
            var viewer = network.LocalClient?.PlayerObject;
            if (camera == null && viewer == null)
            {
                return;
            }

            var eye = camera != null ? camera.transform.position : viewer.transform.position;
            if (Time.time >= _nextObjectSearch)
            {
                _nextObjectSearch = Time.time + MonsterSearchInterval;
                RefreshNetworkObjects(network);
            }

            foreach (var networkObject in _networkObjects)
            {
                if (networkObject == null || !networkObject.IsSpawned)
                {
                    continue;
                }

                var position = networkObject.transform.position;
                bool collected = false;
                foreach (var offset in NearbyOffsets(position, eye))
                {
                    if (!collected)
                    {
                        networkObject.GetComponentsInChildren(_renderers);
                        collected = true;
                    }

                    foreach (var renderer in _renderers)
                    {
                        DrawImage(renderer, offset);
                    }
                }
            }
        }

        private void RefreshNetworkObjects(NetworkManager network)
        {
            _networkObjects = network.SpawnManager.SpawnedObjectsList.ToArray();
            _farLods.Clear();
            foreach (var networkObject in _networkObjects)
            {
                if (networkObject == null)
                {
                    continue;
                }

                foreach (var group in networkObject.GetComponentsInChildren<LODGroup>())
                {
                    foreach (var lod in group.GetLODs().Skip(1))
                    {
                        _farLods.UnionWith(lod.renderers.Where(renderer => renderer != null));
                    }
                }
            }
        }

        // 보는 사람과 MirrorBand 안으로 가까운 복사 위치(원래 자리 제외).
        private IEnumerable<Vector3> NearbyOffsets(Vector3 position, Vector3 eye)
        {
            var from = new Vector2(eye.x, eye.z);
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    var offset = new Vector3(x * _size.x, 0f, z * _size.y);
                    var image = new Vector2(position.x + offset.x, position.z + offset.z);
                    if ((x != 0 || z != 0) && Vector2.Distance(image, from) < MirrorBand)
                    {
                        yield return offset;
                    }
                }
            }
        }

        private void DrawImage(Renderer renderer, Vector3 offset)
        {
            if (!renderer.enabled || renderer.forceRenderingOff || _farLods.Contains(renderer))
            {
                return;
            }

            Mesh mesh;
            Matrix4x4 matrix;
            switch (renderer)
            {
                case MeshRenderer:
                    var filter = renderer.GetComponent<MeshFilter>();
                    mesh = filter != null ? filter.sharedMesh : null;
                    matrix = renderer.localToWorldMatrix;
                    break;
                case SkinnedMeshRenderer skinned:
                    mesh = Bake(skinned);
                    var pose = skinned.transform;
                    matrix = Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one);
                    break;
                default:
                    return;
            }

            if (mesh == null || mesh.subMeshCount == 0)
            {
                return;
            }

            matrix = Matrix4x4.Translate(offset) * matrix;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null)
                {
                    continue;
                }

                var parameters = new RenderParams(materials[i])
                {
                    layer = renderer.gameObject.layer,
                    shadowCastingMode = renderer.shadowCastingMode,
                    receiveShadows = renderer.receiveShadows,
                };
                // 외곽선처럼 서브메시 수보다 많이 붙인 재질은 마지막 서브메시를 한 번 더 그린다(Unity와 같은 규칙).
                Graphics.RenderMesh(parameters, mesh, Mathf.Min(i, mesh.subMeshCount - 1), matrix);
            }
        }

        // 한 프레임에 여러 복사 위치에 그려도 한 번만 굳힌다.
        private Mesh Bake(SkinnedMeshRenderer skinned)
        {
            if (skinned.sharedMesh == null)
            {
                return null;
            }

            if (!_baked.TryGetValue(skinned, out var mesh) || mesh == null)
            {
                mesh = new Mesh { name = skinned.name + " (Backrooms image)" };
                mesh.MarkDynamic();
                _baked[skinned] = mesh;
                _bakedFrame[skinned] = -1;
            }

            if (_bakedFrame[skinned] != Time.frameCount)
            {
                skinned.BakeMesh(mesh, true);
                _bakedFrame[skinned] = Time.frameCount;
            }

            return mesh;
        }

        private static void Teleport(Transform target, Vector3 position)
        {
            var networkTransform = target.GetComponent<NetworkTransform>();
            if (networkTransform != null && networkTransform.IsSpawned)
            {
                networkTransform.Teleport(position, target.rotation, target.localScale);
            }
            else
            {
                target.position = position;
            }
        }

        // 가장자리 너머 영역(region)에 걸치는 복사 위치마다 메시를 복사한다. 먼 LOD 단계는 빼서 겹쳐 그리지 않는다.
        private void CopyRenderers(Transform source, Rect region)
        {
            var farLods = new HashSet<Renderer>(
                source
                    .GetComponentsInChildren<LODGroup>()
                    .SelectMany(group => group.GetLODs().Skip(1))
                    .SelectMany(lod => lod.renderers)
                    .Where(renderer => renderer != null)
            );
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (
                    !renderer.enabled
                    || farLods.Contains(renderer)
                    || filter == null
                    || filter.sharedMesh == null
                )
                {
                    continue;
                }

                foreach (var offset in Offsets(renderer.bounds, region))
                {
                    var copy = NewCopy(renderer.transform, offset);
                    copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var copyRenderer = copy.AddComponent<MeshRenderer>();
                    copyRenderer.sharedMaterials = renderer.sharedMaterials;
                    // 씬의 해(Directional Light) 그림자까지 같아야 이음새에서 바닥 밝기가 안 바뀐다.
                    copyRenderer.shadowCastingMode = renderer.shadowCastingMode;
                    copyRenderer.receiveShadows = renderer.receiveShadows;
                }
            }
        }

        // NavMesh와 이음새 직후 발밑을 위해 충돌체도 복사한다. 트리거(상호작용 범위 등)는 뺀다.
        private void CopyColliders(Transform source, Rect region)
        {
            foreach (var collider in source.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger)
                {
                    continue;
                }

                foreach (var offset in Offsets(collider.bounds, region))
                {
                    var copy = NewCopy(collider.transform, offset);
                    switch (collider)
                    {
                        case BoxCollider box:
                            var copyBox = copy.AddComponent<BoxCollider>();
                            copyBox.center = box.center;
                            copyBox.size = box.size;
                            break;
                        case SphereCollider sphere:
                            var copySphere = copy.AddComponent<SphereCollider>();
                            copySphere.center = sphere.center;
                            copySphere.radius = sphere.radius;
                            break;
                        case CapsuleCollider capsule:
                            var copyCapsule = copy.AddComponent<CapsuleCollider>();
                            copyCapsule.center = capsule.center;
                            copyCapsule.radius = capsule.radius;
                            copyCapsule.height = capsule.height;
                            copyCapsule.direction = capsule.direction;
                            break;
                        case MeshCollider mesh:
                            var copyMesh = copy.AddComponent<MeshCollider>();
                            copyMesh.convex = mesh.convex;
                            copyMesh.sharedMesh = mesh.sharedMesh;
                            break;
                        default:
                            Destroy(copy);
                            break;
                    }
                }
            }
        }

        private IEnumerable<Vector3> Offsets(Bounds bounds, Rect region)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    var offset = new Vector3(x * _size.x, 0f, z * _size.y);
                    var area = new Rect(
                        bounds.min.x + offset.x,
                        bounds.min.z + offset.z,
                        bounds.size.x,
                        bounds.size.z
                    );
                    if ((x != 0 || z != 0) && area.Overlaps(region))
                    {
                        yield return offset;
                    }
                }
            }
        }

        private GameObject NewCopy(Transform original, Vector3 offset)
        {
            var copy = new GameObject(original.name);
            copy.layer = original.gameObject.layer;
            copy.transform.SetParent(_mirror, false);
            copy.transform.SetPositionAndRotation(original.position + offset, original.rotation);
            copy.transform.localScale = original.lossyScale;
            return copy;
        }

        // 복사본 바깥은 아무것도 없어 배경이 보인다. 안개가 다 덮는 거리 밖에 둘레 판을 세워 안개 색으로 가린다.
        private void AddHaze(Rect region)
        {
            var center = region.center;
            foreach (
                var (position, scale) in new[]
                {
                    (new Vector3(region.xMin, 0f, center.y), new Vector3(0.1f, 30f, region.height)),
                    (new Vector3(region.xMax, 0f, center.y), new Vector3(0.1f, 30f, region.height)),
                    (new Vector3(center.x, 0f, region.yMin), new Vector3(region.width, 30f, 0.1f)),
                    (new Vector3(center.x, 0f, region.yMax), new Vector3(region.width, 30f, 0.1f)),
                }
            )
            {
                var haze = GameObject.CreatePrimitive(PrimitiveType.Cube);
                haze.name = "Haze";
                var collider = haze.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                haze.transform.SetParent(_mirror, false);
                haze.transform.position = position;
                haze.transform.localScale = scale;
                var renderer = haze.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _mirror
                    .GetComponentsInChildren<MeshRenderer>()
                    .Select(r => r.sharedMaterial)
                    .FirstOrDefault(m => m != null);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
