Shader "Oploo/After rain"
{
    Properties { _Clouds ("Noise",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Premultiplied alpha: smoke, flame, glow and mist share one pass.
            // Smoke / mist / glows return (rgb*a, a); flame and glow sprites return (rgb*a, 0)
            // so they add without occluding the smoke behind them.
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _OplooDusk;
            float _OplooFire;   // 0..1 pooled fire flicker, set by Rainfall.Animate
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            struct Input { float3 centre:POSITION; float2 corner:TEXCOORD0; float4 data:TEXCOORD1; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 data:TEXCOORD1;
                float3 world:TEXCOORD2;
                float eye:TEXCOORD3;
                float age:TEXCOORD4;
            };
            Output Vert(Input v)
            {
                Output o;
                float kind=v.data.z, seed=v.data.w;
                float3 p=v.centre;
                float2 offset=v.corner*v.data.xy;
                float dist=distance(_WorldSpaceCameraPos,p);
                float fade=saturate((84-dist)/45);
                float age=0;
                if(kind<.5) p.xz+=offset;
                else
                {
                    if(kind<1.5)
                    {
                        age=frac(seed+.14*_Time.y);
                        p+=float3(age*age*3,age*6.3,age*.7);
                        offset*=.5+age*1.6;
                        fade*=sin(age*3.14159)*smoothstep(1,4,dist);
                    }
                    if(kind>1.5 && kind<2.5)
                    {
                        offset.y*=.94+.14*sin(9*_Time.y+seed*25);
                        offset.x+=offset.y*.17*sin(7*_Time.y+seed*31+offset.y*2.1);
                    }
                    if(kind>3.5)
                    {
                        // Height mist drifts slowly across the ground in world space.
                        p.x+=sin(_Time.y*.09+seed*31)*1.3+sin(_Time.y*.031+seed*7)*.9;
                        p.z+=cos(_Time.y*.06+seed*17)*.9;
                    }
                    p+=UNITY_MATRIX_V[0].xyz*offset.x+UNITY_MATRIX_V[1].xyz*offset.y;
                }
                o.pos=TransformWorldToHClip(p);
                o.uv=v.corner;
                o.world=p;
                o.data=float4(kind,seed,fade,dist);
                o.eye=-TransformWorldToView(p).z;
                o.age=age;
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
                // Soft particles: fade against the opaque scene depth so smoke, flame,
                // glow sprites and mist never cut a hard line into roofs, walls or ground.
                float2 screenUV=GetNormalizedScreenSpaceUV(i.pos);
                float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                float softRange = k < 1.5 ? 0.55 : (k < 2.5 ? 0.32 : (k < 3.5 ? 0.38 : 0.95));
                float soft=saturate((sceneEye-i.eye)/softRange);
                if(k<2.5)
                {
                    float fire=step(1.5,k);
                    float2 uv=p*.32+float2(s,-t*lerp(.055,.65,fire));
                    float n=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
                    float m=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*2.7).r;
                    if(k<1.5)
                    {
                        // Lit smoke plume: cool grey column with a warm base driven by the
                        // pooled fire light flicker (_OplooFire), fading as it rises.
                        col=lerp(half3(.023,.026,.037),half3(.17,.135,.117),n);
                        float heat=saturate(1-i.age*1.35);
                        heat*=heat*(.25+.75*_OplooFire);
                        col=lerp(col,half3(.78,.31,.10)*(.34+.72*n),heat*.9);
                        alpha=saturate(1-r)*saturate(.07+n*.52+m*.31)*saturate(.72+.55*i.age)*soft*dusk;
                        return half4(col*alpha,alpha);
                    }
                    // Flame: two scrolling noise layers (tongues + licks), a base heat mask and
                    // a blackbody ramp; additive, coupled to the pool-light flicker.
                    float h=p.y*.5+.5;
                    float2 fuv=float2(p.x*.42+s*5.3,-t*1.25+h*1.55+s);
                    float n1=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,fuv*.55).r;
                    float n2=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,fuv*float2(1.8,2.4)+float2(.21*t,-t*.72)).r;
                    float n3=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,float2(p.x*1.7+s*2.1,h*.9-t*2.15)).r;
                    float width=lerp(.72,.13,pow(saturate(h),.85));
                    float sway=(n1-.5)*.9*h+.08*sin(t*6.0+s*17+h*3.0)*h;
                    float d=abs(p.x+sway)/width;
                    float body=saturate(1.0-d-h*.42);
                    float lick=saturate(body+(n2-.5)*.85*body);
                    float f=saturate(lick*1.55-.12+(n2-.5)*.45);
                    half3 hot=lerp(half3(5.4,2.9,.8),half3(3.3,.88,.1),saturate(h*1.5));
                    hot=lerp(hot,half3(1.0,.08,.012),saturate((h-.42)*1.9));
                    hot*=.7+.72*n3;
                    float fa=smoothstep(.08,.52,f)*saturate(1.0-r*.9)*saturate(1.3-h*1.15);
                    fa*=(.68+.72*_OplooFire)*soft*dusk;
                    return half4(hot*fa,0);
                }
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
