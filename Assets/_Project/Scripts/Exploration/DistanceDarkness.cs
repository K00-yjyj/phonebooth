using System.Collections.Generic;
using FactoryEscape.Items;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.Exploration
{
    // 화면을 보는 카메라에서 반경 밖은 어둠으로 덮는다. 켜진 손전등 불빛 원뿔이 닿는 곳은 반경 밖이어도 그대로 보인다.
    // 다른 플레이어 손전등도 같이 계산한다. 불빛을 등진 면(벽 뒤에서 비추는 경우)은 덮인 채로 둔다.
    // 전등 아래처럼 이미 밝게 비친 곳과 발광 물체(전등, 아이템 외곽선)는 화면 밝기로 판단해 반경 밖이어도 보이게 둔다.
    // 렌더러 설정 파일을 건드리지 않도록 ScanPulse처럼 실행 시 게임 카메라에 패스를 끼워 넣는다.
    public sealed class DistanceDarkness : MonoBehaviour
    {
        // 셰이더 배열 크기와 같아야 한다. 플레이어 최대 4명보다 넉넉하게 둔다.
        private const int MaxBeams = 8;

        // 손전등 모델을 다시 찾는 간격(초). 접속·퇴장 때만 바뀐다.
        private const float BeamScanInterval = 1f;

        // 이 거리까지는 원래 밝기 그대로 보인다.
        [SerializeField, Min(0f)]
        private float _radius = 8f;

        // 반경 경계에서 완전히 어두워질 때까지의 거리.
        [SerializeField, Min(0.01f)]
        private float _fadeWidth = 4f;

        // 반경 밖을 덮는 정도. 1이면 완전한 암흑이다.
        [SerializeField, Range(0f, 1f)]
        private float _darkness = 1f;

        // 화면 밝기(후처리 전 선형 휘도)가 이 값부터 덮이지 않기 시작한다. 낮출수록 어두운 조명 주변까지 보인다.
        [SerializeField, Min(0f)]
        private float _litThreshold = 0.03f;

        // 밝기 기준에서 완전히 보이게 될 때까지의 폭. 넓을수록 조명 가장자리가 부드럽게 어둠으로 이어진다.
        [SerializeField, Min(0.001f)]
        private float _litSoftness = 0.15f;

        private static readonly int _litThresholdId = Shader.PropertyToID("_LitThreshold");
        private static readonly int _litSoftnessId = Shader.PropertyToID("_LitSoftness");
        private static readonly int _radiusId = Shader.PropertyToID("_DarknessRadius");
        private static readonly int _fadeWidthId = Shader.PropertyToID("_DarknessFadeWidth");
        private static readonly int _darknessId = Shader.PropertyToID("_Darkness");
        private static readonly int _beamCountId = Shader.PropertyToID("_BeamCount");
        private static readonly int _beamPositionsId = Shader.PropertyToID("_BeamPositions");
        private static readonly int _beamDirectionsId = Shader.PropertyToID("_BeamDirections");

        private readonly List<Light> _beams = new();
        private readonly Vector4[] _beamPositions = new Vector4[MaxBeams];
        private readonly Vector4[] _beamDirections = new Vector4[MaxBeams];
        private Material _material;
        private DarknessPass _pass;
        private float _nextBeamScan;

        private void Awake()
        {
            // Resources에 있어야 어디서도 참조하지 않는 셰이더가 빌드에 들어간다.
            _material = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("DistanceDarkness"));
            _pass = new DarknessPass(_material)
            {
                // 후처리 뒤는 최종 화면에 바로 쓰는 경우가 있어 그 전에 덮는다.
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            };
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += EnqueuePass;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= EnqueuePass;
        }

        private void OnDestroy()
        {
            CoreUtils.Destroy(_material);
        }

        private void Update()
        {
            if (Time.time < _nextBeamScan)
            {
                return;
            }

            _nextBeamScan = Time.time + BeamScanInterval;
            _beams.Clear();
            foreach (var model in FindObjectsByType<FlashlightModel>(FindObjectsSortMode.None))
            {
                var beam = model.GetComponentInChildren<Light>(true);
                if (beam != null)
                {
                    _beams.Add(beam);
                }
            }
        }

        // CCTV처럼 텍스처에 그리는 카메라와 PDA 같은 겹쳐 그리는 카메라는 덮지 않는다.
        private void EnqueuePass(ScriptableRenderContext context, Camera camera)
        {
            if (
                camera.cameraType != CameraType.Game
                || camera.targetTexture != null
                || !camera.TryGetComponent(out UniversalAdditionalCameraData data)
                || data.renderType != CameraRenderType.Base
            )
            {
                return;
            }

            int count = 0;
            foreach (var beam in _beams)
            {
                if (count == MaxBeams)
                {
                    break;
                }

                if (beam == null || !beam.isActiveAndEnabled || beam.intensity <= 0f)
                {
                    continue;
                }

                var light = beam.transform;
                _beamPositions[count] = new Vector4(
                    light.position.x,
                    light.position.y,
                    light.position.z,
                    beam.range
                );
                _beamDirections[count] = new Vector4(
                    light.forward.x,
                    light.forward.y,
                    light.forward.z,
                    Mathf.Cos(beam.spotAngle * 0.5f * Mathf.Deg2Rad)
                );
                count++;
            }

            _material.SetFloat(_radiusId, _radius);
            _material.SetFloat(_fadeWidthId, _fadeWidth);
            _material.SetFloat(_darknessId, _darkness);
            _material.SetFloat(_litThresholdId, _litThreshold);
            _material.SetFloat(_litSoftnessId, _litSoftness);
            _material.SetInt(_beamCountId, count);
            _material.SetVectorArray(_beamPositionsId, _beamPositions);
            _material.SetVectorArray(_beamDirectionsId, _beamDirections);
            data.scriptableRenderer.EnqueuePass(_pass);
        }

        private sealed class DarknessPass : ScriptableRenderPass
        {
            private readonly Material _material;

            public DarknessPass(Material material)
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
                description.name = "DistanceDarknessColor";
                description.clearBuffer = false;
                var destination = renderGraph.CreateTexture(description);
                renderGraph.AddBlitPass(
                    new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0),
                    "DistanceDarkness"
                );
                resources.cameraColor = destination;
            }
        }
    }
}
