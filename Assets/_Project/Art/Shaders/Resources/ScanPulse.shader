// ScanPulse.cs가 쓰는 전체 화면 효과. 깊이로 화면 각 점의 월드 위치를 되살려 바닥·벽 표면 위에 그린다.
//   - 점: 표면에 고정된 작고 동그란 점 무늬. 앞선 자리는 빽빽하게 다 켜지고, 뒤로 갈수록 듬성듬성 작아지며 사라진다.
//     바닥·벽·천장 어디서나 같은 크기의 동그란 점이다. 공중의 점은 ScanPulse.cs가 같은 구 위에 파티클로 띄운다.
//   - 잔상: 앞선이 지나간 자리에 ScanPattern의 R(얇은 선)을 파동과 나란한 호 모양으로 옅게 남기고, 깜빡이며 꺼진다.
//   ScanPattern의 G(노이즈)로 앞선을 조금 일렁인다.
// 보이는 표면에만 그리므로 벽 너머는 칠해지지 않는다. 빌드에 포함되도록 Resources에 둔다.
Shader "Hidden/FactoryEscape/ScanPulse"
{
    Properties
    {
        _ScanPattern ("Scan Pattern (R: lines, G: noise)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "ScanPulse"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_ScanPattern);
            SAMPLER(sampler_ScanPattern);

            float4 _ScanOrigin;
            float4 _ScanForward;
            float4 _ScanColor;
            float _ScanRadius;
            float _ScanFade;
            float _CosHalfAngle;
            float _EdgeWidth;
            float _TrailLength;
            float _PatternScale;
            float _Wobble;
            float _DotSpacing;
            float _DotFalloff;

            float Hash(float2 cell, float salt)
            {
                return frac(sin(dot(cell, float2(12.9898, 78.233)) + salt) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float depth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (depth <= 0.0001)
                {
                    return color;
                }
            #else
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                if (depth >= 0.9999)
                {
                    return color;
                }
            #endif

                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 offset = world - _ScanOrigin.xyz;
                float dist = length(offset);

                // 앞쪽 부채꼴만 칠하고 가장자리는 부드럽게 흐린다.
                float facing = dot(offset / max(dist, 0.0001), _ScanForward.xyz);
                float cone = smoothstep(_CosHalfAngle - 0.15, _CosHalfAngle, facing);

                // 노이즈로 앞선 위치를 조금 흔들어 반듯한 원이 아니게 한다.
                float noise = SAMPLE_TEXTURE2D_LOD(_ScanPattern, sampler_ScanPattern, world.xz * 0.12, 0).g;
                float behind = _ScanRadius - (dist + (noise - 0.5) * _Wobble);

                // 파동 기준 좌표: 앞선을 따라 잰 길이(arc)와 거리. 각도는 정면 기준이라 경계(뒤쪽 180°)는 부채꼴 밖에 있다.
                float3 side = normalize(cross(float3(0, 1, 0), _ScanForward.xyz));
                float angle = atan2(dot(offset, side), dot(offset, _ScanForward.xyz));
                float arc = angle * dist;

                // 표면에 고정된 점 격자. 화면 미분으로 표면 방향을 구해 바닥·천장은 xz, 벽은 그 벽면 좌표에 격자를 깐다.
                // 그래서 어느 표면에서도 점이 늘어나지 않고 동그랗다. 칸마다 점 하나를 조금 흩뜨려 놓는다.
                float3 normal = abs(normalize(cross(ddy(world), ddx(world))));
                float2 surface = normal.y >= max(normal.x, normal.z) ? world.xz
                    : normal.x >= normal.z ? world.zy : world.xy;
                float2 grid = surface / _DotSpacing;
                float2 cell = floor(grid);
                float2 jitter = float2(Hash(cell, 1), Hash(cell, 2)) - 0.5;
                float dotDistance = length(frac(grid) - 0.5 - jitter * 0.4) * _DotSpacing;

                // 앞선에서 1, 뒤로 갈수록 줄어드는 밀도. 칸마다 정한 문턱보다 밀도가 크면 그 점이 켜진다.
                float density = behind >= 0 ? exp(-behind / _DotFalloff) : 0;
                float lit = step(Hash(cell, 3), density);

                // 앞선 쪽 점은 크고 진하게, 뒤쪽은 작고 옅게. 멀리서도 사라지지 않게 화면 기준 최소 1.6픽셀.
                float pixel = clamp(fwidth(dist), 0.0001, _EdgeWidth);
                float dotRadius = max(_DotSpacing * lerp(0.2, 0.42, density), pixel * 1.6);
                float aa = max(fwidth(dotDistance), 0.0001);
                float dots = lit
                    * (1 - smoothstep(dotRadius - aa, dotRadius + aa, dotDistance))
                    * lerp(0.4, 1, density) * lerp(0.7, 1, Hash(cell, 4));

                // 지나간 자리의 얇은 선 무늬도 앞선과 나란한 호가 되게 같은 좌표로 입힌다.
                float2 patternUv = float2(arc, dist) / _PatternScale;
                // 선이 아주 가늘어 멀리서 밉맵으로 흐려지므로 한 단계 덜 흐린 밉을 쓴다.
                float lines = SAMPLE_TEXTURE2D_BIAS(_ScanPattern, sampler_ScanPattern, patternUv, -1).r;

                // 지나간 자리는 형광 잔상처럼 빠르게 밝았다가 천천히 꺼지고, 선마다 조금씩 깜빡인다.
                float passed = behind > 0 ? saturate(1 - behind / _TrailLength) : 0;
                float flicker = 0.75 + 0.25 * sin(_Time.y * 37 + noise * 40);
                // 얇은 선 잔상은 바닥(위를 보는 면)에만 남긴다. 벽에서는 세로 줄이 되어 지저분하다.
                float ground = smoothstep(0.6, 0.85, normal.y);
                float trail = lines * passed * passed * flicker * ground;

                // 바로 앞 벽이 통째로 덮이지 않게 가까운 표면은 흐리게 시작한다.
                float near = saturate((dist - 1.5) / 4);
                // 바닥에서는 ScanPulse.cs가 띄우는 점 한 장이 앞선 역할을 하므로 표면 점은 벽·물건 같은 세로면에만 찍는다.
                float glow = saturate(dots * (1 - ground) + trail * 1.2) * cone * near * _ScanFade;

                // 더하지 않고 선 색으로 덮어 그려 어떤 경우에도 원래보다 넓게 밝아지지 않게 한다.
                return lerp(color, _ScanColor, glow);
            }
            ENDHLSL
        }
    }
}
