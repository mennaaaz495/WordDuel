Shader "Word Duel/Table Magic" {
Properties {
 _BaseMap("Paper",2D)="white"{}
 _Color("Color",Color)=(1,1,1,1)
 _Burn("Dissolve",Float)=0
 _Soft("Soft particle",Float)=0
 _Star("Star particle",Float)=0
}
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct Output {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
 CBUFFER_START(UnityPerMaterial)
 float4 _Color; float _Burn,_Soft,_Star;
 CBUFFER_END
 Output vert(Input v){
   Output o;o.pos=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;o.color=v.color;return o;
 }
 float noise(float2 p){return frac(sin(dot(p,float2(17.1,91.7)))*43758.5453);}
 half4 frag(Output i):SV_Target{
   if(_Soft>0){
     float2 q=(i.uv-.5)*2;
     half4 c=i.color*_Color;
     if(_Star>0){
       float sector=abs(frac(atan2(q.y,q.x)*.7957747+.25)-.5)*2;
       float boundary=lerp(.23,.85,sector);
       c.a*=1-smoothstep(boundary-.08,boundary,length(q));
     }else{
       c.a*=pow(saturate(1-dot(q,q)),2);
     }
     return c;
   }
   half4 paper=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_Color;
   float2 p=i.uv*9;
   float a=4,b=4;
   for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){
     float2 cell=floor(p)+float2(x,y);
     float d=length(cell+float2(noise(cell),noise(cell+6))-p);
     b=min(b,max(a,d));a=min(a,d);
   }
   float edge=b-a+noise(floor(p*13))*.08;
   clip(edge-_Burn*.58);
   paper.rgb+=_Color.rgb*3*step(edge,_Burn*.63)*saturate(_Burn*10);
   return paper;
 }
 ENDHLSL
 }
}
}
