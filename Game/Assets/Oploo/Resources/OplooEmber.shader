Shader "Oploo/Embers"
{
    // Additive fire embers, sparks and night fireflies. One dynamic mesh, billboarded on the CPU
    // (Aftermath.Animate); UV1.x = kind (0 ember, 1 firefly, 2 spark), vertex alpha = brightness.
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; half4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; float eye:TEXCOORD2; float bright:TEXCOORD3; };
            Output Vert(Input v)
            {
                Output o;
                float3 p=v.position.xyz;
                o.pos=TransformObjectToHClip(p);
                o.uv=v.uv;
                o.data=v.data;
                o.eye=-TransformWorldToView(p).z;
                o.bright=v.color.a;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv;
                float r=dot(p,p);
                float kind=i.data.x;
                half3 col;
                float a;
                if(kind<.5)
                {
                    // Ember: hot orange core, dull red halo.
                    float core=exp(-r*7.0);
                    float halo=exp(-r*2.0)*.28;
                    col=lerp(half3(1.5,.25,.02),half3(3.1,1.35,.34),core);
                    a=core+halo;
                }
                else if(kind<1.5)
                {
                    // Firefly: yellow-green core with a soft lime halo.
                    float core=exp(-r*10.0);
                    float halo=exp(-r*2.6)*.26;
                    col=lerp(half3(.5,.9,.14),half3(1.35,2.05,.5),core);
                    a=core+halo;
                }
                else
                {
                    // Spark: tight white-gold streak.
                    float core=exp(-r*16.0);
                    col=half3(3.6,2.2,.72);
                    a=core;
                }
                a*=saturate(1.0-r)*i.bright;
                float2 screenUV=GetNormalizedScreenSpaceUV(i.pos);
                float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                a*=saturate((sceneEye-i.eye)/.5);
                return half4(col*a,0);
            }
            ENDHLSL
        }
    }
}
