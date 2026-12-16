Shader "Oploo/After rain"
{
    Properties { _Clouds ("Noise",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _OplooDusk;
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            struct Input { float3 centre:POSITION; float2 corner:TEXCOORD0; float4 data:TEXCOORD1; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; float3 world:TEXCOORD2; };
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
                    if(kind<1.5)
                    {
                        float age=frac(seed+.14*_Time.y);
                        p+=float3(age*age*3,age*6.3,age*.7);
                        offset*=.5+age*1.6;
                        fade*=sin(age*3.14159)*smoothstep(1,4,dist);
                    }
                    if(kind>1.5 && kind<2.5) offset.y*=.94+.14*sin(9*_Time.y+seed*25);
                    p+=UNITY_MATRIX_V[0].xyz*offset.x+UNITY_MATRIX_V[1].xyz*offset.y;
                }
                o.pos=TransformWorldToHClip(p);
                o.uv=v.corner;
                o.world=p;
                o.data=float4(kind,seed,fade,dist);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv;
                float k=i.data.x,s=i.data.y,t=_Time.y;
                float r=dot(p,p);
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
                    alpha=.8*smoothstep(.04,.23,.36+.98*a+.34*b-r-.33);
                }
                else if(k<2.5)
                {
                    float fire=step(1.5,k);
                    float2 uv=p*.32+float2(s,-t*lerp(.055,.65,fire));
                    float n=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
                    float m=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*2.7).r;
                    if(k<1.5)
                    {
                        col=lerp(half3(.023,.026,.037),half3(.17,.135,.117),n);
                        alpha=saturate(1-r)*saturate(.07+n*.52+m*.31);
                    }
                    else
                    {
                        float h=p.y*.5+.5;
                        float f=1-abs(p.x+(n-.38)*.48)*(.91+h)-h*.94+n*.65+m*.44-.29;
                        col=lerp(half3(1,.052,.003),half3(5,2.4,.29),saturate(f*1.7-.58));
                        alpha=smoothstep(.14,.37,f)*saturate((1-r)*4);
                    }
                }
                else if(k<3.5)
                {
                    col=lerp(half3(1.6,.64,.15),half3(.2,.52,1.3),step(.7,s));
                    alpha=pow(saturate(1-sqrt(r)),3)*.51;
                }
                else
                {
                    float n=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,p*.39+float2(t*.012,s)).r;
                    col=half3(.32,.41,.53);
                    alpha=.27*n*saturate(1-r)*smoothstep(3,10,i.data.w);
                }
                return half4(col,alpha*i.data.z*_OplooDusk);
            }
            ENDHLSL
        }
    }
}
