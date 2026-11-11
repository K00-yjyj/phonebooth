using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Player;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms
{
    /// <summary>
    /// SecurityControlRoom 모니터 4대에 팀원 1명씩, 그 팀원이 있는 층의 PDA 같은 지도를 띄운다.
    /// 왼쪽 위에 층(1F·2F·3F)이 뜨고 팀원이 층을 옮기면 화면도 그 층으로 바뀐다. 탐색 여부와 상관없이
    /// 모든 방을 그리고, 그 팀원만 점으로 찍는다(산 사람 초록, 죽은 사람은 시체 자리에 큰 빨강).
    /// 팀원이 없는 화면은 잡음이다. 미션·전화부스·이름은 그리지 않는다.
    /// 방 정보는 PdaMapSource로 읽기만 하고 PDA 쪽은 건드리지 않는다.
    /// </summary>
    public sealed class SecurityRoomCctvSystem : MonoBehaviour
    {
        private const int ScreenWidth = 384;
        private const int ScreenHeight = 216;
        private const float FloorHeight = 9f;

        // 내 카메라가 모니터 근처(같은 층 15 m)에서 모니터를 보고 있을 때만 다시 그린다.
        private const float DrawIntervalSeconds = 0.1f;
        private const float IdleIntervalSeconds = 0.25f;
        private const float ViewerRange = 15f;
        private const float SameFloorHeight = 4f;
        private const float RefreshSeconds = 1f;
        private const float NoiseIntervalSeconds = 0.08f;

        // 지도 칸. 위쪽 띠는 층 표시 자리다. 층마다 그 층 방에 맞춰 칸을 꽉 채운다.
        private const int MapLeft = 12;
        private const int MapTop = 42;
        private const int MapRight = ScreenWidth - 12;
        private const int MapBottom = ScreenHeight - 10;
        private const int LabelScale = 4;
        private const int RoomLineWidth = 2;
        private const int AliveRadius = 6;
        private const int DeadRadius = 11;
        private const float PulseSeconds = 1.2f;

        private static readonly Color32 _background = new Color32(6, 16, 10, 255);
        private static readonly Color32 _roomFill = new Color32(18, 92, 52, 255);
        private static readonly Color32 _roomLine = new Color32(120, 255, 175, 255);
        private static readonly Color32 _labelColor = new Color32(200, 255, 225, 255);
        private static readonly Color32 _aliveColor = new Color32(140, 255, 120, 255);
        private static readonly Color32 _pulseColor = new Color32(90, 200, 80, 255);
        private static readonly Color32 _deadColor = new Color32(255, 45, 35, 255);
        private static readonly Color32 _dotEdge = new Color32(0, 0, 0, 255);

        [SerializeField]
        private Renderer[] _screenRenderers = Array.Empty<Renderer>();

        private sealed class MapScreen
        {
            public Renderer Renderer;
            public Material OriginalMaterial;
            public Material MapMaterial;
            public Material NoiseMaterial;
            public Texture2D Texture;
            public Color32[] Pixels;
        }

        // 층 하나의 밑그림(방·문·층 표시)과 그 층 좌표를 화면으로 옮기는 값.
        private sealed class FloorMap
        {
            public Color32[] Pixels;
            public Rect World;
            public float Scale;
        }

        private readonly List<MapScreen> _screens = new();
        private readonly List<PlayerHealth> _players = new();
        private readonly Dictionary<int, FloorMap> _floors = new();
        private readonly Plane[] _viewerPlanes = new Plane[6];
        private PdaMapSource _source;
        private int _drawnRevision = -1;
        private FirstPersonPlayerController _localPlayer;
        private Camera[] _localCameras = Array.Empty<Camera>();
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

            _source = gameObject.AddComponent<PdaMapSource>();
            CreateScreens();
            _routine = StartCoroutine(Run());
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            CleanupScreens();
            if (_source != null)
            {
                Destroy(_source);
                _source = null;
            }
        }

        private IEnumerator Run()
        {
            // 맵 생성기는 한 프레임에 방을 차례로 만든다. 한 프레임 기다리면 전체 맵을 한 번에 읽을 수 있다.
            yield return null;

            var nextRefresh = 0f;
            var nextNoise = 0f;
            while (_screens.Count > 0)
            {
                var now = Time.unscaledTime;
                if (now >= nextRefresh)
                {
                    nextRefresh = now + RefreshSeconds;
                    _source.RefreshLayout();
                    RefreshPlayers();
                }

                if (!IsViewerWatching())
                {
                    yield return new WaitForSecondsRealtime(IdleIntervalSeconds);
                    continue;
                }

                if (_drawnRevision != _source.Revision)
                {
                    _drawnRevision = _source.Revision;
                    BuildFloorMaps();
                }

                if (now >= nextNoise)
                {
                    nextNoise = now + NoiseIntervalSeconds;
                    UpdateNoise();
                }

                DrawScreens(now);
                yield return new WaitForSecondsRealtime(DrawIntervalSeconds);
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

            var wall = _screens[0].Renderer.bounds;
            foreach (var screen in _screens)
            {
                wall.Encapsulate(screen.Renderer.bounds);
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

        // 화면 순서는 접속 번호 순으로 고정한다. 누가 누구인지는 표시하지 않는다.
        private void RefreshPlayers()
        {
            var all = FindObjectsByType<FirstPersonPlayerController>(FindObjectsSortMode.None);
            _localPlayer = all.FirstOrDefault(player => player.IsOwner);
            _localCameras =
                _localPlayer != null
                    ? _localPlayer.GetComponentsInChildren<Camera>(true)
                    : Array.Empty<Camera>();
            _players.Clear();
            foreach (var player in all.OrderBy(player => player.OwnerClientId))
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null)
                {
                    _players.Add(health);
                }
            }
        }

        private void CreateScreens()
        {
            _noise = new Texture2D(96, 54, TextureFormat.RGBA32, false)
            {
                name = "SecurityMap_Noise",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            _noisePixels = new Color32[_noise.width * _noise.height];
            UpdateNoise();

            var count = Mathf.Min(4, _screenRenderers.Length);
            for (var index = 0; index < count; index++)
            {
                var renderer = _screenRenderers[index];
                if (renderer == null)
                {
                    continue;
                }

                var texture = new Texture2D(ScreenWidth, ScreenHeight, TextureFormat.RGBA32, false)
                {
                    name = $"SecurityMap_{index + 1:00}",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var screen = new MapScreen
                {
                    Renderer = renderer,
                    OriginalMaterial = renderer.sharedMaterial,
                    Texture = texture,
                    Pixels = new Color32[ScreenWidth * ScreenHeight],
                    MapMaterial = CreateScreenMaterial(renderer, texture, $"Map_{index + 1:00}"),
                    NoiseMaterial = CreateScreenMaterial(renderer, _noise, $"Noise_{index + 1:00}"),
                };
                renderer.sharedMaterial = screen.NoiseMaterial;
                _screens.Add(screen);
            }
        }

        // 방 모양은 판 중에 바뀌지 않으니 층마다 한 번 그려 두고, 매번 그 위에 점만 찍는다.
        // 층마다 그 층 방 범위에 맞춰 화면을 꽉 채운다.
        private void BuildFloorMaps()
        {
            _floors.Clear();
            if (_source.Unavailable)
            {
                return;
            }

            foreach (var room in _source.Rooms)
            {
                if (!_floors.TryGetValue(room.Floor, out var map))
                {
                    map = new FloorMap { World = room.Area };
                    _floors[room.Floor] = map;
                }

                map.World = Rect.MinMaxRect(
                    Mathf.Min(map.World.xMin, room.Area.xMin),
                    Mathf.Min(map.World.yMin, room.Area.yMin),
                    Mathf.Max(map.World.xMax, room.Area.xMax),
                    Mathf.Max(map.World.yMax, room.Area.yMax)
                );
            }

            foreach (var entry in _floors)
            {
                var map = entry.Value;
                map.Scale = Mathf.Min(
                    (MapRight - MapLeft) / Mathf.Max(map.World.width, 1f),
                    (MapBottom - MapTop) / Mathf.Max(map.World.height, 1f)
                );
                map.Pixels = new Color32[ScreenWidth * ScreenHeight];
                Array.Fill(map.Pixels, _background);
                DrawFloor(map, entry.Key);
                DrawText(map.Pixels, $"{entry.Key + 1}F", 10, 8, LabelScale, _labelColor);
            }
        }

        private void DrawFloor(FloorMap map, int floor)
        {
            foreach (var room in _source.Rooms)
            {
                if (room.Floor != floor)
                {
                    continue;
                }

                var min = Project(map, room.Area.min);
                var max = Project(map, room.Area.max);
                var left = Mathf.RoundToInt(min.x);
                var right = Mathf.RoundToInt(max.x);
                var top = Mathf.RoundToInt(max.y);
                var bottom = Mathf.RoundToInt(min.y);
                const int Edge = RoomLineWidth - 1;
                FillRect(map.Pixels, left, top, right, bottom, _roomFill);
                FillRect(map.Pixels, left, top, right, top + Edge, _roomLine);
                FillRect(map.Pixels, left, bottom - Edge, right, bottom, _roomLine);
                FillRect(map.Pixels, left, top, left + Edge, bottom, _roomLine);
                FillRect(map.Pixels, right - Edge, top, right, bottom, _roomLine);
            }

            // 문 자리는 선을 지워 방끼리 이어진 것이 보이게 한다(PDA와 같은 1 m 폭).
            foreach (var door in _source.Doors)
            {
                if (door.Floor != floor)
                {
                    continue;
                }

                var center = Project(map, door.Position);
                var half = door.Vertical
                    ? new Vector2(RoomLineWidth + 1, map.Scale)
                    : new Vector2(map.Scale, RoomLineWidth + 1);
                FillRect(
                    map.Pixels,
                    Mathf.RoundToInt(center.x - half.x),
                    Mathf.RoundToInt(center.y - half.y),
                    Mathf.RoundToInt(center.x + half.x),
                    Mathf.RoundToInt(center.y + half.y),
                    _roomFill
                );
            }
        }

        // 화면 i는 접속 순서 i번째 팀원이다. 팀원이 없거나 그 층 지도가 없으면 잡음을 띄운다.
        private void DrawScreens(float now)
        {
            for (var index = 0; index < _screens.Count; index++)
            {
                var screen = _screens[index];
                var health = index < _players.Count ? _players[index] : null;
                if (health == null)
                {
                    screen.Renderer.sharedMaterial = screen.NoiseMaterial;
                    continue;
                }

                var dead = health.IsDead;
                var position = dead ? health.CorpsePosition : health.transform.position;

                // PDA와 같은 층 계산이다. 계단 중간에서는 발이 닿은 층으로 센다.
                var floor = Mathf.FloorToInt((position.y + 0.5f) / FloorHeight);
                if (!_floors.TryGetValue(floor, out var map))
                {
                    screen.Renderer.sharedMaterial = screen.NoiseMaterial;
                    continue;
                }

                Array.Copy(map.Pixels, screen.Pixels, screen.Pixels.Length);
                var center = Project(map, new Vector2(position.x, position.z));
                if (dead)
                {
                    FillCircle(screen.Pixels, center, DeadRadius + 2, _dotEdge);
                    FillCircle(screen.Pixels, center, DeadRadius, _deadColor);
                }
                else
                {
                    // 살아 있는 팀원은 퍼지는 고리로 눈에 띄게 한다.
                    var pulse = (now % PulseSeconds) / PulseSeconds;
                    var ring = AliveRadius + Mathf.RoundToInt(pulse * 10f);
                    DrawRing(screen.Pixels, center, ring, _pulseColor);
                    FillCircle(screen.Pixels, center, AliveRadius + 2, _dotEdge);
                    FillCircle(screen.Pixels, center, AliveRadius, _aliveColor);
                }

                screen.Texture.SetPixels32(screen.Pixels);
                screen.Texture.Apply(false);
                screen.Renderer.sharedMaterial = screen.MapMaterial;
            }
        }

        // 지도는 위가 +Z, 오른쪽이 +X다(PDA와 같은 방향). 화면 픽셀은 위에서부터 센다.
        private static Vector2 Project(FloorMap map, Vector2 world)
        {
            var centerX = (MapLeft + MapRight) * 0.5f;
            var centerY = (MapTop + MapBottom) * 0.5f;
            return new Vector2(
                centerX + ((world.x - map.World.center.x) * map.Scale),
                centerY - ((world.y - map.World.center.y) * map.Scale)
            );
        }

        private static void FillRect(
            Color32[] pixels,
            int left,
            int top,
            int right,
            int bottom,
            Color32 color
        )
        {
            if (left > right)
            {
                (left, right) = (right, left);
            }

            if (top > bottom)
            {
                (top, bottom) = (bottom, top);
            }

            left = Mathf.Max(left, 0);
            top = Mathf.Max(top, 0);
            right = Mathf.Min(right, ScreenWidth - 1);
            bottom = Mathf.Min(bottom, ScreenHeight - 1);
            for (var y = top; y <= bottom; y++)
            {
                for (var x = left; x <= right; x++)
                {
                    pixels[(y * ScreenWidth) + x] = color;
                }
            }
        }

        private static void FillCircle(Color32[] pixels, Vector2 center, int radius, Color32 color)
        {
            PaintCircle(pixels, center, radius, -1, color);
        }

        private static void DrawRing(Color32[] pixels, Vector2 center, int radius, Color32 color)
        {
            PaintCircle(pixels, center, radius, radius - 2, color);
        }

        // inner보다 바깥, radius 안쪽만 칠한다. inner가 음수면 꽉 찬 원이다.
        private static void PaintCircle(
            Color32[] pixels,
            Vector2 center,
            int radius,
            int inner,
            Color32 color
        )
        {
            var cx = Mathf.RoundToInt(center.x);
            var cy = Mathf.RoundToInt(center.y);
            for (var y = -radius; y <= radius; y++)
            {
                for (var x = -radius; x <= radius; x++)
                {
                    var distance = (x * x) + (y * y);
                    var px = cx + x;
                    var py = cy + y;
                    if (
                        distance <= radius * radius
                        && (inner < 0 || distance > inner * inner)
                        && px >= 0
                        && px < ScreenWidth
                        && py >= 0
                        && py < ScreenHeight
                    )
                    {
                        pixels[(py * ScreenWidth) + px] = color;
                    }
                }
            }
        }

        // 5x7 점 글꼴. 층 표시(1F~9F)에 쓰는 글자만 둔다.
        private static readonly Dictionary<char, string[]> _glyphs = new()
        {
            ['F'] = new[] { "#####", "#    ", "#    ", "#### ", "#    ", "#    ", "#    " },
            ['1'] = new[] { "  #  ", " ##  ", "  #  ", "  #  ", "  #  ", "  #  ", " ### " },
            ['2'] = new[] { " ### ", "#   #", "    #", "   # ", "  #  ", " #   ", "#####" },
            ['3'] = new[] { "#####", "   # ", "  #  ", "   # ", "    #", "#   #", " ### " },
            ['4'] = new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " },
            ['5'] = new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " },
            ['6'] = new[] { "  ## ", " #   ", "#    ", "#### ", "#   #", "#   #", " ### " },
            ['7'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " },
            ['8'] = new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " },
            ['9'] = new[] { " ### ", "#   #", "#   #", " ####", "    #", "   # ", " ##  " },
        };

        private static void DrawText(
            Color32[] pixels,
            string text,
            int left,
            int top,
            int scale,
            Color32 color
        )
        {
            var x = left;
            foreach (var character in text)
            {
                if (_glyphs.TryGetValue(character, out var rows))
                {
                    for (var row = 0; row < rows.Length; row++)
                    {
                        for (var column = 0; column < rows[row].Length; column++)
                        {
                            if (rows[row][column] == '#')
                            {
                                FillRect(
                                    pixels,
                                    x + (column * scale),
                                    top + (row * scale),
                                    x + (column * scale) + scale - 1,
                                    top + (row * scale) + scale - 1,
                                    color
                                );
                            }
                        }
                    }
                }

                x += 6 * scale;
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
            material.name = $"SecurityMap_{label} (Runtime)";
            SetTextureIfSupported(material, "_BaseMap", texture);
            SetTextureIfSupported(material, "_MainTex", texture);
            SetTextureIfSupported(material, "_EmissionMap", texture);

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
            }

            // 어두운 방에서도 지도가 읽히게 화면 자체가 빛난다.
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white);
            }

            return material;
        }

        // 화면 판 UV는 위아래·좌우가 모두 뒤집혀 있다(플레이 화면에서 180도 돌아가 보였다).
        // 좌우를 뒤집어 붙이면 픽셀 0행이 화면 맨 위, 0열이 왼쪽이 된다.
        private static void SetTextureIfSupported(
            Material material,
            string property,
            Texture texture
        )
        {
            if (material.HasProperty(property))
            {
                material.SetTexture(property, texture);
                material.SetTextureScale(property, new Vector2(-1f, 1f));
                material.SetTextureOffset(property, new Vector2(1f, 0f));
            }
        }

        private void CleanupScreens()
        {
            foreach (var screen in _screens)
            {
                if (screen.Renderer != null)
                {
                    screen.Renderer.sharedMaterial = screen.OriginalMaterial;
                }

                Destroy(screen.Texture);
                Destroy(screen.MapMaterial);
                Destroy(screen.NoiseMaterial);
            }

            if (_noise != null)
            {
                Destroy(_noise);
                _noise = null;
            }

            _screens.Clear();
            _players.Clear();
            _floors.Clear();
            _drawnRevision = -1;
        }
    }
}
