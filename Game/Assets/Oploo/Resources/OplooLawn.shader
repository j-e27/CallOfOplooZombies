// Single blades of grass around the player. Each blade is stored at its root and grows here,
// so it can bend in the wind and shrink into the lawn texture with distance.
Shader "Oploo/Lawn" {
Properties {
    [MainTexture] _BaseMap ("Lawn",2D)="white"{}
    [MainColor] _BaseColor ("Tint",Color)=(1,1,1,1)
    _Noise ("Growth pattern",2D)="gray"{}
    _Mask ("Where grass grows",2D)="black"{}
    _Reach ("Reach, dense reach, share of blades beyond it, mask size (m)",Vector)=(22,6,.186,64)
}
SubShader {
    Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
    Pass {
        Tags { "LightMode"="UniversalForward" }
        Cull Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 3.0
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
        #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
        #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
        #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
        TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float4 _Reach;
        CBUFFER_END

        // Heaps of mussenvoer (x, z, radius), set by FeedPile.cs. The grass under them lies flat.
        float4 _OplooFlat[8];

        // blade: lean x, height, lean z, a random number that also decides how far it is drawn.
        // uv: side of the blade and how far along it.
        struct A {float3 root:POSITION;float4 blade:TANGENT;float2 uv:TEXCOORD0;};
        struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;half3 colour:TEXCOORD1;half3 normal:TEXCOORD2;};
        V Vert(A i) {
            V o;
            float3 root=TransformObjectToWorld(i.root);
            float away=distance(root.xz,_WorldSpaceCameraPos.xz);
            // Fewer and wider blades further out, and none beyond the reach.
            float keep=lerp(1.12,_Reach.z,saturate((away-2.5)/(_Reach.y-2.5)));
            float thin=saturate((away-_Reach.y)/(_Reach.x-_Reach.y));
            float grow=saturate((keep-i.blade.w)*9+step(i.blade.w,_Reach.z))*(1-thin*thin);
            // Zero is bare. Every step above one is two millimetres of turf under the blades, see Lawn.cs.
            float ground=round(SAMPLE_TEXTURE2D_LOD(_Mask,sampler_Mask,root.xz/_Reach.w,0).r*255);
            grow*=step(.5,ground);
            root.y+=max(0,ground-1)*.002;
            // Dry areas are thinner and shorter, with uneven islands that still stand.
            half moisture=SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,root.xz*.063,2).r;
            half clump=SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,root.zx*.21,2).r;
            half straw=smoothstep(.32,.85,moisture*.62+clump*.38+.085);
            grow*=lerp(1.13,.53,straw);
            for(int k=0;k<8;k++)
                grow*=lerp(1,smoothstep(.75,1.15,distance(root.xz,_OplooFlat[k].xy)/max(_OplooFlat[k].z,.01)),_OplooFlat[k].w);
            float along=i.uv.y,tall=i.blade.y*grow;
            float t=_Time.y;
            float gust=sin(t*1.15+root.x*.55+root.z*.41)*.6+sin(t*2.9+root.x*1.7-root.z*1.3)*.25;
            float2 lean=i.blade.xz+gust*float2(.17,.11);
            float2 side=normalize(float2(-i.blade.z,i.blade.x)+1e-4);
            float width=(.0050+.0015*away)*(1-along*.92)*step(.001,grow);
            float3 p=root;
            p.xz+=side*(i.uv.x*width)+lean*(tall*along*along);
            p.y+=tall*along*(1-.18*along*dot(lean,lean));
            o.world=p;
            o.position=TransformWorldToHClip(p);
            o.normal=normalize(half3(side.x*i.uv.x*.5-lean.x*.25,1,side.y*i.uv.x*.5-lean.y*.25));
            // The colour of the lawn texture around the root, darker down in the grass.
            half3 lawn=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,root.xz*.5*_BaseMap_ST.xy,5).rgb*_BaseColor.rgb;
            float dry=frac(i.blade.w*61.7);
            lawn*=lerp(half3(.92,.90,.72),half3(1.18,1.10,.92),dry);
            lawn*=lerp(half3(.86,.88,.74),half3(1.30,1.10,.82),straw);
            lawn=lerp(lawn,half3(.30,.24,.12),step(.986-.13*straw,dry)*.65);
            o.colour=lawn*lerp(.42,1.5,along);
            return o;
        }
        half4 Frag(V i):SV_Target {
            half3 n=normalize(i.normal);
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
            half3 light=OplooShade(n,i.position.xy);
            half3 toEye=GetWorldSpaceNormalizeViewDir(i.world);
            // Sun behind the grass shines through the blades.
            half through=pow(saturate(dot(-toEye,sun.direction)),4)*.5;
            light+=sun.color*(sun.shadowAttenuation*sun.distanceAttenuation*(saturate(dot(n,sun.direction))+through));
            #if defined(_ADDITIONAL_LIGHTS)
            InputData inputData=(InputData)0;
            inputData.positionWS=i.world;
            inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.position);
            uint count=GetAdditionalLightsCount();
            LIGHT_LOOP_BEGIN(count)
                Light lamp=GetAdditionalPerObjectLight(lightIndex,i.world);
                light+=lamp.color*(lamp.distanceAttenuation*saturate(dot(n,lamp.direction)*.8+.2));
            LIGHT_LOOP_END
            #endif
            return half4(BlendDistanceFog(i.colour*light,i.position),1);
        }
        ENDHLSL
    }
}
}
