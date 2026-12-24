Shader "Oploo/Defence" {
    Properties {
        _Tint ("Finish", Color) = (1,1,1,1)
        _Grain ("Surface",2D) = "white" {}
        _Glow ("Lamp", Float) = 0
        // Position (x, z) and heading (sin, cos) of the vehicle this belongs to.
        _Ride ("Vehicle", Vector) = (0,0,0,1)
        _Cabin ("Cabin lamp", Float) = 0
        // A printed sheet laid out in the mesh UVs, such as a banner.
        _Print ("Print",2D) = "white" {}
        _Printed ("Printed", Float) = 0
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
            TEXTURE2D(_Print); SAMPLER(sampler_Print);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Glow;
            float4 _Ride;
            half _Cabin;
            half _Printed;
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
                // On a vehicle it moves along, or it would slide over the panels.
                float2 off=i.world.xz-_Ride.xy;
                float3 at=float3(_Ride.w*off.x-_Ride.z*off.y,i.world.y,_Ride.z*off.x+_Ride.w*off.y);
                float3 face=float3(_Ride.w*n.x-_Ride.z*n.z,n.y,_Ride.z*n.x+_Ride.w*n.z);
                float2 plane=abs(face.y)>.62 ? at.xz : float2(abs(face.x)>.72 ? at.z : at.x,at.y);
                half3 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.68).rgb;
                half broad=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.16).r;
                half streak=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(2.4,.18)).r;
                half3 tint=_Tint.rgb;
                if(_Printed>.5) tint*=SAMPLE_TEXTURE2D(_Print,sampler_Print,i.uv).rgb;
                half3 baseCol=tint*(.54+1.85*grain);
                half dirt=saturate(1.0-i.world.y*1.35+streak*.56)*(1-.55*_Cabin);
                half wear=saturate(.64+broad*.76+streak*.46);
                half3 age=lerp(half3(1,1,1),half3(.51,.43,.32),dirt)*wear;
                half3 light=max(SampleSH(n),half3(.24,.25,.3))*(.82+.18*n.y);
                light+=sun.color*saturate(dot(n,sun.direction))*sun.distanceAttenuation;
                float3 d=float3(0,2.7,-60)-i.world;
                light+=half3(1,.58,.22)*saturate(dot(n,normalize(d))+.35)*saturate(1-dot(d,d)/35);
                float3 bar=float3(-8.2,2.6,-67.5)-i.world;
                light+=half3(.96,.54,.21)*saturate(dot(n,normalize(bar))+.35)*saturate(1-dot(bar,bar)/19);
                // The lamp on the cabin ceiling. Outer panels face away from it.
                float3 cabin=float3(0,2.2,0)-at;
                light+=_Cabin*half3(1.9,1.63,1.2)*saturate(dot(face,normalize(cabin)))*saturate(1-dot(cabin,cabin)/9);
                half3 rgb=(baseCol*light+tint*_Glow)*lerp(age,half3(1,1,1),saturate(_Glow-0.7));
                return half4(BlendDistanceFog(rgb,i.clip),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
