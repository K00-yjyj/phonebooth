Shader "PHONEBOOTH/Menu/ReferenceSign"
{
    Properties
    {
        _MainTex("User supplied sign", 2D) = "white" {}
        [HDR] _EmissionColor("Lamp power", Color) = (1,1,1,1)
        _SourceU("Source projection U", Vector) = (1,0,0,0)
        _SourceV("Source projection V", Vector) = (0,1,0,0)
        _SourceW("Source projection denominator", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Attributes { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            sampler2D _MainTex;
            float4 _EmissionColor, _SourceU, _SourceV, _SourceW;
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }
            fixed4 frag(Varyings input):SV_Target
            {
                float3 coordinate = float3(input.uv, 1);
                float2 source = float2(dot(_SourceU.xyz, coordinate), dot(_SourceV.xyz, coordinate))
                    / dot(_SourceW.xyz, coordinate);
                fixed4 color = tex2D(_MainTex, source);
                color.rgb *= _EmissionColor.rgb;
                // Blend only the blank paper margin into the existing weathered board.
                float2 margin = min(input.uv, 1 - input.uv);
                color.a *= smoothstep(0, .045, margin.x) * smoothstep(0, .035, margin.y);
                return color;
            }
            ENDCG
        }
    }
}
