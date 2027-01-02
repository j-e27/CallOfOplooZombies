// Stands in for URP's Lit on solid materials at the lowest quality level, for laptops without a
// graphics card. One texture, and the sun and sky per corner. Lamps stay per pixel, because the
// night is lit by them. There are no reflections, bumps or shadows. Rooms are
// known by their size, so that the sun stays outside, except in the ruined second floor.
Shader "Oploo/Plain" {
    // Every property of Lit, so that a material keeps them while it is painted with this one.
    Properties {
        _WorkflowMode("Workflow",Float)=1
        [MainTexture] _BaseMap("Albedo",2D)="white" {}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        _Cutoff("Alpha cutoff",Range(0,1))=.5
        _Smoothness("Smoothness",Range(0,1))=.5
        _SmoothnessTextureChannel("Smoothness channel",Float)=0
        _Metallic("Metallic",Range(0,1))=0
        _MetallicGlossMap("Metallic map",2D)="white" {}
        _SpecColor("Specular",Color)=(.2,.2,.2)
        _SpecGlossMap("Specular map",2D)="white" {}
        _SpecularHighlights("Specular highlights",Float)=1
        _EnvironmentReflections("Reflections",Float)=1
        _BumpScale("Bump scale",Float)=1
        _BumpMap("Bump map",2D)="bump" {}
        _Parallax("Height scale",Range(.005,.08))=.005
        _ParallaxMap("Height map",2D)="black" {}
        _OcclusionStrength("Occlusion strength",Range(0,1))=1
        _OcclusionMap("Occlusion map",2D)="white" {}
        [HDR] _EmissionColor("Emission",Color)=(0,0,0)
        _EmissionMap("Emission map",2D)="white" {}
        _DetailMask("Detail mask",2D)="white" {}
        _DetailAlbedoMapScale("Detail albedo scale",Range(0,2))=1
        _DetailAlbedoMap("Detail albedo",2D)="linearGrey" {}
        _DetailNormalMapScale("Detail normal scale",Range(0,2))=1
        [Normal] _DetailNormalMap("Detail normal",2D)="bump" {}
        _ClearCoatMask("Clear coat mask",Float)=0
        _ClearCoatSmoothness("Clear coat smoothness",Float)=0
        _Surface("Surface",Float)=0
        _Blend("Blend",Float)=0
        _Cull("Cull",Float)=2
        _AlphaClip("Alpha clip",Float)=0
        _SrcBlend("Source blend",Float)=1
        _DstBlend("Target blend",Float)=0
        _SrcBlendAlpha("Source blend alpha",Float)=1
        _DstBlendAlpha("Target blend alpha",Float)=0
        _ZWrite("Depth write",Float)=1
        _BlendModePreserveSpecular("Preserve specular",Float)=1
        _AlphaToMask("Alpha to mask",Float)=0
        _ReceiveShadows("Receive shadows",Float)=1
        _QueueOffset("Queue offset",Float)=0
        _MainTex("Base map",2D)="white" {}
        _Color("Base colour",Color)=(1,1,1,1)
    }
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half4 normal:TEXCOORD2; half4 light:TEXCOORD3; };
            float4 _OplooRoomPlace[7],_OplooRoomSize[7];
            float _OplooRoomDay[7],_OplooDusk,_OplooRuinBreak;
            // Around the seven rooms, straight to the compass: their middles and half their sizes. The eighth is nowhere.
            float4 _OplooRoomsX[2],_OplooRoomsZ[2],_OplooRoomsWide[2],_OplooRoomsDeep[2];
            // West, south, east and north of the second floor. Floor, height of the wall stub, ceiling, slant of the break.
            float4 _OplooRuin,_OplooRuinRise;
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0) {
                V o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal.xyz=TransformObjectToWorldNormal(n);
                // Whether any part of this object is in or against a room. Nearly everything is not, and then
                // no pixel has to look for one.
                float3 middle=(unity_RendererBounds_Min.xyz+unity_RendererBounds_Max.xyz)*.5;
                float3 reach=(unity_RendererBounds_Max.xyz-unity_RendererBounds_Min.xyz)*.5+.2;
                bool close=false;
                UNITY_UNROLL
                for(int r=0;r<2;r++) close=close||any(abs(middle.x-_OplooRoomsX[r])<_OplooRoomsWide[r]+reach.x&&abs(middle.z-_OplooRoomsZ[r])<_OplooRoomsDeep[r]+reach.z);
                o.normal.w=close?1:0;
                o.uv=TRANSFORM_TEX(uv,_BaseMap);
                Light sun=GetMainLight();
                // The sky, and how much a face turns to the sun.
                o.light=half4(SampleSH(o.normal.xyz),sun.distanceAttenuation*saturate(dot(o.normal.xyz,sun.direction)));
                return o;
            }
            // Measured just in front of the surface: both sides of a wall lie in the same place.
            // Gives the share of the sky inside, or 0 outside.
            half Indoors(float3 p) {
                half inside=0;
                UNITY_UNROLL
                for(int r=0;r<7;r++) {
                    float2 d=p.xz-_OplooRoomPlace[r].xy,along=_OplooRoomPlace[r].zw;
                    float2 at=abs(float2(dot(d,along),dot(d,float2(-along.y,along.x))));
                    float4 size=_OplooRoomSize[r];
                    if(all(at<size.xy)&&p.y<size.z&&at.x+at.y<size.w) inside=_OplooRoomDay[r];
                }
                return inside;
            }
            // For a point on the ruined second floor: whether the way to the sun leaves through the
            // broken corner (x), and how near that corner is (y).
            half2 Ruin(float3 p) {
                if(p.y<_OplooRuinRise.x-.05||p.y>_OplooRuinRise.z||any(p.xz<_OplooRuin.xy-.4)||any(p.xz>_OplooRuin.zw+.4)) return 0;
                float3 way=_MainLightPosition.xyz;
                way.y=max(way.y,.001);
                way.xz+=way.xz<0?-.001:.001;
                float3 side=float3(way.x<0?_OplooRuin.x:_OplooRuin.z,_OplooRuinRise.z,way.z<0?_OplooRuin.y:_OplooRuin.w);
                float3 reach=max(0,(side-p)/way);
                float3 leave=p+way*min(reach.x,min(reach.y,reach.z));
                half open=saturate((-leave.x-leave.z*_OplooRuinRise.w-_OplooRuinBreak)*6);
                // The wall on the south side still stands up to the stub.
                if(leave.z<_OplooRuin.y+.02) open*=saturate((leave.y-_OplooRuinRise.y)*6);
                return half2(open,saturate(1+(-p.x-p.z*_OplooRuinRise.w-_OplooRuinBreak)/7));
            }
            half4 Frag(V i):SV_Target {
                half3 n=normalize(i.normal.xyz);
                half room=0;
                half2 ruin=0;
                UNITY_BRANCH
                if(i.normal.w>.5) {
                    float3 front=i.world+n*.12;
                    bool close=any(abs(front.x-_OplooRoomsX[0])<_OplooRoomsWide[0]&&abs(front.z-_OplooRoomsZ[0])<_OplooRoomsDeep[0])
                        ||any(abs(front.x-_OplooRoomsX[1])<_OplooRoomsWide[1]&&abs(front.z-_OplooRoomsZ[1])<_OplooRoomsDeep[1]);
                    UNITY_BRANCH
                    if(close) {
                        room=Indoors(front);
                        if(room>0) ruin=Ruin(front);
                    }
                }
                // Outside, a little extra from the sky makes up for the reflections.
                half3 light=room>0?i.light.rgb*lerp(lerp(room,.75,saturate(_OplooDusk)),1.1,ruin.y)+_MainLightColor.rgb*(i.light.w*ruin.x):i.light.rgb*1.1+_MainLightColor.rgb*i.light.w;
                #if defined(_ADDITIONAL_LIGHTS)
                // By day a lamp makes no difference outdoors.
                UNITY_BRANCH
                if(room>0 || _OplooDusk>.02) {
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,i.world);
                    light+=lamp.color*(lamp.distanceAttenuation*saturate(dot(n,lamp.direction)));
                LIGHT_LOOP_END
                }
                #endif
                half3 rgb=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb*light;
                #if defined(_EMISSION)
                rgb+=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv).rgb*_EmissionColor.rgb;
                #endif
                return half4(BlendDistanceFog(rgb,i.clip),1);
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
