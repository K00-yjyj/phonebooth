// 점프스케어 전용 스타일라이즈드 셰이딩. 텍스처에 그려진 얼굴을 그대로 두고 부드러운 반사광·그림자·가장자리 빛만 더한다.
// 빛 방향은 카메라 기준이라 어느 방향을 보다 죽어도 같은 쪽에서 비친다. 장면 조명·그림자는 받지 않는다.
// 머리카락 카드처럼 노멀이 뒤집힌 면은 카메라 쪽으로 돌려 계산해 검게 꺼지지 않게 한다.
Shader "FactoryEscape/JumpscareStylizedSkin"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _ShadowColor("Shadow Color", Color) = (0.62, 0.52, 0.6, 1)
        _LightDirView("Light Direction (View Space)", Vector) = (-0.45, 0.55, -0.7, 0)
        _ShadeSoftness("Shade Softness", Range(0.05, 1)) = 0.55
        _ShadeOffset("Shade Offset", Range(-1, 1)) = 0.1
        _RimColor("Rim Color", Color) = (0.55, 0.42, 0.5, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "StylizedForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowColor;
                float4 _LightDirView;
                half _ShadeSoftness;
                half _ShadeOffset;
                half4 _RimColor;
                half _RimPower;
                float _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                float3 normal = normalize(input.normalWS);
                float3 toCamera = normalize(GetWorldSpaceViewDir(input.positionWS));
                normal = dot(normal, toCamera) < 0 ? -normal : normal;
                // 뷰 공간 z는 카메라 뒤쪽이 +이므로 앞에서 비추는 빛은 z가 음수다.
                float3 light = normalize(mul((float3x3)UNITY_MATRIX_I_V, _LightDirView.xyz * float3(1, 1, -1)));
                float lambert = dot(normal, light) * 0.5 + 0.5;
                half shade = smoothstep(0.5 - _ShadeSoftness * 0.5 + _ShadeOffset, 0.5 + _ShadeSoftness * 0.5 + _ShadeOffset, lambert);
                half3 color = albedo.rgb * lerp(_ShadowColor.rgb, half3(1, 1, 1), shade);
                half rim = pow(1 - saturate(dot(normal, toCamera)), _RimPower);
                color += albedo.rgb * _RimColor.rgb * rim;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
