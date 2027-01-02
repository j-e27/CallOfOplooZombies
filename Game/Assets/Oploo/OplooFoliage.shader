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
        // Which way each leaf faces, for the tiles that were rendered with it.
        [NoScaleOffset] _LeafNormals ("Leaf normals", 2D) = "grey" {}
        _Relief ("Leaf relief", Range(0,1)) = 0
        _Vary ("Difference between trees", Range(0,1)) = 0
        _Cutoff ("Alpha cutout", Range(0,1)) = 0.35
        _WindStrength ("Wind sway (m)", Float) = 0.06
        _WindSpeed ("Wind speed", Float) = 0.6
        _WindRamp ("Height with full sway (m)", Float) = 8.0
        _Translucency ("Back-lit translucency", Range(0,1)) = 0.5
        _Specular ("Sun glint", Range(0,1)) = 0.06
        _Ambient ("Ambient boost", Float) = 1.0
        // Everything in the village has died. Only what grows on the giant roots is still green.
        _Fresh ("Still alive", Range(0,1)) = 0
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
            half _Relief;
            half _Vary;
            half _Fresh;
        CBUFFER_END

        struct FoliageAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 tangentOS : TANGENT;
            // How open to the sky (red) and how much like its neighbours (green). White without colours.
            half2 leaf : COLOR;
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
            // Soft rims on leaves, wherever edges are smoothed. Set by GraphicsLevel.cs.
            AlphaToMask [_OplooCoverage]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"

            TEXTURE2D(_LeafNormals);
            SAMPLER(sampler_LeafNormals);
            float _OplooCoverage, _OplooPlain, _OplooDusk;
            #include "Assets/Oploo/OplooLamps.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half2 leaf : TEXCOORD4;
                nointerpolation half3 tint : TEXCOORD5;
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
                o.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
                o.leaf = input.leaf;
                // No two trees of a kind have quite the same green.
                float2 foot = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                half tree = frac(sin(dot(floor(foot * 4.0), float2(12.9898, 78.233))) * 43758.5453);
                o.tint = lerp(half3(1, 1, 1), lerp(half3(0.80, 0.90, 0.92), half3(1.22, 1.08, 0.80), tree), _Vary);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = tex.a * _BaseColor.a;
                if (_OplooCoverage > 0.5)
                {
                    alpha = saturate((alpha - _Cutoff) / max(fwidth(alpha), 0.0001) + 0.5);
                    clip(alpha - 0.01);
                }
                else
                    clip(alpha - _Cutoff);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                half open = input.leaf.x;
                half3 albedo = tex.rgb * _BaseColor.rgb * input.tint * lerp(half3(1.28, 1.16, 0.84), half3(1, 1, 1), input.leaf.y);
                // Dead leaves keep the light and dark of the green ones, in patches of straw and rust.
                float patch = sin(input.positionWS.x * 1.7 + input.positionWS.y * 1.1) * sin(input.positionWS.z * 1.9 - input.positionWS.y * 0.7);
                half value = dot(albedo, half3(0.34, 0.52, 0.14));
                half3 dead = value * lerp(half3(1.95, 1.02, 0.42), half3(2.10, 1.62, 0.82), saturate(0.5 + 0.6 * patch));
                albedo = lerp(lerp(albedo, dead, 0.9), albedo, _Fresh);
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Cards are two-sided; face the authored crown normal toward the viewer.
                if (dot(normalWS, viewDirWS) < 0.0)
                    normalWS = -normalWS;
                float3 crown = normalWS;
                bool plain = _OplooPlain > 1.5;
                UNITY_BRANCH
                if (_Relief > 0.0 && !plain)
                {
                    half2 lean = SAMPLE_TEXTURE2D(_LeafNormals, sampler_LeafNormals, input.uv).xy * 2.0 - 1.0;
                    float3 across = input.tangentWS.xyz;
                    float3 along = cross(input.normalWS, across) * input.tangentWS.w;
                    normalWS = normalize(normalWS + (across * lean.x + along * lean.y) * _Relief);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation * lerp(0.6, 1.0, open);

                // Deep in the crown there is little sky left. The leaf's own tilt still shows in the shade.
                half3 ambient = OplooShade(crown, input.positionCS.xy) * (_Ambient * open * (1.0 + 0.45 * (normalWS.y - crown.y)));
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    ambient *= lerp(1.0, SampleAmbientOcclusion(screen), 0.6);
                #endif
                half diffuse = saturate(dot(normalWS, mainLight.direction) * 0.85 + 0.15);
                half3 direct = mainLight.color * (atten * diffuse);
                // Light scattering through the leaf from behind (kept subtle and less green-biased
                // so cards stay in the same value range as the hedge/leaf cores they sit on).
                half back = saturate(dot(-normalWS, mainLight.direction));
                // Some of it gets past the leaves that lie in between.
                half through = max(atten, 0.28 * open * open);
                half3 transmitted = mainLight.color * (through * back * _Translucency) * lerp(half3(1.0, 0.8, 0.5), half3(0.9, 1.0, 0.55), _Fresh);
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half glint = plain ? 0 : pow(saturate(dot(normalWS, halfVec)), 24.0) * atten * _Specular;

                // Street lamps and fires reach the leaves around them.
                #if defined(_ADDITIONAL_LIGHTS)
                UNITY_BRANCH
                if (plain)
                {
                    if (_OplooDusk > 0.02) direct += OplooLamps(input.positionWS, normalWS, 0.3) * open;
                }
                else
                {
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalPerObjectLight(lightIndex, input.positionWS);
                    direct += lamp.color * (lamp.distanceAttenuation * open * saturate(dot(normalWS, lamp.direction) * 0.7 + 0.3));
                LIGHT_LOOP_END
                }
                #endif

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
                float3 positionWS : TEXCOORD2;
            };

            NormalsVaryings NormalsVert(FoliageAttributes input)
            {
                NormalsVaryings o;
                float3 positionWS = FoliageWind(TransformObjectToWorld(input.positionOS.xyz));
                o.positionWS = positionWS;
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
                // The same side as in the pass that draws the colours.
                if (dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)) < 0.0)
                    normalWS = -normalWS;
                return half4(PackNormalWSToTexture(normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
