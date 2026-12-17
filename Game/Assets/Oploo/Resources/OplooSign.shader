Shader "Oploo/Sign" {
SubShader {
    Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
    Pass {
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest LEqual
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 colour:COLOR;};
        V Vert(float4 p:POSITION,float2 uv:TEXCOORD0,float4 c:COLOR) {
            V o;
            o.position=TransformObjectToHClip(p.xyz);
            o.uv=uv;
            o.colour=c;
            return o;
        }
        half4 Frag(V i):SV_Target {
            half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.colour;
            clip(c.a-0.35);
            return c;
        }
        ENDHLSL
    }
}
}
