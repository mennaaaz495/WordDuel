Shader "Word Duel/Rune Veil" {
 Properties { [HDR]_Color("Rune light",Color)=(1,.65,.25,1) }
 SubShader {
  Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha One
   ZWrite Off
   Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; };
   struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;
   CBUFFER_END
   Vary vert(Input v){
    Vary o; float angle=v.uv.x*6.283185;
    v.pos.xz*=1+.05*v.uv.y*sin(3*angle+_Time.y+3*v.uv.y);
    o.pos=TransformObjectToHClip(v.pos.xyz);o.uv=v.uv;return o;
   }
   half4 frag(Vary i):SV_Target {
    float a=i.uv.x*6.283185, h=i.uv.y, t=_Time.y;
    float streak=pow(.5+.5*cos(7*a+.42*sin(3*h+t*.8)+t*.30),16);
    float filament=pow(.5+.5*cos(13*a-.55*h+t*.19),38);
    float cap=.71+.20*sin(3*a+t*.38)+.09*cos(9*a-t*.24);
    float fade=1-smoothstep(.08,cap,h);
    float intensity=(.115+.65*streak+.38*filament)*fade + .30*exp(-h*15);
    return half4(_Color.rgb,intensity);
   }
   ENDHLSL
  }
 }
}
