Shader "Word Duel/Illuminated Foil" {
Properties {
 _BaseMap("Illustration",2D)="white"{}
 [HDR]_Glow("Enchantment",Color)=(2,1,.2,1)
 _Tint("Paper tint",Color)=(1,1,1,1)
 _Phase("Phase",Float)=0
}
SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"} Pass {
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; };
struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
CBUFFER_START(UnityPerMaterial)
float4 _Glow,_Tint; float _Phase;
CBUFFER_END
Vary vert(Input v){Vary o;o.pos=TransformObjectToHClip(v.pos.xyz);o.uv=v.uv;return o;}
half4 frag(Vary i):SV_Target {
 float2 uv=i.uv; float2 edge=min(uv,1-uv)*float2(1,1.45);
 float d=min(edge.x,edge.y); float t=_Time.y;
 float sweep=pow(saturate(1-abs(frac(.35*uv.x+.52*uv.y-.21*t+_Phase)-.5)*10),3);
 float rim=exp(-75*abs(d-.027));float filigree=exp(-180*abs(d-.057));
 float flicker=.85+.15*sin(t*2+_Phase*11);
 float3 paper=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
 return half4(paper*_Tint.rgb*(.91+.14*sweep)+_Glow.rgb*(rim*(.85+2*sweep)*flicker+.22*filigree+.13*sweep*paper),1);
}
ENDHLSL
} } }
