// Adds the sunlight that bounces off streets and walls to the finished picture, before water, glass
// and smoke. Bounce.cs works out how much of it there is around every point of the village.
Shader "Oploo/Bounce"
{
    Properties
    {
        [NoScaleOffset] _Light ("Light from all sides",3D)="black" {}
        [NoScaleOffset] _Lean ("Side it mostly comes from",3D)="black" {}
        _Corner ("Lowest corner",Vector)=(0,0,0,0)
        _Size ("Size",Vector)=(1,1,1,0)
        _Strength ("Strength",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-400" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            // What is there already, times one plus the share that comes on top. So the colour of every
            // surface is known without drawing it again.
            Blend DstColor One, Zero One
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Corner;
                float4 _Size;
                float _Strength;
            CBUFFER_END
            TEXTURE3D(_Light);
            TEXTURE3D(_Lean);
            float4 Vert(float3 p:POSITION):SV_POSITION { return float4(p.xy,UNITY_NEAR_CLIP_VALUE,1); }
            half4 Frag(float4 position:SV_POSITION):SV_Target
            {
                float2 screen=GetNormalizedScreenSpaceUV(position);
                float depth=SampleSceneDepth(screen);
                float3 world=ComputeWorldSpacePosition(screen,depth,UNITY_MATRIX_I_VP);
                float3 across=ddx_fine(world),down=ddy_fine(world);
                #if UNITY_REVERSED_Z
                if(depth<=0) discard;
                #else
                if(depth>=1) discard;
                #endif
                float away=distance(world,_WorldSpaceCameraPos);
                float3 n=normalize(cross(down,across)+1e-12);
                n*=dot(n,world-_WorldSpaceCameraPos)>0?-1:1;
                // On the outline of something the direction is not known.
                float sure=saturate(2-(length(across)+length(down))/(.02*away+.02));
                // Just in front of the surface, so that a wall does not get the light of its other side.
                float3 at=(world+n*(sure*.9)-_Corner.xyz)/_Size.xyz;
                float3 rim=min(at,1-at)*_Size.xyz;
                // The edges of the grid, except at the ground.
                float inside=saturate(min(rim.x,rim.z)*.25)*saturate((1-at.y)*_Size.y*.5);
                if(inside<=0) discard;
                half3 light=SAMPLE_TEXTURE3D_LOD(_Light,sampler_LinearClamp,at,0).rgb;
                half3 lean=SAMPLE_TEXTURE3D_LOD(_Lean,sampler_LinearClamp,at,0).xyz;
                half strength=dot(light,half3(.2126,.7152,.0722));
                light*=max(0,1+sure*dot(lean,n)/max(strength,1e-4));
                light*=_MainLightColor.rgb*(_Strength*inside);
                // The light that is there already: the sky, and the sun where it shines.
                half shade=1;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float4 spot=TransformWorldToShadowCoord(world+n*.06,false);
                shade=MainLightRealtimeShadow(spot);
                #endif
                half3 already=SampleSH(n)+_MainLightColor.rgb*(saturate(dot(n,_MainLightPosition.xyz))*shade);
                half3 share=light/max(already,.05);
                // Fog lies in front of it.
                float clear=saturate(LinearEyeDepth(depth,_ZBufferParams)*unity_FogParams.z+unity_FogParams.w);
                return half4(min(share,.9)*clear,0);
            }
            ENDHLSL
        }
    }
}
