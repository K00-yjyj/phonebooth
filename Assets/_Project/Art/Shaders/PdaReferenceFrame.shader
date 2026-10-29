Shader "FactoryEscape/UI/PdaReferenceFrame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Frame", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // Keep the reference artwork intact and reveal the live screen beneath its glass.
                float2 p = float2(i.uv.x, 1-i.uv.y) * float2(1024,1536);
                if (p.x > 85 && p.x < 941 && p.y > 121 && p.y < 1403) discard;
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float edge = min(min(p.x-26,997-p.x),min(p.y-15,1518-p.y));
                edge = min(edge,min(p.x+p.y-104,1024-p.x+p.y-104)*.7071);
                edge = min(edge,min(p.x+1536-p.y-104,1024-p.x+1536-p.y-104)*.7071);
                c.a *= saturate(edge);
                return c;
            }
            ENDCG
        }
    }
}
