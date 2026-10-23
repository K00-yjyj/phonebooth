// 스캔 앞선 위에 떠서 미끄러지는 작고 동그란 점. 텍스처 없이 사각형 안에 원을 수식으로 그린다.
// 더하기가 아니라 덮어 그려서 점이 겹쳐도 점 색보다 밝아지지 않는다.
// 깊이 검사를 하므로 벽 뒤 입자는 가려진다. 색과 투명도는 파티클의 정점 색으로 받는다.
Shader "Hidden/FactoryEscape/ScanParticle"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "ScanParticle"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 가운데가 진하고 가장자리가 살짝 부드러운 완전한 원.
                half shape = smoothstep(1, 0.6, length(input.uv * 2 - 1));
                return half4(input.color.rgb, shape * input.color.a);
            }
            ENDHLSL
        }
    }
}
