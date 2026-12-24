Shader "Oploo/Wreck finish" {
    Properties {
        _Colour ("Paint", Color) = (0.3,0.32,0.35,1)
        _Sheen ("Sheen", Range(0,1)) = 0.75
        _Metal ("Metal", Range(0,1)) = 0
        _Glass ("Glass", Range(0,1)) = 0
        _Dirt ("Grime", Range(0,1)) = 0.55
        _Rust ("Rust", Range(0,1)) = 0.5
        _Seed ("Seed", Float) = 0
        _Burnt ("Burnt front", Range(0,1)) = 0
        _Clouds ("Noise",2D) = "gray" {}
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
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

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
            half4 _Colour;
            half _Sheen;
            half _Metal;
            half _Glass;
            half _Dirt;
            half _Rust;
            float _Seed;
            half _Burnt;
            CBUFFER_END
            float _OplooDusk;

            struct VertOut { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2; };

            VertOut Vert(float3 p:POSITION,float3 n:NORMAL) {
                VertOut o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.local=p;
                return o;
            }
            half Noise(float2 uv) {
                return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            }
            // Same sky as Oploo/Village sky, over the street and a dark rim of trees and roofs.
            half3 Sky(half3 ray,half gloss) {
                half h=saturate(ray.y);
                half dusk=saturate(_OplooDusk);
                half3 zenith=lerp(half3(.083,.254,.55),half3(.023,.036,.105),dusk);
                half3 sky=lerp(unity_FogColor.rgb,zenith,smoothstep(0,.82,pow(h,.65)));
                sky+=dusk*half3(.39,.097,.012)*smoothstep(0,.055,h)*(1-smoothstep(.055,.245,h))*saturate(.51+.49*ray.x);
                float2 uv=ray.xz*float2(.086,.155)/(h+.032)+float2(_Time.y*.00075,0);
                half cover=smoothstep(.16-.13*dusk,.66-.16*dusk,Noise(uv))*smoothstep(.02,.23,h);
                sky=lerp(sky,lerp(half3(.86,.91,.98),half3(.152,.163,.208),dusk),.72*cover);
                half3 rim=unity_FogColor.rgb*lerp(half3(.26,.28,.24),half3(.17,.18,.17),dusk);
                half3 road=SampleSH(half3(0,1,0))*.13;
                half blur=lerp(.35,.05,gloss);
                sky=lerp(rim,sky,smoothstep(.17-blur,.17+blur,ray.y));
                return lerp(road,sky,smoothstep(-.03-blur*.5,.02+blur*.3,ray.y));
            }
            half4 Frag(VertOut i):SV_Target {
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
                half grime=saturate(splash*1.5+low*.35+(g1-.25)*.55)*_Dirt;

                half3 albedo=_Colour.rgb*(.88+.26*g1);
                albedo=lerp(albedo,albedo*.46+half3(.05,.042,.032),grime*.9);
                half dust=saturate(n.y)*saturate(g3*1.7-.16)*_Dirt*.5;
                albedo=lerp(albedo,half3(.33,.30,.255),dust);
                half gloss=_Sheen;
                half rust=smoothstep(.34-.11*_Rust,.5-.12*_Rust,g2*.64+g3*.54)*_Rust*saturate(low*1.1+.28)*(1-_Glass);
                albedo=lerp(albedo,lerp(half3(.055,.026,.015),half3(.30,.12,.045),g1),rust);
                gloss=lerp(gloss,.08,rust);

                // The engine fire blisters and blackens the bonnet and the front wings.
                half scorch=_Burnt*smoothstep(.75,1.5,i.local.z+g2*.9-.45+(i.local.y-.8)*.35)*smoothstep(.45,.85,i.local.y+g3*.3);
                albedo=lerp(albedo,lerp(half3(.012,.011,.011),half3(.17,.155,.14),smoothstep(.45,.62,g3)),scorch*.94);
                gloss=lerp(gloss,.05,scorch);
                half sheen=_Sheen*(1-.92*scorch)*(1-.75*grime)*(1-rust);

                half3 ambient=SampleSH(n);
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
                if(_Glass>.01) {
                    // Grimy glazing: dark body, sky at grazing angles, dust film on top.
                    half film=saturate((g2-.24)*1.5+(g3-.26)*.9+(1-smoothstep(.06,.4,i.local.y))*.35)*_Dirt;
                    half mirror=saturate(lerp(.12,.94,fres)*max(_Sheen,.45));
                    col=lerp(_Colour.rgb*ambient*2.2,env,mirror);
                    col+=sun.color*pow(ndh,lerp(30,240,_Sheen))*(.55+.9*_Sheen)*lit;
                    col+=glints;
                    col=lerp(col,half3(.31,.28,.235)*light,film*.42);
                }
                else {
                    half3 diffuse=albedo*light*(1-_Metal*.82);
                    half spec=pow(ndh,lerp(10,190,gloss))*(.18+.85*gloss)*lit;
                    half coat=saturate(sheen*(.045+.955*fres));
                    half3 tint=lerp(half3(1,1,1),albedo*2.7,_Metal);
                    col=diffuse+env*(coat*(1-_Metal)+_Metal*.62*(1-scorch))*tint+glints*tint*.6+sun.color*spec*(1-_Metal*.45);
                    col+=albedo*_Metal*.06*sun.color*lit;
                }
                col=BlendDistanceFog(col,i.position);
                return half4(col,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
