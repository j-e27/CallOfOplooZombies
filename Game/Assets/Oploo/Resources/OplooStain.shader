Shader "Oploo/Flood staining" {
    Properties { _Noise ("Weather pattern",2D)="gray" {} }
    SubShader {
        Tags { "Queue"="Geometry+60" "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite Off
            ZTest Equal
            Blend DstColor Zero
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; };
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.world=TransformObjectToWorld(p);
                o.normal=TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.world;
                float2 uv=abs(i.normal.y)>.65?p.xz:float2(abs(i.normal.x)>.7?p.z:p.x,p.y);
                half patches=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,uv*.077).r;
                half grain=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,uv*.93).r;
                half runoff=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,uv*float2(.33,.034)).r;
                half moss=saturate((patches+.55*grain-.68)*3.1);
                half level=.47+.12*grain+.21*patches;
                half tide=saturate((level-p.y)*6);
                half highWaterMark=saturate(1-abs(p.y-level)*20);
                half3 tint=lerp(half3(1,1,1),half3(.52,.63,.36),moss*tide);
                half damp=saturate((runoff-.38)*2.1)*saturate(1.0-p.y*.27);
                tint*=1-.24*damp-.17*highWaterMark-.11*tide;
                if(abs(i.normal.y)>.65) tint=lerp(half3(1,1,1),half3(.76,.7,.62),moss*.8+damp*.26);
                return half4(tint,1);
            }
            ENDHLSL
        }
    }
}

