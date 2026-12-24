Shader "Oploo/Street glazing"
{
    Properties { _Clouds ("Cloud cover", 2D) = "gray" {} _Blinds ("Venetian blinds", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Blinds;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            float _OplooDusk;
            struct Varyings
            {
                float4 position:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float4 pane:TEXCOORD2;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float4 pane:TEXCOORD0)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.pane=pane;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float3 right=cross(float3(0,1,0),i.normal);
                float facing=saturate(dot(eye,i.normal));
                float2 uv=i.pane.xy, size=i.pane.zw;
                float2 offset=(uv-.5)*size;
                float3 centre=i.world-right*offset.x-float3(0,offset.y,0);
                float seed=frac(dot(centre,float3(.71,.32,.27)));
                // Project the view onto pleated linen 14 cm behind the closed glass.
                float2 cloth=uv-.14*float2(dot(eye,right),eye.y)/(max(.2,facing)*size);
                float gather=sin(saturate(cloth.y)*3.14159);
                float x=cloth.x+.013*sin(5*cloth.y+seed*9);
                float gap=abs(x-.47)-(.07+.24*seed+.07*gather);
                float phase=x*size.x*51+seed*31+1.4*sin(x*18+cloth.y*2)+gather*(x-.5)*5;
                float fold=.72+.16*cos(phase)+.055*cos(phase*2.15);
                float curtain=smoothstep(-.006,.006,gap);
                float3 linen=lerp(float3(.13,.105,.079),float3(.078,.095,.102),seed);
                float3 room=lerp(float3(.009,.015,.018),linen*fold,curtain);
                // Closed slats, 35 mm apart and 3 cm behind the glass.
                float drop=offset.y-.03*eye.y/max(.2,facing);
                float slat=frac(drop/.035);
                float fine=saturate(1.6-fwidth(drop)/.0175);
                float shade=lerp(.72,.5+.5*slat-.38*smoothstep(.9,1,slat),fine);
                room=lerp(room,float3(.27,.215,.135)*shade,_Blinds);
                room*=.5+.5*smoothstep(.04,.78,cloth.y);
                float2 edge=min(uv,1-uv)*size;
                room*=lerp(.24,1,smoothstep(.08,.2,min(edge.x,edge.y)));
                room*=lerp(1,.065,_OplooDusk);

                // Approximate the village sky with its cloud field and dusk transition.
                float3 ray=reflect(-eye,i.normal);
                float h=saturate(ray.y);
                float2 skyUV=ray.xz*float2(.086,.155)/(h+.032)+float2(_Time.y*.00075,0);
                float cloud=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,skyUV).r;
                float3 sky=lerp(float3(.35,.52,.69),float3(.083,.254,.55),h);
                sky=lerp(sky,float3(.86,.91,.98),.72*smoothstep(.16,.66,cloud));
                sky*=lerp(1,.095,_OplooDusk);
                float3 env=lerp(float3(.035,.044,.038)*(1-.9*_OplooDusk),sky,smoothstep(.015,.23,h));
                float3 colour=lerp(room,env,.19+.76*pow(1-facing,5));
                float streak=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,offset*float2(1.3,.09)+seed).r;
                float dust=(.018+.12*(1-smoothstep(.08,.26,edge.y)))*streak;
                colour=lerp(colour,float3(.21,.19,.15)*(1-.93*_OplooDusk),dust);
                return half4(BlendDistanceFog(colour,i.position),1);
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
