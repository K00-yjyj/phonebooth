Shader "FactoryEscape/BigEyesThroat"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.2
        _Metallic("Metallic", Range(0, 1)) = 0
        [HideInInspector] _ThroatInterior("Throat Interior", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "BigEyesFace"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex LitPassVertex
            #pragma fragment Fragment
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            float4x4 _WorldToHead;
            // xy is the opening center in head space, zw its horizontal and vertical radii.
            float4 _MouthOpening;
            float _MouthCutDepth;
            float _ThroatInterior;

            half3 ThroatColor(float angle, float depth)
            {
                float folds = sin(angle * 3 + depth * 16) * 0.5 + 0.5;
                float creases = sin(angle * 2 - depth * 27 + folds) * 0.5 + 0.5;
                float sideLight = 0.64 + 0.36 * cos(angle - 1.05);
                float falloff = exp2(-depth * 7.6) * (1 - smoothstep(.59, .95, depth));
                half3 wall = half3(.22, .055, .057)
                    * (0.44 + 0.34 * folds + 0.22 * creases) * sideLight;
                return wall * falloff;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                if (_ThroatInterior > 0.5)
                {
                    return half4(ThroatColor(input.uv.x * TWO_PI, input.uv.y), 1);
                }

                half4 color;
                LitPassFragment(input, color);
                if (_MouthOpening.z > 0)
                {
                    float3 local = mul(_WorldToHead, float4(input.positionWS, 1)).xyz;
                    float2 opening = (local.xy - _MouthOpening.xy) / _MouthOpening.zw;
                    float radius = length(opening);
                    if (local.z < _MouthCutDepth)
                    {
                        clip(radius - 1);
                    }

                    float depthMask = 1 - smoothstep(_MouthCutDepth - .014, _MouthCutDepth + .026, local.z);
                    float rimMask = 1 - smoothstep(1, 1.30, radius);
                    float angle = atan2(opening.y, opening.x);
                    color.rgb = lerp(color.rgb, ThroatColor(angle, 0), depthMask * rimMask);
                }

                return color;
            }
            ENDHLSL
        }
    }
}
