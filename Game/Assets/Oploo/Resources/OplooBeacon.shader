Shader "Oploo/Box beacon" {
SubShader {
    Tags { "Queue"="Transparent+25" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
    Pass {
        Blend SrcAlpha One
        Cull Off ZWrite Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0;};
        V Vert(float3 p:POSITION,float2 uv:TEXCOORD0) {
            V o;
            float3 centre=TransformObjectToWorld(float3(0,0,0));
            float3 world=centre+UNITY_MATRIX_V[0].xyz*p.x*(1.6+uv.y*8)+float3(0,uv.y*105,0);
            o.position=TransformWorldToHClip(world);
            o.uv=uv;
            return o;
        }
        half4 Frag(V i):SV_Target {
            float x=abs(i.uv.x*2-1);
            float light=pow(saturate(1-x),3);
            return half4(.23+light*.37,.39+light*.49,1.4,light*(1-i.uv.y)*(.74+.14*sin(4*_Time.y)));
        }
        ENDHLSL
    }
}
}
