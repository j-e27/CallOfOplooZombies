Shader "Oploo/Burlap" {
    Properties {
        _Colour ("Jute", Color) = (0.40,0.32,0.21,1)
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
                half3 eye=normalize(_WorldSpaceCameraPos-i.world);
                // uv.x is metres along the sack, uv.y runs 0..1 around its girth.
                float2 w=float2(i.uv.x*62.0f,i.uv.y*62.83f);
                half weave=sin(w.x+sin(w.y)*.7)*sin(w.y+sin(w.x)*.7);
                half fibre=max(weave,0);
                half grain=Noise(i.world.xz*.55+i.local.y*.7+_Seed);
                half grain2=Noise(i.uv*2.3+_Seed);
                half3 albedo=_Colour.rgb*(.62+.42*fibre+.30*(grain-.25)+.22*(grain2-.25));
                half seam=smoothstep(.25,.32,abs(i.local.x));
                albedo*=lerp(1,.52,seam);
                half under=saturate(-i.local.y/.115);
                half wetDamp=saturate(_Wet*.8+under*.45);
                albedo=lerp(albedo,albedo*.55+half3(.03,.026,.018),under*.8+_Wet*.25);
                albedo*=lerp(1,.62,wetDamp);

                Light sun=GetMainLight();
                half3 ambient=OplooShade(n,i.position.xy);
                half ndl=saturate(dot(n,sun.direction)*.72+.28);
                half3 light=ambient*(.62+.38*saturate(n.y*.5+.5))+sun.color*ndl;
                half3 col=albedo*light;
                half3 halfDir=normalize(sun.direction+eye);
                col+=sun.color*pow(saturate(dot(n,halfDir)),lerp(10,64,wetDamp))*(.05+.4*wetDamp);
                col=BlendDistanceFog(col,i.position);
                return half4(col,1);
            }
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
