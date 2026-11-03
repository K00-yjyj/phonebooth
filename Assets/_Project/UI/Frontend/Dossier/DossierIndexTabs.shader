Shader "UI/DossierIndexTabs"
{
    Properties
    {
        [PerRendererData] _MainTex ("Binder", 2D) = "white" {}
        _PaperColor ("Unselected paper", Color) = (0.84, 0.82, 0.76, 1)
        _RedColor ("Selected red", Color) = (0.52, 0.14, 0.12, 1)
        _ActiveIndex ("Selected index", Float) = 0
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
            fixed4 _PaperColor, _RedColor;
            float _ActiveIndex;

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
                fixed4 color = tex2D(_MainTex, i.uv);
                float y = 1 - i.uv.y;
                [unroll]
                for (int tab = 0; tab < 4; tab++)
                {
                    float top = .170 + tab * .164;
                    float mask = step(.920, i.uv.x) * step(i.uv.x, .942)
                        * step(top, y) * step(y, top + .117);
                    float selected = 1 - step(.5, abs(_ActiveIndex - tab));
                    // Reuse one original paper tab so all four have the same worn outline.
                    fixed4 paper = tex2D(_MainTex, float2(i.uv.x, 1 - (y - top + .334)));
                    float lightness = dot(paper.rgb, float3(.299, .587, .114));
                    float grain = lightness / .55;
                    float face = smoothstep(.17, .28, lightness);
                    fixed3 tint = lerp(_PaperColor.rgb, _RedColor.rgb, selected);
                    fixed3 tabColor = lerp(paper.rgb, saturate(tint * grain), face);
                    color.rgb = lerp(color.rgb, tabColor, mask);
                }
                return color * i.color;
            }
            ENDCG
        }
    }
}
