Shader "PHONEBOOTH/UI/BoothExposure"
{
 Properties {
  [PerRendererData] _MainTex("Original screenshot",2D)="black"{}
  _Glitch("Signal break",Float)=0
  _SignalTime("Signal time",Float)=0
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct a {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct v {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   sampler2D _MainTex;
   float _Glitch, _SignalTime;
   v vert(a i){v o;o.vertex=UnityObjectToClipPos(i.vertex);o.uv=i.uv;o.color=i.color;return o;}
   fixed4 frag(v i):SV_Target{
    float band=floor(i.uv.y*31);
    float shift=sin(band*47.2+floor(_SignalTime*32)*19.3)*_Glitch*.027;
    float tear=step(.7,sin(band*11.3+floor(_SignalTime*23)))*_Glitch*.035;
    float2 uv=i.uv+float2(shift+tear,sin(_SignalTime*83)*_Glitch*.002);
    fixed4 c=tex2D(_MainTex,uv);
    c.r=tex2D(_MainTex,uv+float2(_Glitch*.003,0)).r;
    c.b=tex2D(_MainTex,uv-float2(_Glitch*.002,0)).b;
    float cycle=fmod(_Time.y,14.0);
    float dip=cycle>13.6&&cycle<13.78?.72:1.0;
    c.rgb*=dip;
    c*=i.color;return c;
   }
   ENDCG
  }
 }
}
