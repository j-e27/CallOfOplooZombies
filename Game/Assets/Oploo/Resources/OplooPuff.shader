Shader "Oploo/Puff"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Alpha ("Alpha", Float) = 1
        _Soft ("Soft Fade", Float) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            // Premultiplied alpha billboards for smoke, dust and blood mist, with an optional
            // scene-depth soft fade so puffs never cut a hard line into walls or the floor.
            // With _Soft = 0 it doubles as the decal / blood-pool shader (alpha only, no lighting).
            Name "Puff"
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                float _Alpha;
                float _Soft;
            CBUFFER_END
            struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; float eye:TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                float3 world=TransformObjectToWorld(v.position.xyz);
                o.position=TransformWorldToHClip(world);
                o.uv=v.uv;
                o.color=v.color;
                o.eye=-TransformWorldToView(world).z;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                half3 rgb=tex.rgb*_Tint.rgb*i.color.rgb;
                float a=tex.a*_Tint.a*i.color.a*_Alpha;
                if(_Soft>0.00001)
                {
                    float2 screenUV=GetNormalizedScreenSpaceUV(i.position);
                    float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                    a*=saturate((sceneEye-i.eye)/_Soft);
                }
                return half4(rgb*a,a);
            }
            ENDHLSL
        }
    }
}
