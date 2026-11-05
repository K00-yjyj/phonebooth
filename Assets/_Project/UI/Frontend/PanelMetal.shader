Shader "PHONEBOOTH/UI/PanelMetal"
{
 Properties { [PerRendererData] _MainTex("Texture",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct a { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
   struct v { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
   fixed4 _Color;
   v vert(a i) { v o; o.vertex=UnityObjectToClipPos(i.vertex);o.uv=i.uv;o.color=i.color*_Color;return o; }
   float hash(float2 p) {return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   fixed4 frag(v i):SV_Target {
    float edge=min(min(i.uv.x,1-i.uv.x),min(i.uv.y,1-i.uv.y));
    float noise=hash(floor(i.uv*float2(970,510)));
    float brush=hash(float2(floor(i.uv.x*1000),0));
    float light=.87+.06*noise+.035*brush+.12*(1-i.uv.y);
    light+=.24*(1-smoothstep(.001,.004,edge));
    light-=.25*(1-smoothstep(.004,.014,edge));
    return fixed4(i.color.rgb*light,i.color.a);
   }
   ENDCG
  }
 }
}
