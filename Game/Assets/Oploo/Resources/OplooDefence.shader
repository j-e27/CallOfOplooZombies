Shader "Oploo/Defence" {
    Properties {
        _Tint ("Finish", Color) = (1,1,1,1)
        _Grain ("Surface",2D) = "white" {}
        _Grit ("Strength of the surface",Float) = 1
        _Glow ("Lamp", Float) = 0
        // Position (x, z) and heading (sin, cos) of the vehicle this belongs to.
        _Ride ("Vehicle", Vector) = (0,0,0,1)
        _Cabin ("Cabin lamp", Float) = 0
        // A printed sheet laid out in the mesh UVs, such as a banner.
        _Print ("Print",2D) = "white" {}
        _Approach ("Road approach", Float) = 0
        [HideInInspector] _SrcBlend ("Source blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
        _Printed ("Printed", Float) = 0
        _TruckCoat ("Food truck finish", Float) = 0
        // Colour and glow come from the corners of the mesh, see StreetBlocks.
        [HideInInspector] _Joined ("Joined", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Tint;
        half _Glow;
        half _Grit;
        float4 _Ride;
        half _Cabin;
        half _Printed;
        half _Approach;
        half _TruckCoat;
        half _Joined;
        CBUFFER_END
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"
            #include "Assets/Oploo/OplooLamps.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_Print); SAMPLER(sampler_Print);
            float _OplooPlain;
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; nointerpolation half4 coat:TEXCOORD3; };
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float4 coat:TEXCOORD1) {
                V o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.coat=_Joined>.5?coat:half4(_Tint.rgb,_Glow);
                return o;
            }
            half3 Lamps(float3 p,half3 n,float2 screen) {
                half3 sum=0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=p;
                inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,p);
                    sum+=lamp.color*(lamp.distanceAttenuation*saturate(dot(n,lamp.direction)));
                LIGHT_LOOP_END
                #endif
                return sum;
            }
            half4 Frag(V i):SV_Target {
                half3 n=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                float2 screen=GetNormalizedScreenSpaceUV(i.clip);
                // World-scale grain keeps wide panels and small trim at the same density.
                // On a vehicle it moves along, or it would slide over the panels.
                float2 off=i.world.xz-_Ride.xy;
                float3 at=float3(_Ride.w*off.x-_Ride.z*off.y,i.world.y,_Ride.z*off.x+_Ride.w*off.y);
                float3 face=float3(_Ride.w*n.x-_Ride.z*n.z,n.y,_Ride.z*n.x+_Ride.w*n.z);
                float2 plane=abs(face.y)>.62 ? at.xz : float2(abs(face.x)>.72 ? at.z : at.x,at.y);
                half3 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.68).rgb*_Grit;
                // Without a graphics card: one look at the surface and nothing that shines.
                UNITY_BRANCH
                if(_OplooPlain>1.5) {
                    half3 plain=i.coat.rgb;
                    UNITY_BRANCH
                    if(_Printed>.5) plain*=SAMPLE_TEXTURE2D(_Print,sampler_Print,i.uv).rgb;
                    half soiled=saturate(1.12-i.world.y*1.35)*(1-.55*_Cabin);
                    half3 old=lerp(half3(1,1,1),half3(.51,.43,.32),soiled)*saturate(.64+.6*grain.g+.05*_Grit);
                    half3 shine=max(SampleSH(n),half3(.24,.25,.3))*(.82+.18*n.y)
                        +sun.color*(.7*saturate(dot(n,sun.direction))*sun.distanceAttenuation)+OplooLamps(i.world,n,0);
                    plain=(plain*(.54+1.85*grain)*shine+plain*i.coat.a)*lerp(old,half3(1,1,1),saturate(i.coat.a-.7));
                    half cover=1;
                    if(_Approach>.5) cover=smoothstep(-45.0,-34.0,i.uv.x*2);
                    return half4(BlendDistanceFog(plain,i.clip),cover);
                }
                half broad=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.16).r*_Grit;
                half streak=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(2.4,.18)).r*_Grit;
                half3 tint=i.coat.rgb;
                if(_Printed>.5) tint*=SAMPLE_TEXTURE2D(_Print,sampler_Print,i.uv).rgb;
                // The fair has stood in the rain for weeks: faded paint, black runs and mould.
                if(_Printed>1.5) {
                    half runs=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(1.1,.06)).r;
                    half mould=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*.29+.37).r;
                    half filth=saturate((runs+mould-.40)*3.4);
                    tint=lerp(tint,dot(tint,half3(.3,.59,.11))*half3(1.02,.93,.78),.20);
                    tint*=lerp(half3(.90,.88,.84),half3(.60,.53,.44),filth);
                }
                half3 baseCol=tint*(.54+1.85*grain);
                half dirt=saturate(1.0-i.world.y*1.35+streak*.56)*(1-.55*_Cabin);
                half wear=saturate(.64+broad*.76+streak*.46);
                half3 age=lerp(half3(1,1,1),half3(.51,.43,.32),dirt)*wear;
                half3 light=max(OplooShade(n,i.clip.xy),half3(.24,.25,.3))*(.82+.18*n.y);
                light+=sun.color*(.7*saturate(dot(n,sun.direction)))*(sun.distanceAttenuation*sun.shadowAttenuation);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                light*=SampleAmbientOcclusion(screen);
                #endif
                light+=Lamps(i.world,n,screen);
                // The lamp on the cabin ceiling. Outer panels face away from it.
                float3 cabin=float3(0,2.2,0)-at;
                light+=_Cabin*half3(1.9,1.63,1.2)*saturate(dot(face,normalize(cabin)))*saturate(1-dot(cabin,cabin)/9);
                half3 rgb=(baseCol*light+tint*i.coat.a)*lerp(age,half3(1,1,1),saturate(i.coat.a-0.7));
                if(_TruckCoat>.5)
                {
                    half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                    half3 reflected=reflect(-eye,n);
                    half sky=smoothstep(-.16,.5,reflected.y);
                    half rim=pow(1-saturate(dot(eye,n)),3);
                    half rain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(.85,.055)).r;
                    half grit=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,plane*float2(.18,5)).r;
                    half soil=saturate((1.36-at.y)*.65+rain*.49-.14);
                    half3 env=lerp(half3(.023,.018,.014),half3(.20,.29,.39),sky);
                    half glint=pow(saturate(dot(reflected,sun.direction)),64)*sun.shadowAttenuation;
                    half sheen=.075+.23*rim;
                    if(_TruckCoat>2.5) sheen=.56+.4*rim;
                    else if(_TruckCoat>1.5) sheen=.29+.18*grit;
                    rgb*=.86+.26*rain+.10*grit;
                    rgb+=sheen*(env+sun.color*glint)*(.5+.5*sun.distanceAttenuation);
                    rgb=lerp(rgb,rgb*half3(.61,.55,.44),soil);
                }
                // Blend over the actual lit survey paving before its asphalt begins.
                half opacity=1;
                if(_Approach>.5)
                {
                    float metres=i.uv.x*2;
                    opacity=smoothstep(-45.0,-34.0,metres+2*(broad-grain.r));
                }
                return half4(BlendDistanceFog(rgb,i.clip),opacity);
            }
            ENDHLSL
        }
        Pass {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
        // Without its depth and normals, fires and water would look straight through the object.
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
