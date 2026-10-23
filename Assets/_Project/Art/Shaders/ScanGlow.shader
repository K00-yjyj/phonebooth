// 스캔에 걸린 장치를 은은하게 감싸는 빛. 모델을 법선 방향으로 살짝 부풀린 껍질에 더해 그린다.
//   - 모서리: 메시 경계 상자(_BoundsMin/_BoundsMax, 스크립트가 넣음)의 모서리에 가까울수록 진하다. 상자 모양 장치의 테두리가 산다.
//   - 가장자리: 비스듬히 보이는 면일수록 진하다(프레넬). 둥근 부품의 윤곽이 산다.
// 더하기로만 그려 주변을 밝히지 않고, 조명을 받지 않아 어두운 곳에서도 같은 밝기다.
Shader "FactoryEscape/ScanGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.45, 0.3, 1)
        _Width ("Width (m)", Float) = 0.005
        _EdgeWidth ("Edge Width (m)", Float) = 0.06
        _EdgeStrength ("Edge Strength", Float) = 1
        _RimPower ("Rim Power", Float) = 3
        _RimStrength ("Rim Strength", Float) = 0.5
        _Base ("Face Glow", Float) = 0.06
        _BoundsMin ("Bounds Min", Vector) = (0, 0, 0, 0)
        _BoundsMax ("Bounds Max", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ScanGlow"
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _EdgeWidth;
                float _EdgeStrength;
                float _RimPower;
                float _RimStrength;
                float _Base;
                float4 _BoundsMin;
                float4 _BoundsMax;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * _Width;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normalWS;
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 축마다 가까운 경계면까지 거리(미터). 모서리 위에서는 두 축이 동시에 0에 가깝다.
                float3 scale = float3(
                    length(UNITY_MATRIX_M._m00_m10_m20),
                    length(UNITY_MATRIX_M._m01_m11_m21),
                    length(UNITY_MATRIX_M._m02_m12_m22));
                float3 p = input.positionOS;
                float3 d = min(p - _BoundsMin.xyz, _BoundsMax.xyz - p) * scale;
                float middle = max(min(d.x, d.y), min(max(d.x, d.y), d.z));
                float edge = pow(saturate(1.0 - middle / _EdgeWidth), 2.0);

                float facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                float rim = pow(1.0 - facing, _RimPower);
                return _Color * (edge * _EdgeStrength + rim * _RimStrength + _Base);
            }
            ENDHLSL
        }
    }
}
