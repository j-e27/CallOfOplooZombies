Shader "Oploo/After rain"
{
    Properties { _Clouds ("Noise",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _OplooDusk;
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            struct Input { float3 centre:POSITION; float2 corner:TEXCOORD0; float4 data:TEXCOORD1; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 data:TEXCOORD1;
                float3 world:TEXCOORD2;
                float eye:TEXCOORD3;
            };
            Output Vert(Input v)
            {
                Output o;
                float kind=v.data.z, seed=v.data.w;
                float3 p=v.centre;
                float2 offset=v.corner*v.data.xy;
                float dist=distance(_WorldSpaceCameraPos,p);
                float fade=saturate((84-dist)/45);
                if(kind<.5) p.xz+=offset;
                else
                {
                    if(kind>3.5)
                    {
                        // Height mist drifts slowly across the ground in world space.
                        p.x+=sin(_Time.y*.09+seed*31)*1.3+sin(_Time.y*.031+seed*7)*.9;
                        p.z+=cos(_Time.y*.06+seed*17)*.9;
                        // Wind-aligned mist patches keep their orientation as the viewer turns.
                        float angle=seed*3.14159;
                        p+=float3(cos(angle)*offset.x,offset.y,sin(angle)*offset.x);
                    }
                    else p+=UNITY_MATRIX_V[0].xyz*offset.x+UNITY_MATRIX_V[1].xyz*offset.y;
                }
                o.pos=TransformWorldToHClip(p);
                o.uv=v.corner;
                o.world=p;
                o.data=float4(kind,seed,fade,dist);
                o.eye=-TransformWorldToView(p).z;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv;
                float k=i.data.x,s=i.data.y,t=_Time.y;
                float r=dot(p,p);
                float dusk=i.data.z*_OplooDusk;
                half3 col;
                float alpha;
                if(k<.5)
                {
                    float2 uv=i.world.xz*.19+s;
                    float a=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
                    float b=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*4).r;
                    float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                    float glint=pow(saturate(1-eye.y),3);
                    float streak=pow(saturate(1-abs(p.x+.15*sin(p.y*18)+b*.42-.28)),8);
                    col=lerp(half3(.019,.024,.034),half3(.18,.27,.39),glint);
                    col+=half3(.78,.32,.073)*glint*streak*(.32+b);
                    alpha=.8*smoothstep(.04,.23,.36+.98*a+.34*b-r-.33)*dusk;
                    return half4(col*alpha,alpha);
                }
                float2 screenUV=GetNormalizedScreenSpaceUV(i.pos);
                float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                float soft=saturate((sceneEye-i.eye)/(k<3.5?.38:.95));
                if(k<3.5)
                {
                    col=lerp(half3(1.6,.64,.15),half3(.2,.52,1.3),step(.7,s));
                    alpha=pow(saturate(1-sqrt(r)),3)*.51*soft*dusk;
                    return half4(col*alpha,0);
                }
                // Height mist cards: slow world-space noise drift, distance and depth fade.
                float2 muv=i.world.xz*float2(.045,.085)+float2(t*.018+s*7.0,s*3.0);
                float n=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,muv).r;
                float m2=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,muv*2.3+float2(-t*.011,.37)).r;
                half3 tint=lerp(half3(.19,.24,.32),half3(.44,.52,.62),n*.7+m2*.4);
                float shape=saturate(1.0-abs(p.x)); shape*=shape;
                shape*=saturate(1.0-p.y*p.y);
                float fadeNear=smoothstep(2.5,9.0,i.data.w);
                float fadeFar=saturate((78-i.data.w)/34);
                alpha=.44*smoothstep(.12,.78,n*.62+m2*.52)*shape*fadeNear*fadeFar*soft*dusk;
                return half4(tint*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
