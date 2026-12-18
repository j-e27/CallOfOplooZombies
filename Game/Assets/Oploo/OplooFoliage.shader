// Alpha-cutout, two-sided, wind-animated foliage cards for the Oploo village.
// Built for URP 17.7 Forward+ without Shader Graph: main directional light with
// cascaded shadows, SH ambient, back-lit translucency, distance fog, and the
// usual ShadowCaster / DepthOnly / DepthNormals helper passes (SSAO needs depth-normals).
Shader "Oploo/Village foliage"
{
    Properties
    {
        [MainTexture] _MainTex ("Leaf atlas", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutout", Range(0,1)) = 0.35
        _WindStrength ("Wind sway (m)", Float) = 0.06
        _WindSpeed ("Wind speed", Float) = 0.6
        _WindRamp ("Height with full sway (m)", Float) = 8.0
        _Translucency ("Back-lit translucency", Range(0,1)) = 0.5
        _Specular ("Sun glint", Range(0,1)) = 0.06
        _Ambient ("Ambient boost", Float) = 1.0
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _BaseColor;
            half _Cutoff;
            float _WindStrength;
            float _WindSpeed;
            float _WindRamp;
            half _Translucency;
            half _Specular;
            half _Ambient;
        CBUFFER_END

        struct FoliageAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };

        // Gentle sway along the dominant wind axis with a faster flutter on top.
        // Scaled by world height so trunks and grass bases stay planted.
        float3 FoliageWind(float3 positionWS)
        {
            float ramp = saturate(positionWS.y / max(_WindRamp, 0.001));
            float phase = positionWS.x * 0.63 + positionWS.z * 0.47;
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + phase) + 0.45 * sin(t * 2.17 + phase * 1.9);
            float flutter = sin(t * 3.7 + positionWS.x * 2.9 + positionWS.z * 2.3);
            positionWS.x += (sway * 0.8 + flutter * 0.2) * _WindStrength * ramp;
            positionWS.z += (sway * 0.55 - flutter * 0.25) * _WindStrength * ramp;
            positionWS.y += abs(flutter) * _WindStrength * 0.3 * ramp;
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(FoliageAttributes input)
            {
                Varyings o = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = FoliageWind(positionWS);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = tex.a * _BaseColor.a;
                clip(alpha - _Cutoff);

                half3 albedo = tex.rgb * _BaseColor.rgb;
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Cards are two-sided; face the authored crown normal toward the viewer.
                if (dot(normalWS, viewDirWS) < 0.0)
                    normalWS = -normalWS;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 ambient = SampleSH(normalWS) * _Ambient;
                half diffuse = saturate(dot(normalWS, mainLight.direction) * 0.85 + 0.15);
                half3 direct = mainLight.color * (atten * diffuse);
                // Light scattering through the leaf from behind (kept subtle and less green-biased
                // so cards stay in the same value range as the hedge/leaf cores they sit on).
                half back = saturate(dot(-normalWS, mainLight.direction));
                half3 transmitted = mainLight.color * (atten * back * _Translucency) * half3(0.9, 1.0, 0.7);
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half glint = pow(saturate(dot(normalWS, halfVec)), 24.0) * atten * _Specular;

                half3 colour = albedo * (ambient + direct + transmitted)
                    + mainLight.color * glint * (0.6 + 0.4 * albedo);
                colour = BlendDistanceFog(colour, input.positionCS);
                return half4(colour, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(FoliageAttributes input)
            {
                ShadowVaryings o;
                float3 positionWS = FoliageWind(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(tex.a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings DepthVert(FoliageAttributes input)
            {
                DepthVaryings o;
                float3 positionWS = FoliageWind(TransformObjectToWorld(input.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(tex.a * _BaseColor.a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            NormalsVaryings NormalsVert(FoliageAttributes input)
            {
                NormalsVaryings o;
                float3 positionWS = FoliageWind(TransformObjectToWorld(input.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 NormalsFrag(NormalsVaryings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                clip(tex.a * _BaseColor.a - _Cutoff);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS, false);
                return half4(PackNormalWSToTexture(normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
