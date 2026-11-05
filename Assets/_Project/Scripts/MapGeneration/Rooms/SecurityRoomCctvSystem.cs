using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.MapGeneration.Rooms
{
    /// <summary>
    /// Connects the first four SecurityControlRoom screens to live views of rooms
    /// after the procedural map has been created. Target room prefabs are never modified.
    /// </summary>
    public sealed class SecurityRoomCctvSystem : MonoBehaviour
    {
        private const string GeneratedMapName = "GeneratedMap";
        private const int FeedWidth = 320;
        private const int FeedHeight = 180;
        private const float BindRetrySeconds = 1f;
        private const int BindRetryCount = 30;
        private const float RenderIntervalSeconds = 0.03f;

        // 벽 부착 자리 찾기. 높이는 방 바닥 기준이다.
        private const float WallProbeHeight = 1.6f;
        private const float MinMountHeight = 2.2f;
        private const float CeilingGap = 0.35f;
        private const float LookHeight = 1.2f;
        private const float WallGap = 0.18f;
        private const float MinWallDistance = 1f;
        private const float MaxWallDistance = 30f;
        private const float MaxCeilingDistance = 8f;
        private const float MaxWallNormalY = 0.3f;
        private const float DoorClearance = 1.5f;
        private const float WallContact = 0.02f;
        private const float MaxFeedPitch = 35f;
        private const string ModelBodyPath = "Base/Camera";
        private const float MaxBackWallDistance = 3f;

        [SerializeField]
        private GameObject _surveillanceCameraPrefab;

        [SerializeField]
        private Renderer[] _screenRenderers = Array.Empty<Renderer>();

        private readonly List<Camera> _feedCameras = new();
        private readonly List<GameObject> _cameraRigs = new();
        private readonly List<RenderTexture> _renderTextures = new();
        private readonly List<Material> _screenMaterials = new();
        private Material[] _originalScreenMaterials = Array.Empty<Material>();
        private Coroutine _bindingRoutine;
        private Coroutine _renderRoutine;
        private int _connectedFeedCount;

        public void Configure(GameObject surveillanceCameraPrefab, Renderer[] screenRenderers)
        {
            _surveillanceCameraPrefab = surveillanceCameraPrefab;
            _screenRenderers = screenRenderers ?? Array.Empty<Renderer>();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            _bindingRoutine = StartCoroutine(BindWhenMapIsReady());
        }

        private void OnDisable()
        {
            if (_bindingRoutine != null)
            {
                StopCoroutine(_bindingRoutine);
                _bindingRoutine = null;
            }

            if (_renderRoutine != null)
            {
                StopCoroutine(_renderRoutine);
                _renderRoutine = null;
            }

            CleanupFeeds();
        }

        private IEnumerator BindWhenMapIsReady()
        {
            // The map generator instantiates rooms one by one in a single frame, so OnEnable runs
            // before later rooms exist. Waiting a frame lets the whole map be searched at once.
            yield return null;

            for (var attempt = 0; attempt < BindRetryCount; attempt++)
            {
                var targets = FindFeedTargets();
                if (targets.Count > _connectedFeedCount)
                {
                    BindFeeds(targets);
                }

                if (_connectedFeedCount >= Mathf.Min(4, _screenRenderers.Length))
                {
                    yield break;
                }

                yield return new WaitForSecondsRealtime(BindRetrySeconds);
            }

            if (_connectedFeedCount == 0)
            {
                Debug.Log(
                    "[SecurityRoomCCTV] GeneratedMap에서 복도/배관실/기계실을 찾지 못해 "
                        + "기존 정적 CCTV 화면을 유지합니다.",
                    this
                );
            }
        }

        private List<Transform> FindFeedTargets()
        {
            var map = GameObject.Find(GeneratedMapName);
            if (map == null)
            {
                return new List<Transform>();
            }

            // Rooms are direct children of the map. The security room itself is never a feed.
            var allRooms = map
                .transform.Cast<Transform>()
                .Where(room => !transform.IsChildOf(room))
                .OrderBy(room => (room.position - transform.position).sqrMagnitude)
                .ToList();
            var feedLimit = Mathf.Min(4, _screenRenderers.Length);
            var result = new List<Transform>(feedLimit);

            result.AddRange(
                allRooms.Where(t => MatchesGeneratedRoomName(t.name, "Corridor_A")).Take(2)
            );
            AddNearestRoom(allRooms, result, "ElevatorShaft_A");
            AddNearestRoom(allRooms, result, "MachineRoom_A");

            // Fill the remaining screens with the nearest other rooms so every screen shows a
            // different place even when a preferred room was not generated.
            result.AddRange(allRooms.Where(room => !result.Contains(room)));

            return result.Take(feedLimit).ToList();
        }

        private void AddNearestRoom(
            IEnumerable<Transform> allRooms,
            ICollection<Transform> result,
            string roomName
        )
        {
            var room = allRooms.FirstOrDefault(t => MatchesGeneratedRoomName(t.name, roomName));
            if (room != null && !result.Contains(room))
            {
                result.Add(room);
            }
        }

        private static bool MatchesGeneratedRoomName(string objectName, string roomName)
        {
            return objectName.Equals(roomName, StringComparison.Ordinal)
                || objectName.EndsWith("_" + roomName, StringComparison.Ordinal)
                || objectName.StartsWith(roomName + "(", StringComparison.Ordinal);
        }

        private void BindFeeds(IReadOnlyList<Transform> targets)
        {
            CleanupFeeds();

            if (_originalScreenMaterials.Length != _screenRenderers.Length)
            {
                _originalScreenMaterials = _screenRenderers
                    .Select(renderer => renderer != null ? renderer.sharedMaterial : null)
                    .ToArray();
            }

            var count = Mathf.Min(targets.Count, _screenRenderers.Length);
            for (var index = 0; index < count; index++)
            {
                if (_screenRenderers[index] == null || targets[index] == null)
                {
                    continue;
                }

                var camera = CreateFeedCamera(targets[index], index);
                var texture = CreateRenderTexture(index);
                camera.targetTexture = texture;

                var material = CreateScreenMaterial(_screenRenderers[index], texture, index);
                _screenRenderers[index].material = material;

                _feedCameras.Add(camera);
                _renderTextures.Add(texture);
                _screenMaterials.Add(material);
            }

            _connectedFeedCount = _feedCameras.Count;
            if (_connectedFeedCount > 0)
            {
                _renderRoutine = StartCoroutine(RenderFeeds());
                Debug.Log(
                    $"[SecurityRoomCCTV] 실시간 CCTV {_connectedFeedCount}개 연결: "
                        + string.Join(
                            ", ",
                            targets
                                .Take(_connectedFeedCount)
                                .Select(t => $"{t.name}({t.position.x:0},{t.position.z:0})")
                        ),
                    this
                );
            }
        }

        private Camera CreateFeedCamera(Transform room, int feedIndex)
        {
            var bounds = CalculateRoomBounds(room);
            GetCameraPose(
                room,
                bounds,
                feedIndex,
                out var position,
                out var lookTarget,
                out var wallNormal,
                out var ceilingY,
                out var placement
            );
            Debug.Log(
                $"[SecurityRoomCCTV] {feedIndex + 1}번 카메라 {room.name}: {placement}",
                this
            );

            var rig = new GameObject($"SecurityCCTV_{feedIndex + 1:00}_{room.name}");
            // Keep the feed stable when a target room animates, such as the elevator shaft.
            rig.transform.SetParent(transform, true);
            rig.transform.position = position;
            rig.transform.rotation = CreateLevelLookRotation(position, lookTarget, MaxFeedPitch);
            _cameraRigs.Add(rig);

            if (_surveillanceCameraPrefab != null)
            {
                var shell = Instantiate(_surveillanceCameraPrefab, rig.transform);
                shell.name = "SurveillanceCamera_Model";
                shell.transform.localPosition = Vector3.zero;
                shell.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                shell.transform.localScale = Vector3.one * 1.45f;

                // 이 모델은 벽판(루트) → 팔 끝 관절(Base) → 몸체(Camera) 구조다. 팔과 렌즈 모두
                // 각자의 +Z를 향한다. 벽판은 벽에 평평하게 세우고 몸체만 화면 방향으로 돌린다.
                Transform cameraBody = shell.transform.Find(ModelBodyPath);
                if (wallNormal != Vector3.zero && cameraBody != null)
                {
                    shell.transform.rotation = Quaternion.LookRotation(wallNormal, Vector3.up);
                    cameraBody.rotation = Quaternion.LookRotation(
                        rig.transform.forward,
                        Vector3.up
                    );
                }

                foreach (var collider in shell.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                }

                foreach (var body in shell.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                    body.detectCollisions = false;
                }

                if (wallNormal != Vector3.zero)
                {
                    Vector3 wallPoint = position - (wallNormal * WallGap);
                    SnapToWall(rig.transform, shell, wallPoint, wallNormal, ceilingY);
                }
            }

            var cameraObject = new GameObject("LiveFeedCamera");
            cameraObject.transform.SetParent(rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            cameraObject.transform.localRotation = Quaternion.identity;

            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.005f, 0.008f, 0.009f, 1f);
            camera.fieldOfView = 66f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = Mathf.Max(24f, bounds.size.magnitude * 2.5f);
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = true;
            camera.depth = -20f;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderShadows = false;
            cameraData.antialiasing = AntialiasingMode.None;
            return camera;
        }

        private static void GetCameraPose(
            Transform room,
            Bounds bounds,
            int feedIndex,
            out Vector3 position,
            out Vector3 lookTarget,
            out Vector3 wallNormal,
            out float ceilingY,
            out string placement
        )
        {
            if (MatchesGeneratedRoomName(room.name, "ElevatorShaft_A"))
            {
                position = room.TransformPoint(new Vector3(3f, 1.9f, 1.4f));
                lookTarget = room.TransformPoint(new Vector3(3f, 1.45f, 4.6f));
                ceilingY = float.NaN;

                // 엘리베이터를 정면으로 비추는 고정 자리는 그대로 두고, 바로 뒤쪽 벽에 붙인다.
                Physics.SyncTransforms();
                Vector3 back = -Flatten(lookTarget - position);
                if (
                    Physics.Raycast(
                        position,
                        back,
                        out RaycastHit wall,
                        MaxBackWallDistance,
                        Physics.AllLayers,
                        QueryTriggerInteraction.Ignore
                    )
                    && wall.transform.IsChildOf(room)
                    && Mathf.Abs(wall.normal.y) <= MaxWallNormalY
                )
                {
                    wallNormal = Flatten(wall.normal);
                    position = wall.point + (wallNormal * WallGap);
                    placement = "엘리베이터 고정 자리, 뒤쪽 벽에 부착";
                    return;
                }

                wallNormal = Vector3.zero;
                placement = "엘리베이터 고정 자리 (뒤쪽 벽 없음)";
                return;
            }

            if (
                TryFindWallMount(
                    room,
                    bounds,
                    feedIndex,
                    out position,
                    out lookTarget,
                    out wallNormal,
                    out ceilingY,
                    out placement
                )
            )
            {
                return;
            }

            wallNormal = Vector3.zero;
            ceilingY = float.NaN;

            var xSign = feedIndex % 2 == 0 ? -1f : 1f;
            var zSign = feedIndex < 2 ? -1f : 1f;
            var cameraHeight = Mathf.Clamp(
                room.position.y + 2.1f,
                bounds.min.y + 1.6f,
                bounds.max.y - 0.5f
            );
            var targetHeight = Mathf.Clamp(
                room.position.y + 1.35f,
                bounds.min.y + 1.1f,
                bounds.max.y - 0.8f
            );
            position = new Vector3(
                bounds.center.x + bounds.extents.x * 0.42f * xSign,
                cameraHeight,
                bounds.center.z + bounds.extents.z * 0.42f * zSign
            );
            lookTarget = new Vector3(bounds.center.x, targetHeight, bounds.center.z);
        }

        // 실제 CCTV처럼 천장 바로 아래 벽에 붙인다. 방 중심에서 모서리 쪽(대각선)으로 먼저 쏘고,
        // 모두 실패하면 벽 정면 쪽으로 쏜다. 문 근처는 문틀과 환풍구(막힌 문 자리)에 겹치므로 피한다.
        // 벽 충돌체가 천장까지 올라가지 않는 방이 있어 벽은 사람 키 높이에서 찾고, 높이는 그 뒤에 올린다.
        private static bool TryFindWallMount(
            Transform room,
            Bounds bounds,
            int feedIndex,
            out Vector3 position,
            out Vector3 lookTarget,
            out Vector3 wallNormal,
            out float ceilingY,
            out string placement
        )
        {
            Physics.SyncTransforms();
            float floorY = room.position.y;
            var origin = new Vector3(bounds.center.x, floorY + WallProbeHeight, bounds.center.z);
            lookTarget = new Vector3(bounds.center.x, floorY + LookHeight, bounds.center.z);

            Vector3 right = Flatten(room.right);
            Vector3 forward = Flatten(room.forward);
            Vector3[] corners =
            {
                (-right - forward).normalized,
                (right - forward).normalized,
                (-right + forward).normalized,
                (right + forward).normalized,
            };
            Vector3[] sides = { -forward, right, forward, -right };
            List<Vector3> doors = CollectDoorPositions(room);
            var misses = new Dictionary<string, int>();

            foreach (Vector3[] directions in new[] { corners, sides })
            {
                for (int step = 0; step < directions.Length; step++)
                {
                    Vector3 direction = directions[(feedIndex + step) % directions.Length];
                    if (
                        !TryHitWall(
                            room,
                            origin,
                            direction,
                            doors,
                            out position,
                            out wallNormal,
                            out string miss
                        )
                    )
                    {
                        misses[miss] = misses.TryGetValue(miss, out int count) ? count + 1 : 1;
                        continue;
                    }

                    // 천장은 붙일 자리 바로 위에서 찾는다. 충돌체가 없으면 방 모델의 맨 위를 쓴다.
                    var below = new Vector3(position.x, floorY + WallProbeHeight, position.z);
                    ceilingY = FindCeilingY(room, below, out bool hitCeiling);
                    if (!hitCeiling)
                    {
                        ceilingY = bounds.max.y;
                    }

                    position.y = Mathf.Max(floorY + MinMountHeight, ceilingY - CeilingGap);
                    placement =
                        $"{(directions == corners ? "모서리" : "벽 정면")} 벽, "
                        + $"천장 {ceilingY - floorY:0.0}m({(hitCeiling ? "충돌체" : "모델 높이")}), "
                        + $"카메라 높이 {position.y - floorY:0.0}m";
                    return true;
                }
            }

            position = default;
            wallNormal = Vector3.zero;
            ceilingY = float.NaN;
            placement =
                "벽을 찾지 못해 기존 위치 사용 ("
                + string.Join(", ", misses.Select(entry => $"{entry.Key} {entry.Value}"))
                + ")";
            return false;
        }

        private static bool TryHitWall(
            Transform room,
            Vector3 origin,
            Vector3 direction,
            List<Vector3> doors,
            out Vector3 position,
            out Vector3 wallNormal,
            out string miss
        )
        {
            position = default;
            wallNormal = Vector3.zero;
            if (
                !Physics.Raycast(
                    origin,
                    direction,
                    out RaycastHit hit,
                    MaxWallDistance,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                miss = "맞은 것 없음";
                return false;
            }

            // 문 구멍으로 빠져 옆 방 벽에 맞았거나, 방 한가운데 기둥·소품에 맞은 경우는 버린다.
            if (!hit.transform.IsChildOf(room))
            {
                miss = "옆 방";
                return false;
            }

            if (hit.distance < MinWallDistance || Mathf.Abs(hit.normal.y) > MaxWallNormalY)
            {
                miss = "가까운 소품";
                return false;
            }

            Vector3 mount = hit.point + (Flatten(hit.normal) * WallGap);
            foreach (Vector3 door in doors)
            {
                Vector2 offset = new Vector2(mount.x - door.x, mount.z - door.z);
                if (offset.sqrMagnitude < DoorClearance * DoorClearance)
                {
                    miss = "문 근처";
                    return false;
                }
            }

            position = mount;
            wallNormal = Flatten(hit.normal);
            miss = string.Empty;
            return true;
        }

        // 카메라 모델 크기와 기울기가 방마다 같지 않아 고정 간격으로는 벽에서 뜨거나 파묻힌다.
        // 모델의 가장 뒤쪽 점이 벽에 닿고 맨 위가 천장 밑에 오도록 장치 전체를 민다.
        private static void SnapToWall(
            Transform rig,
            GameObject model,
            Vector3 wallPoint,
            Vector3 wallNormal,
            float ceilingY
        )
        {
            // 벽에 닿는 기준은 벽판(모델 루트)이다. 몸체 끝까지 세면 몸체가 돌아간 만큼 벽판이 뜬다.
            bool hasPlate = model.GetComponent<Renderer>() != null;
            float behind = float.MaxValue;
            float top = float.MinValue;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                bool isPlate = !hasPlate || renderer.transform == model.transform;
                Bounds local = renderer.localBounds;
                Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var offset = new Vector3(
                        (corner & 1) == 0 ? -local.extents.x : local.extents.x,
                        (corner & 2) == 0 ? -local.extents.y : local.extents.y,
                        (corner & 4) == 0 ? -local.extents.z : local.extents.z
                    );
                    Vector3 point = toWorld.MultiplyPoint3x4(local.center + offset);
                    if (isPlate)
                    {
                        behind = Mathf.Min(behind, Vector3.Dot(point - wallPoint, wallNormal));
                    }

                    top = Mathf.Max(top, point.y);
                }
            }

            if (behind == float.MaxValue)
            {
                return;
            }

            Vector3 shift = wallNormal * (WallContact - behind);
            if (!float.IsNaN(ceilingY) && top > ceilingY - WallContact)
            {
                shift.y -= top - (ceilingY - WallContact);
            }

            rig.position += shift;
        }

        // 천장에 걸리는 가장 가까운 자기 방 표면을 쓴다. 매달린 조명처럼 충돌체 없는 물체는 무시된다.
        private static float FindCeilingY(Transform room, Vector3 center, out bool found)
        {
            float best = float.MaxValue;
            foreach (
                RaycastHit hit in Physics.RaycastAll(
                    center,
                    Vector3.up,
                    MaxCeilingDistance,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (hit.transform.IsChildOf(room) && hit.normal.y < -0.5f && hit.point.y < best)
                {
                    best = hit.point.y;
                }
            }

            found = best < float.MaxValue;
            return best;
        }

        private static List<Vector3> CollectDoorPositions(Transform room)
        {
            var doors = new List<Vector3>();
            Transform points = room.Find("Points");
            if (points == null)
            {
                return doors;
            }

            foreach (Transform point in points)
            {
                if (point.name.StartsWith("DoorPoint", StringComparison.Ordinal))
                {
                    doors.Add(point.position);
                }
            }

            return doors;
        }

        private static Vector3 Flatten(Vector3 value)
        {
            value.y = 0f;
            return value.sqrMagnitude > 0.0001f ? value.normalized : Vector3.forward;
        }

        private static Quaternion CreateLevelLookRotation(
            Vector3 position,
            Vector3 target,
            float maxPitch
        )
        {
            var direction = (target - position).normalized;
            var horizontalLength = new Vector2(direction.x, direction.z).magnitude;
            var yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            var pitch = -Mathf.Atan2(direction.y, horizontalLength) * Mathf.Rad2Deg;
            // 천장이 높은 방에서 방 중심을 보면 발밑만 비친다. 실제 CCTV처럼 맞은편까지 보이게 제한한다.
            pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);
            return Quaternion.Euler(pitch, yaw, 0f);
        }

        private static Bounds CalculateRoomBounds(Transform room)
        {
            var renderers = room.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(room.position + Vector3.up * 2.5f, new Vector3(6f, 5f, 6f));
            }

            var bounds = renderers[0].bounds;
            for (var index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }

            return bounds;
        }

        private static RenderTexture CreateRenderTexture(int feedIndex)
        {
            var texture = new RenderTexture(FeedWidth, FeedHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = $"SecurityCCTV_Feed_{feedIndex + 1:00}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
            };
            texture.Create();
            return texture;
        }

        private static Material CreateScreenMaterial(
            Renderer renderer,
            RenderTexture texture,
            int feedIndex
        )
        {
            var baseMaterial = renderer.sharedMaterial;
            var material =
                baseMaterial != null
                    ? new Material(baseMaterial)
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = $"SecurityCCTV_Live_{feedIndex + 1:00} (Runtime)";
            SetTextureIfSupported(material, "_BaseMap", texture);
            SetTextureIfSupported(material, "_MainTex", texture);
            SetTextureIfSupported(material, "_EmissionMap", texture);

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", new Color(0.62f, 0.78f, 0.8f, 1f));
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", new Color(0.62f, 0.78f, 0.8f, 1f));
            }

            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.28f, 0.42f, 0.44f, 1f));
            }

            return material;
        }

        private static void SetTextureIfSupported(
            Material material,
            string property,
            Texture texture
        )
        {
            if (material.HasProperty(property))
            {
                material.SetTexture(property, texture);
                material.SetTextureScale(property, new Vector2(1f, -1f));
                material.SetTextureOffset(property, new Vector2(0f, 1f));
            }
        }

        private IEnumerator RenderFeeds()
        {
            var index = 0;
            while (_feedCameras.Count > 0)
            {
                var camera = _feedCameras[index % _feedCameras.Count];
                if (camera != null && camera.targetTexture != null)
                {
                    camera.Render();
                }

                index++;
                yield return new WaitForSecondsRealtime(RenderIntervalSeconds);
            }
        }

        private void CleanupFeeds()
        {
            if (_renderRoutine != null)
            {
                StopCoroutine(_renderRoutine);
                _renderRoutine = null;
            }

            if (_originalScreenMaterials.Length == _screenRenderers.Length)
            {
                for (var index = 0; index < _screenRenderers.Length; index++)
                {
                    if (_screenRenderers[index] != null)
                    {
                        _screenRenderers[index].sharedMaterial = _originalScreenMaterials[index];
                    }
                }
            }

            foreach (var rig in _cameraRigs)
            {
                if (rig != null)
                {
                    Destroy(rig);
                }
            }

            foreach (var texture in _renderTextures)
            {
                if (texture != null)
                {
                    texture.Release();
                    Destroy(texture);
                }
            }

            foreach (var material in _screenMaterials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }

            _feedCameras.Clear();
            _cameraRigs.Clear();
            _renderTextures.Clear();
            _screenMaterials.Clear();
            _connectedFeedCount = 0;
        }
    }
}
