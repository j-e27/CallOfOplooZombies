Shader "Oploo/High water" {
Properties { _Clouds ("Ripples",2D)="gray"{} }
SubShader {
    Tags { "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
    Pass {
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
        struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;};
        V Vert(float3 p:POSITION) {
            V o;
            o.world=TransformObjectToWorld(p);
            o.position=TransformWorldToHClip(o.world);
            return o;
        }
        half4 Frag(V i):SV_Target {
            float2 uv=i.world.xz*float2(.052,.23);
            float t=_Time.y*.044;
            float a=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv+float2(t,-t)).r;
            float b=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*float2(2.1,3.8)+float2(-t,.7*t)).r;
            float3 eye=_WorldSpaceCameraPos-i.world;
            float3 v=normalize(eye);
            float fresnel=pow(1-saturate(v.y),5);
            half3 c=lerp(half3(.012,.045,.054),half3(.11,.17,.24),fresnel)*(.54+a+.42*b);
            float glimmer=saturate(1-abs(v.x+.18*a+.08*b-.13));
            c+=half3(.86,.29,.038)*pow(glimmer,24)*smoothstep(.48,.78,a+b*.37);
            c+=half3(.23,.36,.43)*smoothstep(.9,1.18,b+.56*a);
            return half4(lerp(c,unity_FogColor.rgb,saturate(length(eye)/78)),1);
        }
        ENDHLSL
    }
}
}
