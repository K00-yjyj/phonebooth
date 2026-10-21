using System;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.Exploration
{
    // 낡은 공장의 오래된 레이더 화면처럼 내 앞쪽 바닥·벽을 타고 퍼지는 스캔 파동. 지금은 연출만 한다.
    // 파동은 내 눈을 중심으로 커지는 구(球)다.
    //   - 표면(셰이더 Art/Shaders/Resources/ScanPulse.shader): 구가 벽·물건 같은 세로면과 만나는 앞선을 동그란 점선으로 찍고,
    //     바닥에는 지나간 자리에 얇은 선(Art/Textures/ScanPattern.png)을 옅게 남긴다.
    //   - 떠 있는 점(파티클): 바닥 무늬를 그대로 들어 올린 것처럼 바닥 위 약 8 cm에 얇은 점 한 장을 띄워 바닥과 나란히 미끄러지게 한다.
    //     일부 점은 그 위로 듬성듬성 옅게 흩어지고, 뒤로 처지며 천천히 떠올라 사라진다.
    //     옆으로는 표면 점과 같은 간격 격자에 살짝 흩뜨려 놓고, 점마다 앞선보다 조금씩 느려서 앞쪽은 빽빽하고 뒤로 처질수록 듬성듬성 옅어진다.
    // 표면은 화면에 보이는 곳(깊이)에만, 떠 있는 점은 눈에서 막힘이 없는 곳에만 생겨 벽 너머로는 보이지 않는다.
    // 주변을 밝히지 않는다(색은 1 이하, 표면은 덮어 그림). 괴물 소음은 내지 않는다.
    // 지도·미션이 생기면 Tab 입력에서 Fire를 부르고, 발견 판정은 Started와 Radius로 같은 파동을 따라간다.
    // 렌더러 설정 파일을 건드리지 않도록 실행 시 만들어 스캔 중인 게임 카메라에만 패스를 끼워 넣는다.
    public sealed class ScanPulse : MonoBehaviour
    {
        // 초당 퍼지는 거리와 최대 반지름. 4초 동안 40 m까지 천천히 훑는다.
        public const float Speed = 10f;
        public const float MaxRadius = 40f;

        // 앞쪽 부채꼴의 반각.
        public const float HalfAngle = 60f;

        // 앞선이 한 픽셀에 덮을 수 있는 최대 거리(선은 화면 기준 1~2픽셀)와 잔상이 남는 길이.
        private const float EdgeWidth = 0.15f;
        private const float TrailLength = 5f;

        // 무늬 한 장이 덮는 거리. 얇은 선 간격이 약 0.4 m가 된다.
        private const float PatternScale = 24f;

        // 앞선이 일렁이는 폭. 점이 선에서 떨어져 보이지 않게 작게 둔다.
        private const float Wobble = 0.25f;

        // 표면 앞선 점선의 칸 크기와 두께(앞선 뒤로 점이 남는 거리).
        private const float DotSpacing = 0.09f;
        private const float DotFalloff = 0.12f;

        // 떠 있는 점: 초당 개수, 바로 앞에서는 뿌리지 않는 거리, 바닥을 찾는 깊이.
        private const float ParticlesPerSecond = 5000f;
        private const float ParticleNearDistance = 2f;
        private const float FloorSearchDistance = 4f;

        // 떠 있는 점 한 장의 높이(바닥 위)와 두께.
        private const float HoverHeight = 0.08f;
        private const float HoverThickness = 0.02f;

        // 한 장 위로 흩어지는 최대 높이와 분포(지수가 클수록 아래에 몰린다), 떠오르는 속도.
        private const float RiseMaxHeight = 0.9f;
        private const float RiseFalloff = 3f;
        private const float RiseMinSpeed = 0.05f;
        private const float RiseMaxSpeed = 0.35f;

        // 앞선보다 가장 많이 느린 점의 속도 손실 비율과 그 분포. 지수가 클수록 앞선 가까이에 몰린다.
        private const float HoverMaxLag = 0.4f;
        private const float HoverLagFalloff = 2.5f;

        private const float ParticleMinLifetime = 0.5f;
        private const float ParticleMaxLifetime = 0.8f;
        private const float ParticleMaxAlpha = 0.8f;

        // 임시: 지도(PDA) 입력이 생기기 전까지 Tab으로 직접 쏴 본다. PDA 열기에 Fire를 연결하면 지운다.
        private const KeyCode TestFireKey = KeyCode.Tab;

        // 끝까지 퍼진 뒤 이 시간 동안 사라진다.
        private const float FadeSeconds = 0.4f;

        // 녹슨 쇠·마른 피 같은 어둡고 탁한 빨강. 형광처럼 튀지 않게 채도와 밝기를 둘 다 낮췄다.
        private static readonly Color _color = new Color(0.48f, 0.13f, 0.11f, 1f);

        private static readonly int _originId = Shader.PropertyToID("_ScanOrigin");
        private static readonly int _forwardId = Shader.PropertyToID("_ScanForward");
        private static readonly int _colorId = Shader.PropertyToID("_ScanColor");
        private static readonly int _radiusId = Shader.PropertyToID("_ScanRadius");
        private static readonly int _fadeId = Shader.PropertyToID("_ScanFade");
        private static readonly int _cosHalfAngleId = Shader.PropertyToID("_CosHalfAngle");
        private static readonly int _edgeWidthId = Shader.PropertyToID("_EdgeWidth");
        private static readonly int _trailLengthId = Shader.PropertyToID("_TrailLength");
        private static readonly int _patternScaleId = Shader.PropertyToID("_PatternScale");
        private static readonly int _wobbleId = Shader.PropertyToID("_Wobble");
        private static readonly int _dotSpacingId = Shader.PropertyToID("_DotSpacing");
        private static readonly int _dotFalloffId = Shader.PropertyToID("_DotFalloff");

        private static ScanPulse _instance;

        private Material _material;
        private Material _particleMaterial;
        private ParticleSystem _particles;
        private float _particleDebt;
        private ScanPass _pass;
        private Vector3 _origin;
        private Vector3 _forward;
        private float _startTime = float.NegativeInfinity;

        // 스캔이 시작될 때 시작점·방향(정규화)을 알린다. 발견 판정이 붙을 자리다.
        public static event Action<Vector3, Vector3> Started;

        public static bool IsActive =>
            _instance != null && Time.time - _instance._startTime < MaxRadius / Speed + FadeSeconds;

        // 지금 파동이 닿은 거리. 스캔 중이 아니면 0이다.
        public static float Radius =>
            IsActive ? Mathf.Min((Time.time - _instance._startTime) * Speed, MaxRadius) : 0f;

        public static void Fire(Vector3 origin, Vector3 forward)
        {
            if (_instance == null)
            {
                return;
            }

            _instance._origin = origin;
            _instance._forward = forward.normalized;
            _instance._startTime = Time.time;
            Started?.Invoke(origin, _instance._forward);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var root = new GameObject("ScanPulse");
            DontDestroyOnLoad(root);
            root.AddComponent<ScanPulse>();
        }

        private void Awake()
        {
            _instance = this;
            // 재질 에셋이 텍스처를 물고 있어야 빌드에 텍스처가 들어간다.
            _material = new Material(Resources.Load<Material>("ScanPulseSurface"));
            _particleMaterial = new Material(Resources.Load<Material>("ScanPulseParticle"));
            _particles = CreateParticles(_particleMaterial);
            _pass = new ScanPass(_material)
            {
                // 후처리 뒤는 최종 화면에 바로 쓰는 경우가 있어 그 전에 그린다. 색이 1보다 어두워 블룸에 걸리지 않는다.
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            };
            RenderPipelineManager.beginCameraRendering += EnqueuePass;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= EnqueuePass;
            CoreUtils.Destroy(_material);
            CoreUtils.Destroy(_particleMaterial);
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(TestFireKey) && !FirstPersonPlayerController.InputBlocked)
            {
                FireFromLocalCamera();
            }

            float radius = Radius;
            if (!IsActive || radius >= MaxRadius || radius < ParticleNearDistance)
            {
                _particleDebt = 0f;
                return;
            }

            _particleDebt += ParticlesPerSecond * Time.deltaTime;
            for (; _particleDebt >= 1f; _particleDebt -= 1f)
            {
                EmitHover(radius);
            }
        }

        // 수평 부채꼴 안에서 방향을 하나 골라, 그 방향 바닥에서 구가 바닥과 만나는 자리(표면 앞선)에 점을 띄운다.
        // 앞선은 눈에서 직선 거리가 radius인 곳이라 바닥에서는 수평으로 √(radius² - 눈높이²)만큼 떨어져 있다.
        // 앞선까지 막힘이 있으면 뿌리지 않는다.
        private void EmitHover(float radius)
        {
            // 앞선을 따라 DotSpacing 간격 칸 중 하나를 골라 칸 안에서 살짝 흩뜨린다(표면 점과 같은 정돈된 간격).
            var flat = new Vector3(_forward.x, 0f, _forward.z).normalized;
            float cells = radius * HalfAngle * Mathf.Deg2Rad / DotSpacing;
            float cell =
                Mathf.Round(UnityEngine.Random.Range(-cells, cells))
                + UnityEngine.Random.Range(-0.2f, 0.2f);
            float yaw = cell * DotSpacing / radius * Mathf.Rad2Deg;
            var direction = Quaternion.Euler(0f, yaw, 0f) * flat;
            if (!TryFindFloor(_origin + direction * radius, out var floor))
            {
                return;
            }

            float eyeHeight = _origin.y - floor.point.y;
            float reach = Mathf.Sqrt(Mathf.Max(radius * radius - eyeHeight * eyeHeight, 0f));
            if (
                reach < ParticleNearDistance
                || Physics.Raycast(
                    _origin,
                    direction,
                    reach,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                || !TryFindFloor(_origin + direction * reach, out floor)
            )
            {
                return;
            }

            // 바닥에서 앞선이 움직이는 속도는 반지름 속도보다 조금 빠르다(구가 비스듬히 바닥을 지나므로).
            float frontSpeed = Speed * radius / reach;
            float lag = HoverMaxLag * Mathf.Pow(UnityEngine.Random.value, HoverLagFalloff);
            var color = _color;
            float rise = Mathf.Pow(UnityEngine.Random.value, RiseFalloff);
            color.a =
                ParticleMaxAlpha
                * Mathf.Lerp(1f, 0.5f, lag / HoverMaxLag)
                * Mathf.Lerp(1f, 0.35f, rise);
            float height =
                HoverHeight
                + UnityEngine.Random.Range(-HoverThickness, HoverThickness)
                + rise * RiseMaxHeight;
            _particles.Emit(
                new ParticleSystem.EmitParams
                {
                    position = floor.point + Vector3.up * height,
                    velocity =
                        direction * frontSpeed * (1f - lag)
                        + Vector3.up * UnityEngine.Random.Range(RiseMinSpeed, RiseMaxSpeed),
                    startLifetime = UnityEngine.Random.Range(
                        ParticleMinLifetime,
                        ParticleMaxLifetime
                    ),
                    startSize = UnityEngine.Random.Range(0.04f, 0.05f),
                    startColor = color,
                },
                1
            );
        }

        private static bool TryFindFloor(Vector3 above, out RaycastHit floor)
        {
            return Physics.Raycast(
                above,
                Vector3.down,
                out floor,
                FloorSearchDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
        }

        private ParticleSystem CreateParticles(Material material)
        {
            var particles = new GameObject("ScanParticles").AddComponent<ParticleSystem>();
            particles.transform.SetParent(transform, false);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            // 생기자마자 가장 진하고 옅어지며 사라진다.
            var fade = new Gradient();
            fade.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = fade;

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            // 멀리서도 점이 사라지지 않게 화면 높이의 0.3%(1080p에서 약 3픽셀)보다 작게 그리지 않는다.
            renderer.minParticleSize = 0.003f;
            renderer.sharedMaterial = material;
            return particles;
        }

        private static void FireFromLocalCamera()
        {
            var network = NetworkManager.Singleton;
            var player = network != null ? network.LocalClient?.PlayerObject : null;
            var camera = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (camera != null && camera.isActiveAndEnabled)
            {
                Fire(camera.transform.position, camera.transform.forward);
            }
        }

        private void EnqueuePass(ScriptableRenderContext context, Camera camera)
        {
            if (!IsActive || camera.cameraType != CameraType.Game)
            {
                return;
            }

            float elapsed = Time.time - _startTime;
            float fadeStart = MaxRadius / Speed;
            float fade = elapsed <= fadeStart ? 1f : 1f - (elapsed - fadeStart) / FadeSeconds;

            _material.SetVector(_originId, _origin);
            _material.SetVector(_forwardId, _forward);
            _material.SetColor(_colorId, _color);
            _material.SetFloat(_radiusId, Radius);
            _material.SetFloat(_fadeId, Mathf.Clamp01(fade));
            _material.SetFloat(_cosHalfAngleId, Mathf.Cos(HalfAngle * Mathf.Deg2Rad));
            _material.SetFloat(_edgeWidthId, EdgeWidth);
            _material.SetFloat(_trailLengthId, TrailLength);
            _material.SetFloat(_patternScaleId, PatternScale);
            _material.SetFloat(_wobbleId, Wobble);
            _material.SetFloat(_dotSpacingId, DotSpacing);
            _material.SetFloat(_dotFalloffId, DotFalloff);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        private sealed class ScanPass : ScriptableRenderPass
        {
            private readonly Material _material;

            public ScanPass(Material material)
            {
                _material = material;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(
                RenderGraph renderGraph,
                ContextContainer frameData
            )
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                {
                    return;
                }

                var source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "ScanPulseColor";
                description.clearBuffer = false;
                var destination = renderGraph.CreateTexture(description);
                renderGraph.AddBlitPass(
                    new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0),
                    "ScanPulse"
                );
                resources.cameraColor = destination;
            }
        }
    }
}
