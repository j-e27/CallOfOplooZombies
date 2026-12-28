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
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _OplooDusk, _OplooRain, _OplooGrid;
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            #include "Assets/Oploo/OplooMirror.hlsl"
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
                // Mist without size is never drawn.
                if(kind>3.5 && _OplooPlain>1.5) offset=0;
                float dist=distance(_WorldSpaceCameraPos,p);
                float fade=saturate((84-dist)/45);
                if(kind<.5) p.xz+=offset;
                else if(kind<1.5)
                {
                    float fall=frac(seed*137+_Time.y*(.83+seed*.24));
                    p.y=.13+7*(1-fall)+offset.y;
                    p.x+=.68*(fall-.5)-.097*offset.y;
                    p+=UNITY_MATRIX_V[0].xyz*offset.x;
                    fade*=smoothstep(.2,.65,p.y)*(1-smoothstep(12,26,dist));
                }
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
                if(k>.5 && k<1.5) dusk*=_OplooRain;
                if(k>2.5 && k<3.5) dusk*=_OplooGrid;
                half3 col;
                float alpha;
                if(k<.5)
                {
                    float2 uv=i.world.xz*.19+s;
                    float a=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
                    float b=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*4).r;
                    float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                    // Expand a short-lived ripple per patch. Both sky colour and
                    // the reflected garden lamp follow the viewing direction.
                    float age=frac(t*1.35+s*23);
                    float2 delta=p-.38*sin(float2(37,71)*(s+floor(t*1.35+s*23)));
                    float radius=length(delta);
                    float ripple=sin((radius-age*.46)*83)*(1-age)
                        *saturate(1-abs(radius-age*.46)*14);
                    float3 normal=normalize(float3((b-.5)*.03+ripple*.05,1,(a-.5)*.03));
                    float3 ray=reflect(-eye,normal);
                    ray=normalize(float3(ray.x,abs(ray.y)+.004,ray.z));
                    // Seen from above a puddle is dark, wet ground. Further away it mirrors the street.
                    float fresnel=lerp(.05,1,pow(saturate(1-dot(eye,normal)),4));
                    float depth=.98*a+.34*b-r;
                    float film=smoothstep(.09,.16,depth);
                    half4 hit=0;
                    if(film>0) hit=Mirror(i.world,ray,i.pos.xy);
                    float3 lamp=normalize(float3(35.4,2.4,-16)-i.world);
                    float spec=pow(saturate(dot(ray,lamp)),72)*step(27,i.world.x);
                    col=lerp(Sky(ray),hit.rgb,hit.a)*fresnel;
                    col+=half3(1,.52,.18)*spec*(.28+b)+abs(ripple)*.02;
                    // The ground around the water is damp as well.
                    alpha=max(.4*smoothstep(-.06,.09,depth),.62*film);
                    return half4(col*film,alpha)*dusk;
                }
                float2 screenUV=GetNormalizedScreenSpaceUV(i.pos);
                float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                float soft=saturate((sceneEye-i.eye)/(k<3.5?.38:.95));
                if(k<1.5)
                {
                    alpha=.14*(1-saturate(r))*soft*dusk;
                    return half4(half3(.28,.37,.52)*alpha,alpha);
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
                alpha=.28*smoothstep(.12,.78,n*.62+m2*.52)*shape*fadeNear*fadeFar*soft*dusk;
                return half4(tint*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
