Shader "Oploo/Sign" {
    Properties {
        _MainTex ("Font", 2D) = "white" {}
        _Boost ("Ink reflectance", Float) = 0.84
        _Emission ("Display emission",Float) = 0
        _Cutoff ("Alpha Cutoff", Float) = 0.35
        _Outline ("Outline", Float) = 0.19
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
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                half4 _OutlineColor;
                float _Boost;
                float _Emission;
                float _Cutoff;
                float _Outline;
            CBUFFER_END
            struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 colour:COLOR; float3 world:TEXCOORD1; half3 normal:TEXCOORD2;};
            V Vert(float4 p:POSITION,float2 uv:TEXCOORD0,float4 c:COLOR) {
                V o;
                o.world=TransformObjectToWorld(p.xyz);
                o.position=TransformWorldToHClip(o.world);
                // TextMesh faces local -Z, including rotated and moving signs.
                o.normal=TransformObjectToWorldNormal(float3(0,0,-1));
                o.uv=uv;
                o.colour=c;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.colour.rgb=SRGBToLinear(c.rgb);
                #endif
                return o;
            }
            half4 Frag(V i):SV_Target {
                // The built-in font atlas is alpha-only: coverage lives in .a and RGB is zero, so
                // the TextMesh vertex colour supplies the ink colour.
                half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                float2 tx=_MainTex_TexelSize.xy*.85;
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
                half3 n=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                half3 light=max(SampleSH(n),half3(.078,.085,.105));
                light+=sun.color*(.7*saturate(dot(n,sun.direction))*sun.distanceAttenuation*sun.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,i.world);
                    light+=lamp.color*(lamp.distanceAttenuation*saturate(dot(n,lamp.direction)));
                LIGHT_LOOP_END
                #endif
                half3 ink=lerp(_OutlineColor.rgb,i.colour.rgb,fill/max(alpha,.0001));
                half3 rgb=ink*(min(light*_Boost,1.35)+_Emission);
                rgb=BlendDistanceFog(rgb,i.position);
                return half4(rgb,alpha);
            }
            ENDHLSL
        }
    }
}
