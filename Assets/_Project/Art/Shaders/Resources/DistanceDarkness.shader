// DistanceDarkness.cs가 쓰는 전체 화면 효과. 깊이로 화면 각 점의 월드 위치를 되살려 카메라에서 반경 밖이면 어둡게 덮는다.
// 이미 밝은 화소(전등 아래·발광 물체)와 켜진 손전등 원뿔 안에서 불빛을 향한 면은 덮지 않는다. 면 방향은 이웃 픽셀 위치 차이로 구해서 노멀 텍스처가 필요 없다.
// 빌드에 포함되도록 Resources에 둔다.
Shader "Hidden/FactoryEscape/DistanceDarkness"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "DistanceDarkness"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // DistanceDarkness.cs의 MaxBeams와 같아야 한다.
            #define MAX_BEAMS 8

            float _DarknessRadius;
            float _DarknessFadeWidth;
            float _Darkness;
            float _LitThreshold;
            float _LitSoftness;
            int _BeamCount;
            float4 _BeamPositions[MAX_BEAMS]; // xyz 위치, w 사거리
            float4 _BeamDirections[MAX_BEAMS]; // xyz 방향, w 바깥 반각의 cos

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float depth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                bool background = depth <= 0.0001;
            #else
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                bool background = depth >= 0.9999;
            #endif
                if (background)
                {
                    color.rgb *= 1 - _Darkness;
                    return color;
                }

                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float dist = distance(world, _WorldSpaceCameraPos);
                float dark = smoothstep(_DarknessRadius, _DarknessRadius + _DarknessFadeWidth, dist) * _Darkness;
                // 전등 아래·발광 물체처럼 이미 밝은 곳은 그대로 둔다. 어둑한 환경광만 받은 곳이 덮인다.
                dark *= 1 - smoothstep(_LitThreshold, _LitThreshold + _LitSoftness, Luminance(color.rgb));
                if (dark <= 0)
                {
                    return color;
                }

                // 카메라 쪽을 향하도록 맞춘 면 방향.
                float3 normal = normalize(cross(ddx(world), ddy(world)));
                normal *= sign(dot(normal, _WorldSpaceCameraPos - world));

                float lit = 0;
                for (int i = 0; i < _BeamCount; i++)
                {
                    float3 fromBeam = world - _BeamPositions[i].xyz;
                    float beamDist = length(fromBeam);
                    float3 toward = fromBeam / max(beamDist, 0.0001);
                    float cosOuter = _BeamDirections[i].w;
                    float cone = smoothstep(cosOuter, lerp(cosOuter, 1, 0.2), dot(toward, _BeamDirections[i].xyz));
                    float range = _BeamPositions[i].w;
                    float reach = 1 - smoothstep(range * 0.9, range, beamDist);
                    // 멀리 비스듬히 비친 바닥도 밝혀지도록 조금만 향해도 다 연다.
                    float facing = saturate(dot(normal, -toward) * 10);
                    lit = max(lit, cone * reach * facing);
                }

                color.rgb *= 1 - dark * (1 - lit);
                return color;
            }
            ENDHLSL
        }
    }
}
