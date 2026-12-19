Shader "Oploo/Sign" {
    Properties {
        _MainTex ("Font", 2D) = "white" {}
        _Boost ("Luminance", Float) = 1.15
        _Cutoff ("Alpha Cutoff", Float) = 0.35
        _Outline ("Outline", Float) = 0.7
        _OutlineColor ("Outline Colour", Color) = (0.02,0.02,0.02,0.9)
    }
    SubShader {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Name "Sign"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                half4 _OutlineColor;
                float _Boost;
                float _Cutoff;
                float _Outline;
            CBUFFER_END
            struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 colour:COLOR;};
            V Vert(float4 p:POSITION,float2 uv:TEXCOORD0,float4 c:COLOR) {
                V o;
                o.position=TransformObjectToHClip(p.xyz);
                o.uv=uv;
                o.colour=c;
                return o;
            }
            half4 Frag(V i):SV_Target {
                // The built-in font atlas is alpha-only: coverage lives in .a and RGB is zero, so
                // the label colour (TextMesh vertex colour) has to supply RGB. A one-and-a-half
                // texel ring around the glyph becomes a dark outline for pale surfaces and night.
                half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                float2 tx=_MainTex_TexelSize.xy*1.5;
                half edge=tex.a;
                edge=max(edge,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(tx.x,tx.y)).a);
                edge=max(edge,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-tx.x,tx.y)).a);
                edge=max(edge,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(tx.x,-tx.y)).a);
                edge=max(edge,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-tx.x,-tx.y)).a);
                half a=tex.a*i.colour.a;
                half fill=saturate((a-_Cutoff)*4.0);
                half halo=saturate((edge*i.colour.a-_Cutoff)*4.0)*_Outline*_OutlineColor.a;
                half alpha=max(fill,halo);
                clip(alpha-0.01);
                half3 rgb=lerp(_OutlineColor.rgb,i.colour.rgb*_Boost,fill/max(alpha,0.0001));
                rgb=BlendDistanceFog(rgb,i.position);
                return half4(rgb,alpha);
            }
            ENDHLSL
        }
    }
}
