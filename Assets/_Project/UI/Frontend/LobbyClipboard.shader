Shader "PHONEBOOTH/UI/LobbyClipboard"
{
    Properties
    {
        [PerRendererData] _MainTex ("Approved clipboard artwork", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SurroundingLight ("Surrounding light", Range(0,1)) = 0.42
        _ClipboardPart ("Clipboard: full, paper, roster", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };
            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _SurroundingLight;
            float _ClipboardPart;
            float region(float2 p, float4 bounds)
            {
                float2 inside = smoothstep(bounds.xy, bounds.xy + .001, p)
                    * (1.0 - smoothstep(bounds.zw - .001, bounds.zw, p));
                return inside.x * inside.y;
            }
            v2f vert(appdata v)
            {
                v2f o; o.world = v.vertex; o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.color = v.color * _Color; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1.0 - i.uv.y);
                fixed4 c = tex2D(_MainTex, i.uv);
                float header = region(p, float4(.638, .165, .887, .225));
                if (header > 0.0)
                    c = lerp(c, tex2D(_MainTex, float2(i.uv.x, 1.0 - (.596 + p.y - .165))), header);
                // The concept's static controls are covered with its own metal texture.
                // Native uGUI rows supply the real participant count and voice controls.
                float oldIcons = 0.0;
                float oldSliders = 0.0;
                [unroll] for (int seat = 0; seat < 3; seat++)
                {
                    oldIcons = max(oldIcons, region(p, float4(.644, .296 + seat * .1085, .665, .329 + seat * .1085)));
                    oldSliders = max(oldSliders, region(p, float4(.680, .317 + seat * .1085, .812, .335 + seat * .1085)));
                }
                if (oldIcons > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(.040, .018)), oldIcons);
                if (oldSliders > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(0, .028)), oldSliders);
                float oldDividers = max(region(p, float4(.639, .257, .883, .264)), region(p, float4(.639, .354, .883, .361)));
                oldDividers = max(oldDividers, region(p, float4(.639, .464, .883, .471)));
                oldDividers = max(oldDividers, region(p, float4(.639, .574, .883, .581)));
                if (oldDividers > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(0, .012)), oldDividers);
                // The minimalist actions use text; remove the painted-in plate and footer rules.
                float oldButton = region(p, float4(.635, .684, .889, .816));
                if (oldButton > 0.0)
                    c = lerp(c, tex2D(_MainTex, float2(i.uv.x, 1.0 - (.595 + (p.y - .684) * .5))), oldButton);
                float footerRules = max(region(p, float4(.639, .828, .888, .837)), region(p, float4(.639, .884, .888, .895)));
                if (footerRules > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(0, .014)), footerRules);
                float bullets = 0.0;
                [unroll] for (int row = 0; row < 4; row++)
                    bullets = max(bullets, region(p, float4(.123, .269 + row * .1, .141, .313 + row * .1)));
                if (bullets > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(.02, 0)), bullets);
                float rules = max(region(p, float4(.121, .345, .579, .360)), region(p, float4(.121, .445, .579, .460)));
                rules = max(rules, region(p, float4(.121, .545, .579, .560)));
                rules = max(rules, region(p, float4(.121, .642, .579, .658)));
                if (rules > 0.0) c = lerp(c, tex2D(_MainTex, i.uv + float2(0, .018)), rules);
                float edgeLight = max(1.0 - smoothstep(.010, .064, p.x), smoothstep(.917, .995, p.x));
                float overhead = (1.0 - smoothstep(.045, .080, p.y))
                    * smoothstep(.450, .480, p.x) * (1.0 - smoothstep(.610, .650, p.x));
                c.rgb *= lerp(1.0, _SurroundingLight, max(edgeLight, overhead));
                if (_ClipboardPart > .5 && _ClipboardPart < 1.5)
                {
                    float backing = region(p, float4(.047, .066, .626, .989));
                    float leftEdge = lerp(.300, .264, saturate((p.y - .021) / .018));
                    float rightEdge = lerp(.374, .403, saturate((p.y - .021) / .018));
                    leftEdge = lerp(leftEdge, .255, saturate((p.y - .039) / .017));
                    rightEdge = lerp(rightEdge, .414, saturate((p.y - .039) / .017));
                    leftEdge = lerp(leftEdge, .211, saturate((p.y - .078) / .022));
                    rightEdge = lerp(rightEdge, .457, saturate((p.y - .078) / .022));
                    float clip = region(p, float4(leftEdge, -.01, rightEdge, .140));
                    float perforatedEdge = region(p, float4(.035, .170, .090, .952));
                    c.a *= max(backing, max(clip, perforatedEdge));
                }
                if (_ClipboardPart > 1.5) c.a *= region(p, float4(.615, .066, .918, .975));
                c *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
