using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.MapGeneration.Rooms
{
    /// <summary>
    /// Shows one teammate per SecurityControlRoom screen, filmed from the ceiling corner of the
    /// room that teammate is in. Dead teammates stay on screen through their corpse. Screens without
    /// a teammate show static. Room prefabs are never modified.
    /// </summary>
    public sealed class SecurityRoomCctvSystem : MonoBehaviour
    {
        private const string GeneratedMapName = "GeneratedMap";
        private const int FeedWidth = 320;
        private const int FeedHeight = 180;

        // 렌더 예산. 켜진 화면끼리 초당 30번을 나누고 화면 하나는 초당 15장을 넘기지 않는다.
        // 내 카메라가 모니터 근처(같은 층 15 m)에서 모니터를 보고 있을 때만 그린다.
        private const float MaxRendersPerSecond = 30f;
        private const float MaxFeedFps = 15f;
        private const float IdleIntervalSeconds = 0.25f;
        private const float ViewerRange = 15f;
        private const float SameFloorHeight = 4f;
        private const float FeedFarClip = 15f;
        private const float RefreshSeconds = 1f;
        private const float MountCheckSeconds = 0.5f;
        private const float AimSharpness = 8f;
        private const float MaxFeedPitch = 75f;
        private const int NoiseWidth = 96;
        private const int NoiseHeight = 54;
        private const float NoiseIntervalSeconds = 0.08f;

        // 벽 부착 자리 찾기. 높이는 비추는 팀원의 발밑 기준이다.
        private const float WallProbeHeight = 1.6f;
        private const float MinMountHeight = 2.2f;
        private const float MaxMountHeight = 3.8f;
        private const float CeilingGap = 0.35f;
        private const float WallGap = 0.18f;
        private const float MinWallDistance = 1f;
        private const float MaxWallDistance = 30f;
        private const float MaxCeilingDistance = 8f;
        private const float MaxWallNormalY = 0.3f;
        private const float DoorClearance = 1.5f;
        private const float IdealViewDistance = 5f;
        private const float BodyLookHeight = 1.1f;
        private const float CorpseFloorOffset = 0.15f;

        [SerializeField]
        private Renderer[] _screenRenderers = Array.Empty<Renderer>();

        private sealed class Feed
        {
            public Renderer Screen;
            public Material OriginalMaterial;
            public Material LiveMaterial;
            public Material NoiseMaterial;
            public RenderTexture Texture;
            public Camera Camera;
            public FirstPersonPlayerController Player;
            public PlayerHealth Health;
            public Transform Room;
            public float NextMountCheck;
        }

        private readonly List<Feed> _feeds = new();
        private readonly List<Feed> _liveFeeds = new();
        private readonly Dictionary<Transform, Bounds> _roomBounds = new();
        private readonly Plane[] _viewerPlanes = new Plane[6];
        private FirstPersonPlayerController _localPlayer;
        private Camera[] _localCameras = Array.Empty<Camera>();
        private bool _viewerWasNear;
        private Transform _map;
        private Texture2D _noise;
        private Color32[] _noisePixels;
        private Coroutine _routine;

        public void Configure(Renderer[] screenRenderers)
        {
            _screenRenderers = screenRenderers ?? Array.Empty<Renderer>();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            CreateFeeds();
            _routine = StartCoroutine(Run());
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            CleanupFeeds();
        }

        private IEnumerator Run()
        {
            // 맵 생성기는 한 프레임에 방을 차례로 만든다. 한 프레임 기다리면 전체 맵을 한 번에 찾을 수 있다.
            yield return null;

            var nextRefresh = 0f;
            var nextNoise = 0f;
            var renderIndex = 0;
            var lastTick = Time.unscaledTime;
            while (_feeds.Count > 0)
            {
                var now = Time.unscaledTime;
                var tick = now - lastTick;
                lastTick = now;
                if (now >= nextRefresh)
                {
                    nextRefresh = now + RefreshSeconds;
                    RefreshRooms();
                    RefreshPlayers();
                }

                // 아무도 모니터를 보지 않으면 자리 찾기·잡음·렌더를 모두 쉰다.
                if (!IsViewerWatching())
                {
                    _viewerWasNear = false;
                    yield return new WaitForSecondsRealtime(IdleIntervalSeconds);
                    continue;
                }

                // 멀리 있는 동안 팀원이 방을 옮겼을 수 있으니 돌아오면 자리를 새로 찾는다.
                if (!_viewerWasNear)
                {
                    _viewerWasNear = true;
                    foreach (var feed in _feeds)
                    {
                        feed.Room = null;
                    }
                }

                if (now >= nextNoise)
                {
                    nextNoise = now + NoiseIntervalSeconds;
                    UpdateNoise();
                }

                _liveFeeds.Clear();
                foreach (var feed in _feeds)
                {
                    UpdateFeed(feed, now, tick);
                    if (feed.Player != null && feed.Room != null)
                    {
                        _liveFeeds.Add(feed);
                    }
                }

                if (_liveFeeds.Count == 0)
                {
                    yield return new WaitForSecondsRealtime(IdleIntervalSeconds);
                    continue;
                }

                // 잡음 화면은 차례에서 빼고 켜진 화면만 돌아가며 한 장씩 그린다.
                RenderFeed(_liveFeeds[renderIndex % _liveFeeds.Count]);
                renderIndex++;
                var rate = Mathf.Min(MaxRendersPerSecond, MaxFeedFps * _liveFeeds.Count);
                yield return new WaitForSecondsRealtime(1f / rate);
            }
        }

        // 내 카메라(죽었으면 관전 카메라)가 같은 층 15 m 안에서 모니터 벽을 시야에 두고 있는지 본다.
        private bool IsViewerWatching()
        {
            var viewer = FindViewerCamera();
            if (viewer == null)
            {
                return false;
            }

            var wall = _feeds[0].Screen.bounds;
            foreach (var feed in _feeds)
            {
                wall.Encapsulate(feed.Screen.bounds);
            }

            var offset = viewer.transform.position - wall.center;
            if (
                offset.sqrMagnitude > ViewerRange * ViewerRange
                || Mathf.Abs(offset.y) > SameFloorHeight
            )
            {
                return false;
            }

            GeometryUtility.CalculateFrustumPlanes(viewer, _viewerPlanes);
            return GeometryUtility.TestPlanesAABB(_viewerPlanes, wall);
        }

        // 플레이어 카메라에는 MainCamera 태그가 없어 내 플레이어에서 직접 찾는다. 네트워크 없는 씬은 Camera.main.
        private Camera FindViewerCamera()
        {
            if (_localPlayer == null)
            {
                return Camera.main;
            }

            if (_localPlayer.SpectatorCamera != null)
            {
                return _localPlayer.SpectatorCamera;
            }

            foreach (var camera in _localCameras)
            {
                if (camera != null && camera.isActiveAndEnabled)
                {
                    return camera;
                }
            }

            return null;
        }

        private void CreateFeeds()
        {
            _noise = new Texture2D(NoiseWidth, NoiseHeight, TextureFormat.RGBA32, false)
            {
                name = "SecurityCCTV_Noise",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            _noisePixels = new Color32[NoiseWidth * NoiseHeight];
            UpdateNoise();

            var count = Mathf.Min(4, _screenRenderers.Length);
            for (var index = 0; index < count; index++)
            {
                var screen = _screenRenderers[index];
                if (screen == null)
                {
                    continue;
                }

                var texture = CreateRenderTexture(index);
                var feed = new Feed
                {
                    Screen = screen,
                    OriginalMaterial = screen.sharedMaterial,
                    Texture = texture,
                    LiveMaterial = CreateScreenMaterial(screen, texture, $"Live_{index + 1:00}"),
                    NoiseMaterial = CreateScreenMaterial(screen, _noise, $"Noise_{index + 1:00}"),
                    Camera = CreateFeedCamera(index, texture),
                };
                screen.sharedMaterial = feed.NoiseMaterial;
                _feeds.Add(feed);
            }
        }

        private void RefreshRooms()
        {
            if (_map == null)
            {
                var map = GameObject.Find(GeneratedMapName);
                _map = map != null ? map.transform : null;
            }

            if (_map == null || _map.childCount == _roomBounds.Count)
            {
                return;
            }

            // 방은 맵의 직속 자식이다. 보안실도 포함한다. 보안실에 있는 팀원도 비춰야 하기 때문이다.
            foreach (Transform room in _map)
            {
                if (!_roomBounds.ContainsKey(room))
                {
                    _roomBounds[room] = CalculateRoomBounds(room);
                }
            }
        }

        // 화면 순서는 접속 번호 순으로 고정한다. 누가 누구인지는 표시하지 않는다.
        private void RefreshPlayers()
        {
            var all = FindObjectsByType<FirstPersonPlayerController>(FindObjectsSortMode.None);
            _localPlayer = all.FirstOrDefault(player => player.IsOwner);
            _localCameras =
                _localPlayer != null
                    ? _localPlayer.GetComponentsInChildren<Camera>(true)
                    : Array.Empty<Camera>();
            var players = all.OrderBy(player => player.OwnerClientId).Take(_feeds.Count).ToList();

            for (var index = 0; index < _feeds.Count; index++)
            {
                var feed = _feeds[index];
                var player = index < players.Count ? players[index] : null;
                if (feed.Player == player)
                {
                    continue;
                }

                feed.Player = player;
                feed.Health = player != null ? player.GetComponent<PlayerHealth>() : null;
                feed.Room = null;
                feed.NextMountCheck = 0f;
            }
        }

        private void UpdateFeed(Feed feed, float now, float tick)
        {
            if (feed.Player == null || _roomBounds.Count == 0)
            {
                ShowNoise(feed);
                return;
            }

            GetSubject(feed, out var floorY, out var lookTarget);
            var room = FindRoom(lookTarget, feed.Room);
            if (room == null)
            {
                ShowNoise(feed);
                return;
            }

            var cameraTransform = feed.Camera.transform;
            var roomChanged = room != feed.Room;
            if (roomChanged || now >= feed.NextMountCheck)
            {
                feed.NextMountCheck = now + MountCheckSeconds;
                var keep =
                    !roomChanged && CanSee(cameraTransform.position, lookTarget, feed.Player);
                if (!keep)
                {
                    feed.Room = room;
                    cameraTransform.position = FindMount(room, floorY, lookTarget, feed.Player);
                    cameraTransform.rotation = AimAt(cameraTransform.position, lookTarget);
                    if (roomChanged)
                    {
                        Debug.Log(
                            $"[SecurityRoomCCTV] {_feeds.IndexOf(feed) + 1}번 화면: {room.name}, "
                                + $"카메라 높이 {cameraTransform.position.y - floorY:0.0}m",
                            this
                        );
                    }
                }
            }

            // 렌더 간격마다 한 번 돌리므로 프레임이 아니라 지난 틱 이후 시간으로 따라간다.
            var blend = 1f - Mathf.Exp(-AimSharpness * tick);
            cameraTransform.rotation = Quaternion.Slerp(
                cameraTransform.rotation,
                AimAt(cameraTransform.position, lookTarget),
                blend
            );
            feed.Screen.sharedMaterial = feed.LiveMaterial;
        }

        private static void ShowNoise(Feed feed)
        {
            feed.Room = null;
            feed.Screen.sharedMaterial = feed.NoiseMaterial;
        }

        // 죽은 팀원은 래그돌 골반 위치를 비춘다. 시체를 끌고 가면 그 위치를 따라간다.
        private static void GetSubject(Feed feed, out float floorY, out Vector3 lookTarget)
        {
            if (feed.Health != null && feed.Health.IsDead)
            {
                lookTarget = feed.Health.CorpsePosition;
                floorY = lookTarget.y - CorpseFloorOffset;
                return;
            }

            floorY = feed.Player.transform.position.y;
            lookTarget = feed.Player.transform.position + (Vector3.up * BodyLookHeight);
        }

        // 방 범위는 벽이 맞닿은 곳에서 겹친다. 겹치면 더 작은 방(복도 안의 작은 방 등)을 고른다.
        private Transform FindRoom(Vector3 point, Transform current)
        {
            Transform best = null;
            var bestVolume = float.MaxValue;
            foreach (var entry in _roomBounds)
            {
                if (entry.Key == null || !entry.Value.Contains(point))
                {
                    continue;
                }

                var size = entry.Value.size;
                var volume = size.x * size.y * size.z;
                if (volume < bestVolume)
                {
                    best = entry.Key;
                    bestVolume = volume;
                }
            }

            // 문틀 사이처럼 어느 방에도 안 들어가는 순간에는 화면이 튀지 않게 이전 방을 유지한다.
            return best != null ? best : current;
        }

        // 팀원 위치에서 방 벽 쪽으로 쏴서 자리를 찾는다. 팀원에게서 보이는 벽이라 화면이 가리지 않는다.
        // 실제 CCTV처럼 천장 바로 아래에 두고, 너무 멀지도 가깝지도 않은 자리를 고른다.
        private Vector3 FindMount(
            Transform room,
            float floorY,
            Vector3 lookTarget,
            FirstPersonPlayerController player
        )
        {
            Physics.SyncTransforms();
            var origin = new Vector3(lookTarget.x, floorY + WallProbeHeight, lookTarget.z);
            var right = Flatten(room.right);
            var forward = Flatten(room.forward);
            Vector3[] directions =
            {
                (-right - forward).normalized,
                (right - forward).normalized,
                (-right + forward).normalized,
                (right + forward).normalized,
                -forward,
                right,
                forward,
                -right,
            };
            var doors = CollectDoorPositions(room);
            var bounds = _roomBounds[room];

            var found = false;
            var best = Vector3.zero;
            var bestScore = float.MaxValue;
            foreach (var direction in directions)
            {
                if (!TryHitWall(room, origin, direction, doors, out var mount))
                {
                    continue;
                }

                var ceilingY = FindCeilingY(room, mount, out var hitCeiling);
                if (!hitCeiling)
                {
                    ceilingY = bounds.max.y;
                }

                mount.y = Mathf.Clamp(
                    ceilingY - CeilingGap,
                    floorY + MinMountHeight,
                    floorY + MaxMountHeight
                );
                var score = Mathf.Abs(Vector3.Distance(mount, lookTarget) - IdealViewDistance);
                if (!CanSee(mount, lookTarget, player))
                {
                    score += 100f;
                }

                // 카메라는 15 m까지만 그린다. 그보다 먼 자리에서는 팀원이 안 보인다.
                if (Vector3.Distance(mount, lookTarget) > FeedFarClip - 1f)
                {
                    score += 50f;
                }

                if (score < bestScore)
                {
                    found = true;
                    best = mount;
                    bestScore = score;
                }
            }

            if (found)
            {
                return best;
            }

            // 벽을 못 찾으면 팀원 위쪽 방 안쪽에서 내려다본다.
            var toCenter = Flatten(bounds.center - lookTarget);
            return lookTarget + (toCenter * 2f) + (Vector3.up * (MinMountHeight - BodyLookHeight));
        }

        private static bool TryHitWall(
            Transform room,
            Vector3 origin,
            Vector3 direction,
            List<Vector3> doors,
            out Vector3 mount
        )
        {
            mount = default;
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
                return false;
            }

            // 문 구멍으로 빠져 옆 방 벽에 맞았거나, 가까운 소품·바닥에 맞은 경우는 버린다.
            if (
                !hit.transform.IsChildOf(room)
                || hit.distance < MinWallDistance
                || Mathf.Abs(hit.normal.y) > MaxWallNormalY
            )
            {
                return false;
            }

            var candidate = hit.point + (Flatten(hit.normal) * WallGap);
            foreach (var door in doors)
            {
                var offset = new Vector2(candidate.x - door.x, candidate.z - door.z);
                if (offset.sqrMagnitude < DoorClearance * DoorClearance)
                {
                    return false;
                }
            }

            mount = candidate;
            return true;
        }

        // 비추는 팀원 자신의 충돌체(캡슐·래그돌)에 맞는 것은 가린 것으로 보지 않는다.
        private static bool CanSee(Vector3 from, Vector3 target, FirstPersonPlayerController player)
        {
            return !Physics.Linecast(
                    from,
                    target,
                    out RaycastHit hit,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                ) || hit.transform.IsChildOf(player.transform);
        }

        // 천장에 걸리는 가장 가까운 자기 방 표면을 쓴다. 매달린 조명처럼 충돌체 없는 물체는 무시된다.
        private static float FindCeilingY(Transform room, Vector3 below, out bool found)
        {
            var best = float.MaxValue;
            foreach (
                RaycastHit hit in Physics.RaycastAll(
                    below,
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
            var points = room.Find("Points");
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

        private static Quaternion AimAt(Vector3 position, Vector3 target)
        {
            var direction = (target - position).normalized;
            var horizontalLength = new Vector2(direction.x, direction.z).magnitude;
            var yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            var pitch = -Mathf.Atan2(direction.y, horizontalLength) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -MaxFeedPitch, MaxFeedPitch);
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

        // 본인 몸은 1인칭이라 본인 화면에서 숨겨져 있다. 찍는 동안만 보이게 했다가 되돌린다.
        private static void RenderFeed(Feed feed)
        {
            if (feed.Player == null || feed.Room == null)
            {
                return;
            }

            var hiddenBody = feed.Player.IsFirstPersonBodyShown;
            if (hiddenBody)
            {
                feed.Player.SetCharacterVisible(true);
            }

            feed.Camera.Render();

            if (hiddenBody)
            {
                feed.Player.SetCharacterVisible(false);
            }
        }

        private void UpdateNoise()
        {
            for (var index = 0; index < _noisePixels.Length; index++)
            {
                var value = (byte)UnityEngine.Random.Range(10, 150);
                _noisePixels[index] = new Color32(value, value, value, 255);
            }

            _noise.SetPixels32(_noisePixels);
            _noise.Apply(false);
        }

        private Camera CreateFeedCamera(int feedIndex, RenderTexture texture)
        {
            var cameraObject = new GameObject($"SecurityCCTV_{feedIndex + 1:00}");
            cameraObject.transform.SetParent(transform, false);

            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.targetTexture = texture;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.005f, 0.008f, 0.009f, 1f);
            camera.fieldOfView = 66f;
            camera.nearClipPlane = 0.08f;
            // 팀원은 5 m 안팎에서 비춘다. 멀리까지 그리지 않고 UI 레이어도 뺀다.
            camera.farClipPlane = FeedFarClip;
            camera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = true;
            camera.depth = -20f;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderShadows = false;
            cameraData.antialiasing = AntialiasingMode.None;
            return camera;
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
            Texture texture,
            string label
        )
        {
            var baseMaterial = renderer.sharedMaterial;
            var material =
                baseMaterial != null
                    ? new Material(baseMaterial)
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = $"SecurityCCTV_{label} (Runtime)";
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

        private void CleanupFeeds()
        {
            foreach (var feed in _feeds)
            {
                if (feed.Screen != null)
                {
                    feed.Screen.sharedMaterial = feed.OriginalMaterial;
                }

                if (feed.Camera != null)
                {
                    Destroy(feed.Camera.gameObject);
                }

                if (feed.Texture != null)
                {
                    feed.Texture.Release();
                    Destroy(feed.Texture);
                }

                Destroy(feed.LiveMaterial);
                Destroy(feed.NoiseMaterial);
            }

            if (_noise != null)
            {
                Destroy(_noise);
                _noise = null;
            }

            _feeds.Clear();
            _roomBounds.Clear();
            _map = null;
        }
    }
}
