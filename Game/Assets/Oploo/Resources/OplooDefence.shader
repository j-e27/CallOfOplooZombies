Shader "Oploo/Defence" {
    Properties {
        _Tint ("Finish", Color) = (1,1,1,1)
        _Grain ("Surface",2D) = "white" {}
        _Glow ("Lamp", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Glow;
            CBUFFER_END
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0) {
                V o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target {
                half3 n=normalize(i.normal);
                Light sun=GetMainLight();
                // World-scale grain keeps wide panels and small trim at the same density.
                float2 plane=abs(n.y)>.62 ? i.world.xz : float2(abs(n.x)>.72 ? i.world.z : i.world.x,i.world.y);
                half3 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.68).rgb;
                half broad=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.16).r;
                half streak=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(2.4,.18)).r;
                half3 baseCol=_Tint.rgb*(.54+1.85*grain);
                half dirt=saturate(1.0-i.world.y*1.35+streak*.56);
                half wear=saturate(.64+broad*.76+streak*.46);
                half3 age=lerp(half3(1,1,1),half3(.51,.43,.32),dirt)*wear;
                half3 light=max(SampleSH(n),half3(.24,.25,.3))*(.82+.18*n.y);
                light+=sun.color*saturate(dot(n,sun.direction))*sun.distanceAttenuation;
                float3 d=float3(-1,2.4,-64)-i.world;
                light+=half3(1,.58,.22)*saturate(dot(n,normalize(d))+.35)*saturate(1-dot(d,d)/35);
                float3 bar=float3(-8.2,2.6,-67.5)-i.world;
                light+=half3(.96,.54,.21)*saturate(dot(n,normalize(bar))+.35)*saturate(1-dot(bar,bar)/19);
                half3 rgb=(baseCol*light+_Tint.rgb*_Glow)*lerp(age,half3(1,1,1),saturate(_Glow-0.7));
                return half4(BlendDistanceFog(rgb,i.clip),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
