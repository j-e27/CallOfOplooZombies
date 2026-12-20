Shader "Oploo/Fabric" {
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
                // UV-locked weave and stitched checks stay attached during motion.
                float2 uv=i.uv*4;
                float2 weave=uv*float2(94,147);
                float attenuation=saturate(1-max(fwidth(weave.x),fwidth(weave.y)));
                half fibre=1+.14*attenuation*sin(weave.x*6.283)*cos(weave.y*6.283);
                float2 grid=abs(frac(uv*float2(13,20))-.5);
                half check=1-.12*smoothstep(.43,.5,max(grid.x,grid.y));
                half3 nap=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.uv).rgb;
                half3 fabric=_Tint.rgb*(.62+nap*2.7)*fibre*check;
                half3 light=max(SampleSH(n),half3(.24,.26,.31))*(.84+.16*n.y);
                light+=sun.color*saturate(dot(n,sun.direction))*.58;
                half rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world))),3);
                half3 rgb=fabric*(light+_Glow)+rim*half3(.033,.039,.052);
                return half4(BlendDistanceFog(rgb,i.clip),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
