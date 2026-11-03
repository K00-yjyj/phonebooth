Shader "PHONEBOOTH/UI/SignalNoise"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture", 2D) = "white" {}
        _Glitch ("Signal break", Float) = 0
        _SignalTime ("Signal time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            float _Glitch, _SignalTime;
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            v2f vert(appdata i)
            {
                v2f o; o.vertex=UnityObjectToClipPos(i.vertex); o.uv=i.uv; o.color=i.color; return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float frame=floor(_SignalTime*42);
                float2 pixel=floor(i.uv*_ScreenParams.xy*.65);
                float grain=hash(pixel+float2(frame*117,frame*31));
                float row=hash(float2(floor(i.uv.y*47),frame));
                float roll=frac(i.uv.y+_SignalTime*1.7);
                float band=1-smoothstep(.008,.045,abs(roll-.5));
                float dropout=step(.89,row);
                float value=lerp(grain*.18,.006,dropout);
                value+=band*grain*.10;
                float alpha=_Glitch*(.2+grain*.23+dropout*.5+band*.3);
                return fixed4(value,value,value,saturate(alpha))*i.color;
            }
            ENDCG
        }
    }
}
