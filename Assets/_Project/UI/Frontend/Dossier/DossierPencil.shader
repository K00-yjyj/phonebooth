Shader "UI/DossierPencil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Route mask", 2D) = "white" {}
        _Opacity ("Graphite pressure", Range(0, 1)) = 0.57
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Opacity;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Only the mask shape is used: the source's green never reaches the paper.
                float mask = tex2D(_MainTex, i.uv).a;
                float2 p = i.uv * _MainTex_TexelSize.zw;
                float grain = frac(sin(dot(floor(p), float2(12.9898, 78.233))) * 43758.5453);
                float stroke = sin((p.x - p.y) * 1.18 + sin(p.y * .13) * .65);
                float gaps = smoothstep(.35, .85, stroke);
                float pressure = (1 - gaps * .68) * lerp(.70, 1, grain);
                return fixed4(0, 0, 0, mask * pressure * _Opacity * i.color.a);
            }
            ENDCG
        }
    }
}
