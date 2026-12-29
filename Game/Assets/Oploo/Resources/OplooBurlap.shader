Shader "Oploo/Burlap" {
    Properties {
        _Colour ("Jute", Color) = (0.55,0.48,0.35,1)
        _Wet ("Wet", Range(0,1)) = 0
        _Seed ("Seed", Float) = 0
        _Clouds ("Fibre noise",2D) = "gray" {}
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Colour;
        half _Wet;
        float _Seed;
        CBUFFER_END
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);

            struct VertOut { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; float3 local:TEXCOORD3; };

            VertOut Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float3 local:TEXCOORD1) {
                VertOut o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.local=local;
                return o;
            }
            half Noise(float2 uv) {
                return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            }
            half4 Frag(VertOut i):SV_Target {
                half3 n=normalize(i.normal);
                // Resolve the coarse yarn only at arm's length. Fade it before it aliases.
                float2 cloth=i.uv*float2(1,1.08);
                float2 thread=cloth*620;
                half detail=1-smoothstep(1.0,3.1,max(fwidth(thread.x),fwidth(thread.y)));
                half yarn=sin(thread.x)*sin(thread.y)*detail;
                half stain=Noise(i.world.xz*.58+i.world.y*.3+_Seed);
                half patch=Noise(cloth*2.3+_Seed);
                half3 albedo=_Colour.rgb*(.82+.42*(stain-.5)+.28*(patch-.5)+.19*yarn);
                // Folded end binding and a line of short stitches along the hem.
                float end=abs(i.local.x);
                half band=smoothstep(.271,.284,end)-smoothstep(.306,.325,end);
                float stitch=i.local.z*380;
                half threadLight=smoothstep(.15,.55,sin(stitch))*(1-smoothstep(1,3,fwidth(stitch)));
                albedo*=1-.32*band+.54*threadLight*(1-smoothstep(.001,.004,abs(end-.296)));
                float seam=abs(frac(i.uv.y*2)-.5);
                half ridge=1-smoothstep(.002,.021,seam);
                half groove=1-smoothstep(.003,.018,abs(seam-.027));
                albedo*=1+.24*ridge-.32*groove;
                half under=saturate(-i.local.y/.11);
                half damp=_Wet*(1-smoothstep(.25,.68,i.world.y+.12*(stain-.5)));
                albedo*=1-.26*under-.38*damp;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                half3 ambient=OplooShade(n,i.position.xy);
                half diffuse=saturate(dot(n,sun.direction)*.85+.15);
                half3 col=albedo*(ambient*(.84+.16*n.y)+sun.color*diffuse*sun.shadowAttenuation);
                col=BlendDistanceFog(col,i.position);
                return half4(col,1);
            }
            ENDHLSL
        }
        Pass {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
        Pass {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
    }
}
