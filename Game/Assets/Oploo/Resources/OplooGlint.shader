Shader "Oploo/Glint"
{
    Properties
    {
        _Tint ("Reflection",Color)=(1,1,1,1)
        _Pattern ("Inlay",2D)="white"{}
        _Sights ("Rear and front sights",Vector)=(1,0,1,0)
        _Style ("Style",Float)=0
        _Strength ("Intensity",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Sights;
                float _Strength,_Style;
            CBUFFER_END
            struct Input { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Output { float4 position:SV_POSITION; float3 at:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.at=v.position.xyz;
                o.uv=v.uv;
                o.normal=v.normal;
                return o;
            }
            float SightMask(float3 p)
            {
                float2 distanceToSight=abs(p.z-_Sights.yw);
                float2 height=p.y-_Sights.xz;
                float2 mask=(1-smoothstep(.021,.026,distanceToSight))*smoothstep(-.009,-.005,height);
                return max(mask.x,mask.y)*(1-smoothstep(.014,.019,abs(p.x)));
            }
            half4 Frag(Output i):SV_Target
            {
                // Project onto the broadest face so the flecks travel with each moving part.
                float3 n=abs(i.normal);
                float2 uv=n.x>max(n.y,n.z)?i.at.zy:n.y>n.z?i.at.zx:i.at.xy;
                float2 p=uv*39;
                float3 seed=frac(floor(p).xyx*float3(.1031,.11369,.13787));
                seed+=dot(seed,seed.yzx+19.19);
                seed=frac((seed.xxy+seed.yzz)*seed.zyx);
                float2 d=abs(frac(p)-.5-(seed.xy-.5)*.51);
                float t=_Time.y;
                float pulse=saturate(sin(t*(2.5+seed.y*1.6)+seed.z*6.283185));
                pulse*=pulse;
                pulse*=pulse;
                float radius=dot(d,d);
                float star=exp2(-radius*470)+.55*exp2(-min(d.x,d.y)*94-radius*68);
                float u=dot(i.at,float3(.48,.68,1));
                float sweep=abs(frac(u*.86-t*.29+.5)-.5);
                float sheen=exp2(-sweep*sweep*175);
                float sparkle=star*pulse*pulse*(.54+sheen)*saturate(1.3-length(fwidth(p))*2);
                // Light travels along the bright inlay while the underlying paint stays fixed.
                half3 paint=SAMPLE_TEXTURE2D(_Pattern,sampler_Pattern,i.uv).rgb;
                float mask=max(paint.r,max(paint.b,paint.g));
                float motion=.5+.5*sin(u*30+t*1.8+mask*4);
                if(_Style==10) motion=.6+.24*sin(55*u-t*4)+.16*sin(92*u+t*6);
                if(_Style==11) motion=.5+.5*sin(25*u+sin(i.at.y*56+t)+t*.85);
                half3 glow=paint*motion*(_Style>=6?.43:.19);
                if(_Style==11)
                {
                    float2 drift=float2(.012*t,.007*t);
                    half3 mist=SAMPLE_TEXTURE2D(_Pattern,sampler_Pattern,i.uv+drift).rgb;
                    glow+=mist*(.18+.32*motion);
                }
                half3 emission=_Strength*(_Tint.rgb*(sparkle*1.85+sheen*.105)+glow);
                return lerp(half4(emission,0),half4(.014,.016,.02,1),SightMask(i.at));
            }
            ENDHLSL
        }
    }
}
