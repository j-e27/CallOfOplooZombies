Shader "Oploo/Wreck finish" {
    Properties {
        _Colour ("Paint", Color) = (0.3,0.32,0.35,1)
        _Rust ("Rust on the paint", Range(0,1)) = 0.7
        _Seed ("Seed", Float) = 0
        _Burnt ("Burnt front", Range(0,1)) = 0
        _Clouds ("Noise",2D) = "gray" {}
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Colour;
        half _Rust;
        float _Seed;
        half _Burnt;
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
            float _OplooDusk,_OplooPlain;

            // The materials of a car in the order of the slots in VillageLook.cs: linear colour and sheen,
            // then metal, glass, dirt and rust.
            static const half4 Colours[8]={
                half4(0,0,0,0.82),
                half4(0.00155,0.00201,0.00255,1),
                half4(0.00394,0.00412,0.0045,0.32),
                half4(0.0017,0.0017,0.00186,0.1),
                half4(0.34239,0.35469,0.36725,0.9),
                half4(0.27384,0.26327,0.18732,0.9),
                half4(0.09463,0.00271,0.00193,0.85),
                half4(0.477,0.17064,0.00232,0.3)};
            static const half4 Surfaces[8]={
                half4(0,0,0.62,0),
                half4(0,1,0.55,0),
                half4(0,0,0.5,0.25),
                half4(0,0,0.5,0),
                half4(1,0,0.35,0.2),
                half4(0,0,0.6,0.15),
                half4(0,0.8,0.5,0),
                half4(0,0,0.7,0)};

            struct VertOut { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2; nointerpolation float part:TEXCOORD3; };

            VertOut Vert(float3 p:POSITION,float3 n:NORMAL,float part:TEXCOORD0) {
                VertOut o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.local=p;
                o.part=part;
                return o;
            }
            half Noise(float2 uv) {
                return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            }
            // Same sky as Oploo/Village sky, over the street and a dark rim of trees and roofs.
            half3 Sky(half3 ray,half gloss) {
                half h=saturate(ray.y);
                half dusk=saturate(_OplooDusk);
                UNITY_BRANCH
                if(_OplooPlain>1.5) return unity_FogColor.rgb*smoothstep(-.1,.5,ray.y);
                half3 sky=lerp(OplooDaySky(ray,unity_FogColor.rgb),OplooNightSky(ray,unity_FogColor.rgb),dusk);
                float2 uv=ray.xz*float2(.086,.155)/(h+.032)+float2(_Time.y*.00075,0);
                half cover=smoothstep(.16-.13*dusk,.66-.16*dusk,Noise(uv))*smoothstep(.02,.23,h);
                sky=lerp(sky,lerp(OplooDayCloud(ray),OplooNightCloud(ray,.5),dusk),lerp(.8,.9,dusk)*cover);
                half3 rim=unity_FogColor.rgb*lerp(half3(.26,.28,.24),half3(.17,.18,.17),dusk);
                half3 road=SampleSH(half3(0,1,0))*.13;
                half blur=lerp(.35,.05,gloss);
                sky=lerp(rim,sky,smoothstep(.17-blur,.17+blur,ray.y));
                return lerp(road,sky,smoothstep(-.03-blur*.5,.02+blur*.3,ray.y));
            }
            half4 Frag(VertOut i):SV_Target {
                int part=(int)(i.part+.5);
                half3 paint=part==0?_Colour.rgb:Colours[part].rgb;
                half sheen0=Colours[part].a,metal=Surfaces[part].x,glass=Surfaces[part].y,soil=Surfaces[part].z;
                half rusty=part==0?_Rust:Surfaces[part].w;
                half3 n=normalize(i.normal);
                half3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float3 p=i.world;
                float s=_Seed;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                half lit=sun.distanceAttenuation*sun.shadowAttenuation;
                float2 screen=GetNormalizedScreenSpaceUV(i.position);
                half g1=Noise(p.xz*.19+s*1.7);
                half g2=Noise(p.xz*.74+p.y*.31+s*.6);
                half g3=Noise(p.xy*.83+p.z*.41+s*1.3);
                half low=saturate(1-i.local.y/.82);
                half splash=(1-smoothstep(.08,.45,i.local.y))*smoothstep(.27,.44,g2*.68+g3*.52);
                half grime=saturate(splash*1.5+low*.35+(g1-.25)*.55)*soil;

                half3 albedo=paint*(.88+.26*g1);
                albedo=lerp(albedo,albedo*.46+half3(.05,.042,.032),grime*.9);
                half dust=saturate(n.y)*saturate(g3*1.7-.16)*soil*.5;
                albedo=lerp(albedo,half3(.33,.30,.255),dust);
                half gloss=sheen0;
                half rust=smoothstep(.34-.11*rusty,.5-.12*rusty,g2*.64+g3*.54)*rusty*saturate(low*1.1+.28)*(1-glass);
                albedo=lerp(albedo,lerp(half3(.055,.026,.015),half3(.30,.12,.045),g1),rust);
                gloss=lerp(gloss,.08,rust);

                // Narrow light guides in dark housings. These are unpowered.
                if(part==5 || part==6)
                {
                    half band=abs(i.local.y-(part==5?.64:.81)-.09*abs(i.local.x));
                    albedo*=.23+.82*(1-smoothstep(.011,.024,band));
                }
                if(part==1)
                {
                    float2 d=float2(i.local.x-.27*sin(s),i.local.y-1.16);
                    float radius=length(d);
                    float angle=atan2(d.y,d.x);
                    float crack=abs(sin(5*angle+.45*sin(radius*43+s)));
                    float fracture=1-smoothstep(.01,.012+fwidth(crack),crack);
                    albedo+=fracture*.23*(1-smoothstep(.04,.26,radius))*step(.35,i.local.z);
                }
                if(part==0)
                {
                    float scrape=abs(i.local.y-.69+.11*i.local.z+.006*sin(41*i.local.z+s));
                    float bare=(1-smoothstep(.002,.012,scrape))*smoothstep(.72,.83,abs(i.local.x));
                    albedo=lerp(albedo,half3(.34,.32,.28),bare*saturate(.9-abs(i.local.z))*.88);
                }

                // The engine fire blisters and blackens the bonnet and the front wings.
                half scorch=_Burnt*smoothstep(.75,1.5,i.local.z+g2*.9-.45+(i.local.y-.8)*.35)*smoothstep(.45,.85,i.local.y+g3*.3);
                albedo=lerp(albedo,lerp(half3(.012,.011,.011),half3(.17,.155,.14),smoothstep(.45,.62,g3)),scorch*.94);
                gloss=lerp(gloss,.05,scorch);
                half sheen=sheen0*(1-.92*scorch)*(1-.75*grime)*(1-rust);

                half3 ambient=OplooShade(n,i.position.xy);
                half shade=1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                shade=SampleAmbientOcclusion(screen);
                #endif
                half3 light=ambient*shade*(.68+.32*saturate(n.y*.5+.5))+sun.color*saturate(dot(n,sun.direction)*.82+.18)*lit;
                half3 halfDir=normalize(sun.direction+eye);
                half ndh=saturate(dot(n,halfDir));
                half fres=pow(1-saturate(dot(n,eye)),5);
                half3 env=Sky(reflect(-eye,n),gloss)*shade;
                half3 glints=0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=p;
                inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,p);
                    half3 reach=lamp.color*lamp.distanceAttenuation;
                    light+=reach*saturate(dot(n,lamp.direction));
                    glints+=reach*pow(saturate(dot(n,normalize(lamp.direction+eye))),lerp(10,220,gloss))*gloss;
                LIGHT_LOOP_END
                #endif
                half3 col;
                if(glass>.01) {
                    // Grimy glazing: dark body, sky at grazing angles, dust film on top.
                    half film=saturate((g2-.24)*1.5+(g3-.26)*.9+(1-smoothstep(.06,.4,i.local.y))*.35)*soil;
                    half mirror=saturate(lerp(.12,.94,fres)*max(sheen0,.45));
                    col=lerp(paint*ambient*2.2,env,mirror);
                    col+=sun.color*pow(ndh,lerp(30,240,sheen0))*(.55+.9*sheen0)*lit;
                    col+=glints;
                    col=lerp(col,half3(.31,.28,.235)*light,film*.42);
                }
                else {
                    half3 diffuse=albedo*light*(1-metal*.82);
                    half spec=pow(ndh,lerp(10,190,gloss))*(.18+.85*gloss)*lit;
                    half coat=saturate(sheen*(.045+.955*fres));
                    half3 tint=lerp(half3(1,1,1),albedo*2.7,metal);
                    col=diffuse+env*(coat*(1-metal)+metal*.62*(1-scorch))*tint+glints*tint*.6+sun.color*spec*(1-metal*.45);
                    col+=albedo*metal*.06*sun.color*lit;
                }
                // Smoked lamp housings, full-width light bars and swept outer signatures.
                if(abs(i.local.z)>1.65 && abs(n.z)>.45 && part!=7)
                {
                    float edge=smoothstep(.52,.86,abs(i.local.x));
                    bool nose=i.local.z>0;
                    float barHeight=nose?.686+.062*edge:.835+.048*edge;
                    float d=abs(i.local.y-barHeight);
                    float aa=max(.002,fwidth(i.local.y));
                    float strip=1-smoothstep(.013,.013+aa,d);
                    if(part==5 || part==6 || d<.049) col*=half3(.19,.23,.29);
                    col+=strip*(nose?half3(.64,.82,1):half3(.92,.032,.009))*(.44+.4*edge)*(1-scorch);
                }
                col=BlendDistanceFog(col,i.position);
                return half4(col,1);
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
