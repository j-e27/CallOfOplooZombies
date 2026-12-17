Shader "Oploo/Spark"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Boost ("Boost", Float) = 1
        _Frames ("Frames", Float) = 1
        _Frame ("Frame", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            // Additive HDR sprites: muzzle star, sparks, fireball, tracer, ring and the nuke flash.
            // Vertex colour is the per-particle tint; _Boost pushes the result above the bloom threshold.
            Name "Spark"
            Blend One One
            Cull Off ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                float _Boost;
                float _Frames;
                float _Frame;
            CBUFFER_END
            struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            Output Vert(Input v)
            {
                Output o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.uv=float2((v.uv.x+_Frame)/max(1.0,_Frames),v.uv.y);
                o.color=v.color;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                half3 rgb=tex.rgb*_Tint.rgb*i.color.rgb;
                float a=tex.a*_Tint.a*i.color.a*_Boost;
                return half4(rgb*a,0);
            }
            ENDHLSL
        }
    }
}
