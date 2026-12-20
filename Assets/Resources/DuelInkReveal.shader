Shader "Word Duel/Ink Reveal"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Progress ("Ink progress", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Progress;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float front = _Progress * 1.25 - .125;
                float grain = sin(uv.y * 61 + sin(uv.x * 196)) * .016;
                float edge = saturate(1 - abs(uv.x - front + grain) * 13);
                float paper = pow(saturate(1 - abs(uv.y * 2 - 1)), 2);
                half4 color = input.color;
                color.a *= edge * edge * paper * sin(saturate(_Progress) * 3.14159);
                return color;
            }
            ENDHLSL
        }
    }
}

