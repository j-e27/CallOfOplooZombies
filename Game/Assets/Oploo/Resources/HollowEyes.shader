Shader "Oploo/Hollow eyes" {
SubShader {
    Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
    Pass {
        Blend One One
        ZWrite Off Cull Back
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float d:TEXCOORD1;};
        V Vert(float3 p:POSITION,float2 uv:TEXCOORD0){
            V o;
            o.pos=TransformObjectToHClip(p);
            o.uv=uv*2-1;
            o.d=distance(TransformObjectToWorld(p),_WorldSpaceCameraPos);
            return o;
        }
        half4 Frag(V i):SV_Target {
            float2 q=i.uv;
            float core=length(q*float2(3.9,7.8));
            float halo=saturate(1-length(q));
            float fade=1-smoothstep(9,24,i.d);
            float shine=1-smoothstep(.57,1.1+min(.5,i.d*.04),core);
            // Subdued sickly pale amber instead of neon blue; faint halo only up close.
            return half4(fade*(shine*float3(1.02,.92,.58)*1.05+halo*halo*float3(.30,.21,.08)),0);
        }
        ENDHLSL
    }
}
}
