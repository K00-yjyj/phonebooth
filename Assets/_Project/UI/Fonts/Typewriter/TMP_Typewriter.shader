// TextMeshPro SDF 글자에 낡은 타자기 질감을 입힌다. 폰트 파일은 그대로 두고 화면에서만 처리한다.
// 침식 노이즈는 아틀라스 좌표 기준이라 같은 글자는 늘 같은 모양으로 닳는다(타자기 활자처럼).
// 잉크 농도 얼룩만 화면 위치 기준으로 달라진다. 폴백 폰트 글자도 TMP가 이 재질을 복사해 같은 효과를 받는다.
// TMP 기본 셰이더 중 굵게(Bold)·외곽선만 같은 방식으로 지원한다. HUD 상호작용 안내가 코드에서 외곽선을 켠다.
Shader "FactoryEscape/TMP Typewriter"
{
    Properties
    {
        _FaceColor ("Face Color", Color) = (1, 1, 1, 1)
        _MainTex ("Font Atlas", 2D) = "white" {}

        _Bleed ("Ink Bleed", Range(-0.15, 0.15)) = 0.02
        _Roughness ("Edge Roughness", Range(0, 0.4)) = 0.14
        _GrainSize ("Grain Size (atlas px)", Range(0.5, 8)) = 2.2
        _Speckle ("Missing Ink Speckles", Range(0, 0.5)) = 0.12
        _InkVariation ("Ink Density Variation", Range(0, 0.8)) = 0.25
        _InkScale ("Ink Blotch Scale", Range(0.001, 0.2)) = 0.03

        _FaceDilate ("Face Dilate", Range(-1, 1)) = 0
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineWidth ("Outline Thickness", Range(0, 1)) = 0
        // TMP 패딩 계산(ShaderUtilities.UpdateShaderRatios)이 _FaceDilate와 함께 읽는다. 셰이더는 쓰지 않는다.
        _OutlineSoftness ("Outline Softness", Range(0, 1)) = 0

        // TMP가 폰트 에셋·재질에서 채우는 값. 패딩 계산과 굵게 표시에 쓴다.
        _GradientScale ("Gradient Scale", Float) = 5
        _TextureWidth ("Texture Width", Float) = 512
        _TextureHeight ("Texture Height", Float) = 512
        _ScaleRatioA ("Scale RatioA", Float) = 1
        _WeightNormal ("Weight Normal", Float) = 0
        _WeightBold ("Weight Bold", Float) = 0.5

        _CullMode ("Cull Mode", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _ClipRect ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        ZWrite Off
        Lighting Off
        Fog { Mode Off }
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ UNITY_UI_CLIP_RECT
            #pragma multi_compile __ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord0 : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 local : TEXCOORD1;
                float weight : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _FaceColor;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _FaceDilate;
            float _WeightNormal;
            float _WeightBold;
            float _ScaleRatioA;
            float _Bleed;
            float _Roughness;
            float _GrainSize;
            float _Speckle;
            float _InkVariation;
            float _InkScale;
            float4 _ClipRect;

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Grain(float2 p)
            {
                return ValueNoise(p) * 0.6 + ValueNoise(p * 2.7 + 17.0) * 0.4;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.texcoord0.xy;
                o.local = v.vertex;

                // TMP와 같은 규칙: texcoord0.w가 음수면 굵게.
                float bold = step(v.texcoord0.w, 0);
                o.weight = (lerp(_WeightNormal, _WeightBold, bold) / 4.0 + _FaceDilate) * _ScaleRatioA * 0.5;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float distance = tex2D(_MainTex, i.uv).a;

                float2 atlasPixel = i.uv * _MainTex_TexelSize.zw / _GrainSize;
                float grain = Grain(atlasPixel);
                float holes = smoothstep(1.0 - _Speckle, 1.0, Grain(atlasPixel * 0.55 + 91.0));

                // 화면에 작게 찍힌 글자는 마모를 빼고 살짝 굵혀 획이 끊기지 않게 한다.
                // pixel은 화면 1 px당 거리값 변화(TMP 아틀라스는 그라디언트 = 패딩 + 1).
                // 글자 크기 약 56 px(0.075) 이상은 마모 그대로, 약 40 px(0.1) 이하(메뉴 버튼·HUD)는 마모 없음.
                float pixel = max(fwidth(distance), 1e-4);
                float detail = 1.0 - smoothstep(0.075, 0.1, pixel);

                // 가장자리는 노이즈만큼 들쭉날쭉하게, 구멍 자리는 획 안쪽까지 깎는다.
                float wear = _Bleed + (grain - 0.5) * _Roughness - holes * 0.6;
                float worn = distance + i.weight + wear * detail + (1.0 - detail) * 0.04;
                float width = pixel * 0.75;

                // 외곽선은 TMP처럼 가장자리를 가운데 두고 안팎으로 절반씩 걸친다.
                float outline = _OutlineWidth * _ScaleRatioA * 0.5;
                float faceAlpha = smoothstep(0.5 - width, 0.5 + width, worn - outline);
                float outerAlpha = smoothstep(0.5 - width, 0.5 + width, worn + outline);

                float ink = 1.0 - _InkVariation * ValueNoise(i.local.xy * _InkScale);
                fixed4 face = _FaceColor * i.color;
                face.a *= ink;
                fixed4 outer = _OutlineColor;
                outer.a *= i.color.a;
                fixed4 color = lerp(outer, face, faceAlpha);
                color.a *= outerAlpha;

                #if UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif
                #if UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
