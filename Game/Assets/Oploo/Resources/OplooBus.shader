Shader "Oploo/Bus" {
    Properties {
        // Position (x, z) and heading (sin, cos) of the bus. The stops keep the default.
        _Ride ("Vehicle", Vector) = (0,0,0,1)
        _Cabin ("Cabin lamp", Float) = 0
        _Clouds ("Noise",2D) = "gray" {}
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Ride;
        half _Cabin;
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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"
            #include "Assets/Oploo/OplooSunset.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            float _OplooDusk;

            // The surfaces in the order of SLOTS in tools/vehicles/build_bus.py: linear colour and sheen,
            // then metal, how much dirt stays on it, how easily it rusts and its own light.
            static const half4 Colours[16]={
                half4(.43,.165,.016,.72),
                half4(.40,.345,.225,.66),
                half4(.055,.085,.085,.95),
                half4(.014,.015,.017,.36),
                half4(.010,.010,.011,.12),
                half4(.42,.43,.44,.70),
                half4(.020,.021,.024,.60),
                half4(.31,.022,.014,.70),
                half4(.60,.20,.012,.85),
                half4(.090,.102,.110,.42),
                half4(.022,.092,.096,.05),
                half4(.66,.29,.014,.62),
                half4(.036,.037,.039,.30),
                half4(.36,.34,.29,.30),
                half4(1,.84,.58,.30),
                half4(.120,.124,.128,.45)};
            static const half4 Surfaces[16]={
                half4(0,.85,.70,0),
                half4(0,.80,.60,0),
                half4(0,.50,0,0),
                half4(0,.55,0,0),
                half4(0,.80,0,0),
                half4(1,.45,.12,0),
                half4(0,.40,0,0),
                half4(0,.60,.25,0),
                half4(0,.45,0,.16),
                half4(0,.45,0,0),
                half4(0,.55,0,0),
                half4(0,.40,.30,0),
                half4(0,.95,0,0),
                half4(0,.40,0,0),
                half4(0,.10,0,1.5),
                half4(1,.80,.55,0)};

            struct VertOut { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; half open:TEXCOORD2; nointerpolation float part:TEXCOORD3; };

            VertOut Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0) {
                VertOut o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.part=uv.x;
                o.open=uv.y;
                return o;
            }
            half Noise(float2 uv) {
                return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            }
            // Same sky as Oploo/Village sky, over the street and a dark rim of trees and roofs.
            half3 Sky(half3 ray,half gloss) {
                half h=saturate(ray.y);
                half dusk=saturate(_OplooDusk);
                half3 zenith=half3(.023,.036,.105);
                half3 sky=lerp(OplooDaySky(ray,unity_FogColor.rgb),lerp(unity_FogColor.rgb,zenith,smoothstep(0,.82,pow(h,.65))),dusk);
                sky+=dusk*half3(.39,.097,.012)*smoothstep(0,.055,h)*(1-smoothstep(.055,.245,h))*saturate(.51+.49*ray.x);
                half3 rim=unity_FogColor.rgb*lerp(half3(.26,.28,.24),half3(.17,.18,.17),dusk);
                half3 road=SampleSH(half3(0,1,0))*.13;
                half blur=lerp(.35,.05,gloss);
                sky=lerp(rim,sky,smoothstep(.17-blur,.17+blur,ray.y));
                return lerp(road,sky,smoothstep(-.03-blur*.5,.02+blur*.3,ray.y));
            }
            half4 Frag(VertOut i):SV_Target {
                int part=(int)(i.part+.5);
                half3 paint=Colours[part].rgb;
                half gloss=Colours[part].a,metal=Surfaces[part].x,soil=Surfaces[part].y,rusts=Surfaces[part].z,glow=Surfaces[part].w;
                half3 n=normalize(i.normal);
                half3 eye=normalize(_WorldSpaceCameraPos-i.world);
                // Dirt belongs to the bus: it is laid out in the space of the vehicle and rides along.
                float2 off=i.world.xz-_Ride.xy;
                float3 p=float3(_Ride.w*off.x-_Ride.z*off.y,i.world.y,_Ride.z*off.x+_Ride.w*off.y);
                float3 face=float3(_Ride.w*n.x-_Ride.z*n.z,n.y,_Ride.z*n.x+_Ride.w*n.z);
                float2 screen=GetNormalizedScreenSpaceUV(i.position);
                float2 wall=float2(abs(face.x)>.7 ? p.z : p.x,p.y);
                float2 plane=abs(face.y)>.62 ? p.xz : wall;
                half broad=Noise(plane*.21+.37);
                half fine=Noise(plane*1.13+.11);
                half runs=Noise(float2(wall.x*2.9,wall.y*.16)+.53);
                half within=_Cabin*saturate(1-smoothstep(.96,1.02,abs(p.x)))*saturate(1-smoothstep(2.38,2.47,abs(p.z)))*step(p.y,2.7);

                // Route 23. Sweep the red nose into a white skirt beneath the dark window band.
                if(_Cabin>.5 && part<2) {
                    half3 red=half3(.81,.021,.017);
                    half3 white=half3(.85,.87,.86);
                    half3 black=half3(.009,.013,.019);
                    float end=abs(p.z);
                    paint=p.y<.91 ? (end>2.32-.79*p.y ? red : white) :
                          p.y<2.55 ? black : (end>1.48 && p.y<2.72 ? red : white);
                    if(p.y<.27 || (p.y<2.52 && abs(p.z)<.74 && p.x>.99)) paint=black;
                    // Blue and red diamonds on the side panels.
                    float d=abs(end-.98)+abs(p.y-.7);
                    if(abs(face.x)>.85 && d<.14) paint=p.y>.7 ? red : half3(.018,.10,.46);
                    rusts*=.22;
                    soil*=.58;
                }
                half3 albedo=paint*(.87+.26*broad);
                // Road spray climbs the skirts, rain leaves streaks under the windows, dust lies on top.
                half spray=(1-smoothstep(.20,.95,p.y+broad*.5-.25))*(1-within);
                half streaks=smoothstep(.44,.72,runs*.75+fine*.35)*(1-abs(face.y))*(1-within);
                half dust=saturate(face.y)*smoothstep(.25,.75,broad*.6+fine*.6);
                // Dirt collects in corners that no hand and no rain reaches.
                half corner=saturate((.62-i.open)*1.5+(fine-.45)*.7)*saturate(1.35-i.open);
                half grime=saturate(spray*(.35+fine*.9)+streaks*.42+corner*.55)*soil;
                albedo=lerp(albedo,albedo*.42+half3(.045,.037,.027),grime*.85);
                albedo=lerp(albedo,half3(.30,.27,.225),dust*soil*lerp(.42,.22,within));
                half rust=smoothstep(.60,.70,fine*.62+broad*.42+spray*.17)*rusts*(1-within);
                albedo=lerp(albedo,lerp(half3(.05,.024,.014),half3(.27,.105,.04),broad),rust);
                gloss*=(1-.6*grime)*(1-.5*dust*soil)*(1-.9*rust);
                metal*=1-rust;

                half shade=lerp(.22,1,i.open);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                shade*=SampleAmbientOcclusion(screen);
                #endif
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                half lit=sun.distanceAttenuation*sun.shadowAttenuation;
                half3 light=max(OplooShade(n,i.position.xy),half3(.10,.105,.13))*shade*(.72+.28*saturate(n.y*.5+.5))+sun.color*(saturate(dot(n,sun.direction))*lit);
                half shine=lerp(10,230,gloss*gloss);
                half3 glints=sun.color*(pow(saturate(dot(n,normalize(sun.direction+eye))),shine)*gloss*lit);
                // The panels in the cabin ceiling. Outer panels face away from them.
                float3 lamps=float3(0,2.62,clamp(p.z,-1.7,1.7))-p;
                half reach=_Cabin*within*saturate(1.25-length(lamps)*.36);
                half3 warm=half3(1.25,1.06,.78)*reach;
                light+=warm*(saturate(dot(face,normalize(lamps)))*.8+.2)*lerp(.5,1,i.open);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,i.world);
                    half3 from=lamp.color*lamp.distanceAttenuation;
                    light+=from*saturate(dot(n,lamp.direction));
                    glints+=from*(pow(saturate(dot(n,normalize(lamp.direction+eye))),shine)*gloss);
                LIGHT_LOOP_END
                #endif
                half fresnel=pow(1-saturate(dot(n,eye)),5);
                // Inside there is a lit ceiling instead of a sky.
                half3 ray=reflect(-eye,n);
                half3 around=lerp(Sky(ray,gloss),half3(.10,.09,.075)+half3(.45,.38,.27)*saturate(ray.y),within)*shade;
                half3 tint=lerp(half3(1,1,1),albedo*2.1,metal);
                half mirror=lerp(gloss*(.045+.80*fresnel),.62*gloss+.2,metal);
                half3 colour=albedo*light*(1-metal*.75)+around*tint*mirror+glints*tint*lerp(.45,.9,metal);
                colour+=paint*glow;
                return half4(BlendDistanceFog(colour,i.position),1);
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
