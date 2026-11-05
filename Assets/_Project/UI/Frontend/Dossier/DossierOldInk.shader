Shader "UI/DossierOldInk"
{
    Properties
    {
        _MainTex ("Original ink", 2D) = "white" {}
        _UvRect ("Crop", Vector) = (0,0,1,1)
        _Filter ("Brightness contrast saturation", Vector) = (1.65,1.2,.6,0)
        _Mask ("Mask start end rectangular", Vector) = (.45,.74,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend DstColor Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            sampler2D _MainTex;
            float4 _UvRect, _Filter, _Mask;
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float4 sample=tex2D(_MainTex,i.uv);
                float3 rgb=sample.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=LinearToGammaSpace(rgb);
                #endif
                rgb=saturate((rgb*_Filter.x-.5)*_Filter.y+.5);
                rgb=lerp(dot(rgb,float3(.2126,.7152,.0722)),rgb,_Filter.z);
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=GammaToLinearSpace(rgb);
                #endif
                float2 local=(i.uv-_UvRect.xy)/_UvRect.zw;
                float mask=1-smoothstep(_Mask.x,_Mask.y,length((local-.5)*2)*.707107);
                if(_Mask.z>.5)
                {
                    float y=1-local.y;
                    mask=saturate(local.x/.14)*saturate((1-local.x)/.32)*saturate(y/.12)*saturate((1-y)/.35);
                }
                return float4(lerp(1,rgb,mask*sample.a*i.color.a),1);
            }
            ENDCG
        }
    }
}
