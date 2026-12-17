Shader "Oploo/Stream water" {
    Properties {
        _Base ("Water", Color) = (0.27,0.46,0.46,1)
        _Foam ("Foam", Range(0,1)) = 0.62
        _Gust ("Agitation", Range(0.5,1.5)) = 1
        _Flow ("Flow", Vector) = (0.06,-0.34,0,0)
        _Clouds ("Ripples",2D) = "gray" {}
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
            half4 _Base;
            half _Foam;
            half _Gust;
            float4 _Flow;
            CBUFFER_END
            float _OplooDusk;

            struct VertOut { float4 position:SV_POSITION; float3 world:TEXCOORD0; };

            VertOut Vert(float3 p:POSITION) {
                VertOut o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                return o;
            }
            half Noise(float2 uv) {
                return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            }
            half4 Frag(VertOut i):SV_Target {
                float t=_Time.y;
                float2 w=i.world.xz;
                float2 flow=_Flow.xy*t;
                float gust=_Gust;
                // Three scrolling slices of the sky noise build the ripple slope.
                float2 a=w*float2(.21,.42)-flow*float2(.21,.42);
                float2 b=w*float2(.53,1.02)-flow*float2(.53,1.02)*1.6+float2(.37,.19);
                float2 c=w*float2(1.70,2.90)-flow*float2(1.70,2.90)*2.3+float2(.71,.43);
                float a0=Noise(a),b0=Noise(b),c0=Noise(c);
                float2 slope=float2(
                    (Noise(a+float2(.045,0))-a0)*1.5+(Noise(b+float2(.045,0))-b0)*2.0+(Noise(c+float2(.045,0))-c0)*1.5,
                    (Noise(a+float2(0,.045))-a0)*1.5+(Noise(b+float2(0,.045))-b0)*2.0+(Noise(c+float2(0,.045))-c0)*1.5)*gust;
                float3 n=normalize(float3(-slope.x,1,-slope.y));

                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float ndv=saturate(dot(n,eye));
                float fres=pow(1-ndv,5);
                float3 r=normalize(reflect(-eye,n)+float3(0,.015,0));
                half h=saturate(r.y);
                half dusk=saturate(_OplooDusk);
                half3 zenith=lerp(half3(.083,.254,.55),half3(.023,.036,.105),dusk);
                half3 sky=lerp(unity_FogColor.rgb,zenith,smoothstep(0,.82,pow(h,.65)));
                sky+=dusk*half3(.39,.097,.012)*smoothstep(0,.055,h)*(1-smoothstep(.055,.245,h))*saturate(.51+.49*r.x);

                Light sun=GetMainLight();
                half3 ambient=SampleSH(half3(0,1,0));
                half3 body=_Base.rgb*ambient*(.62+.62*Noise(w*float2(.23,.41)+float2(1.7,.4)));
                body+=_Base.rgb*sun.color*.10*sun.distanceAttenuation;
                half3 col=lerp(body,sky,saturate(fres*1.02+.04));

                half3 halfDir=normalize(sun.direction+eye);
                half ndh=saturate(dot(n,halfDir));
                half sparkle=smoothstep(.5,.86,Noise(w*float2(2.6,3.7)-flow*3.2));
                col+=sun.color*sun.distanceAttenuation*(pow(ndh,190)*(1.3+2.4*sparkle)+pow(ndh,16)*.11);

                // Scum and churned foam drifting with the current.
                float f1=Noise(w*float2(.55,1.65)-flow*float2(.55,1.65)*2.1);
                float f2=Noise(w*float2(1.4,3.3)-flow*float2(1.4,3.3)*2.9+float2(.3,.6));
                float foam=smoothstep(.5,.72,f1*.86+f2*.5)*_Foam*saturate(.55+gust*.5);
                half3 foamLit=half3(.55,.58,.58)*(ambient*.85+sun.color*.55);
                col=lerp(col,foamLit,foam*.8);

                col=BlendDistanceFog(col,i.position);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
