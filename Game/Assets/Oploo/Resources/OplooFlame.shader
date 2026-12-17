Shader "Oploo/Flame" {
SubShader {
    Tags { "Queue"="Transparent+26" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
    Pass {
        // Additive: extra rgb is added on top of the scene, so HDR colours bloom.
        Blend One One
        Cull Off ZWrite Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float _OplooDusk;
        struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; };
        float Hash(float2 p) {
            p=frac(p*float2(127.1,311.7));
            p+=dot(p,p+34.5);
            return frac(p.x*p.y);
        }
        float Value(float2 p) {
            float2 i=floor(p);
            float2 f=frac(p);
            f=f*f*(3-2*f);
            float a=Hash(i);
            float b=Hash(i+float2(1,0));
            float c=Hash(i+float2(0,1));
            float d=Hash(i+float2(1,1));
            return lerp(lerp(a,b,f.x),lerp(c,d,f.x),f.y);
        }
        float Fbm(float2 p) {
            float sum=0, amp=0.56;
            for(int k=0;k<3;k++) {
                sum+=amp*Value(p);
                p=p*2.07+float2(13.7,7.1);
                amp*=0.5;
            }
            return sum;
        }
        V Vert(float4 p:POSITION,float2 uv:TEXCOORD0,float4 data:TEXCOORD1) {
            V o;
            // Seed from the card's world position so neighbouring fires never flicker in sync.
            float3 origin=TransformObjectToWorld(float3(0,0,0));
            o.position=TransformObjectToHClip(p.xyz);
            o.uv=uv;
            o.data=float2(frac(dot(origin.xz,float2(0.137,0.271))+0.23),data.y);
            return o;
        }
        half4 Frag(V i):SV_Target {
            float2 uv=i.uv;
            float h=uv.y;              // 0 at the bonnet, 1 at the tip
            float x=uv.x*2-1;
            float t=_Time.y;
            float seed=i.data.x;
            float layer=i.data.y;      // 0 body, 1 hot core, 2 side lick
            float coreLayer=step(0.5,layer)*step(layer,1.5);
            float lickLayer=step(1.5,layer);
            // Two noise octaves scrolling upward; the core runs faster than the body.
            float2 flow=float2(x*1.15+seed*17.3,h*2.05-t*(1.55+0.6*coreLayer+0.25*lickLayer));
            float n=Fbm(flow);
            float n2=Fbm(flow*1.9+float2(4.2,-t*0.5));
            float fine=Value(float2(x*3.1-seed*5.3,h*4.4-t*3.3));
            // Lateral sway grows toward the tip, and licks wander more than the body.
            float sway=(n-0.5)*(1.0+0.35*lickLayer)*h*h+0.17*sin(t*(2.3+1.1*lickLayer)+seed*6.283+h*3.6)*h*(0.35+h);
            float cx=x-sway;
            // Tongue: wide hot base tapering to a thin tip, eroded from above by the noise.
            float width=lerp(lerp(0.9,0.62,coreLayer),0.08,pow(saturate(h),0.8));
            float taper=saturate(1-abs(cx)/width);
            float body=taper*1.38-h*0.8-(n-0.5)*0.9-(fine-0.5)*0.22-0.14;
            float shaped=smoothstep(0.03,0.52,body);
            // White-yellow core hugging the base.
            float coreT=saturate(1-abs(cx*1.1)/(width*0.6));
            float core=smoothstep(0.02,0.45,coreT*1.5-h*1.9-(n2-0.5)*0.6-0.2);
            float heat=saturate(core*1.2+(1-h)*0.52+(n-0.5)*0.3-0.12);
            half3 col=lerp(half3(1.05,0.075,0.01),half3(2.7,0.5,0.045),saturate(heat*1.9));
            col=lerp(col,half3(5.0,3.1,1.05),saturate(heat*2.1-1.02));
            float flick=0.76+0.15*sin(t*10.3+seed*37.1)+0.08*sin(t*23.7+seed*11.3)+0.05*sin(t*4.3+seed*3.1);
            float gain=coreLayer>0.5?0.95:(lickLayer>0.5?0.55:0.58);
            float a=shaped*gain*flick*smoothstep(0,0.1,h)*saturate((1-h)*7)*smoothstep(0,0.22,1-abs(x));
            float light=0.55+0.45*saturate(_OplooDusk);
            return half4(col*(a*light),a);
        }
        ENDHLSL
    }
}
}
