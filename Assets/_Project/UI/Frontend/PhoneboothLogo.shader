Shader "PHONEBOOTH/UI/Logo"
{
    Properties
    {
        [PerRendererData] _MainTex ("Logo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glitch ("Signal break", Float) = 0
        _SignalTime ("Signal time", Float) = 0
        _Patina ("Aged paint", Range(0,1)) = 0
        _Relief ("Shallow relief", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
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
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float4 _ClipRect;
            float _Glitch;
            float _SignalTime;
            float _Patina;
            float _Relief;
            float logoCoverage(float2 uv)
            {
                fixed4 texel = tex2D(_MainTex, uv);
                return texel.a * smoothstep(.02, .12, max(texel.r, max(texel.g, texel.b)));
            }
            float grainHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float surfaceNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(grainHash(cell), grainHash(cell + float2(1, 0)), f.x),
                    lerp(grainHash(cell + float2(0, 1)), grainHash(cell + 1.0), f.x), f.y);
            }
            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float slice = floor(i.uv.y * 71.0);
                float jitter = sin(slice * 73.7 + floor(_SignalTime * 38.0) * 31.1);
                float2 uv = i.uv + float2(jitter * _Glitch, 0);
                fixed4 c = tex2D(_MainTex, uv);
                c.r = tex2D(_MainTex, uv + float2(_Glitch * .3, 0)).r;
                c.b = tex2D(_MainTex, uv - float2(_Glitch * .18, 0)).b;
                c.a *= smoothstep(0.02, 0.12, max(c.r, max(c.g, c.b)));
                float whitePaint = smoothstep(.2, .75, min(c.r, min(c.g, c.b)));
                float3 agedTint = lerp(float3(.80, .72, .65), float3(.82, .815, .785), whitePaint);
                float stain = surfaceNoise(uv * float2(80, 60));
                float grain = grainHash(floor(uv * float2(1680, 1120)));
                float pits = smoothstep(.975, .995, grainHash(floor(uv * float2(1150, 900))))
                    * smoothstep(.35, .75, stain);
                float wear = .018 * grain + .045 * stain + .22 * pits;
                c.rgb *= lerp(float3(1, 1, 1), agedTint * (1.0 - wear), _Patina);
                // Keep edge depth consistent between the 4K intact and source damaged logos.
                float2 surfaceTexel = _MainTex_TexelSize.xy * (_MainTex_TexelSize.z / 1672.0);
                float2 bevel = surfaceTexel * float2(-2.1, 2.1);
                float litEdge = saturate(c.a - logoCoverage(uv + bevel));
                float darkEdge = saturate(c.a - logoCoverage(uv - bevel));
                c.rgb *= 1.0 + _Relief * (.14 * litEdge - .26 * darkEdge);
                float2 cast = surfaceTexel * float2(-3.2, 3.2);
                float shadow = .30 * _Relief * (
                    .6 * logoCoverage(uv + cast) + .4 * logoCoverage(uv + cast * 1.35));
                float coverage = c.a + shadow * (1.0 - c.a);
                c.rgb *= c.a / max(coverage, .0001);
                c.a = coverage;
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
