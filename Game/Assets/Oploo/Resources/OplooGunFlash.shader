Shader "Oploo/Gun flash"
{
    Properties { _Tint ("Tint",Color)=(1,.78,.45,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Additive HDR muzzle flash: a hot core and a four-ray star, no texture.
            Blend One One
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Tint;
            struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv*2.0-1.0;
                float r=length(p);
                float ang=atan2(p.y,p.x);
                float lobes=pow(abs(cos(ang*2.0)),4.0)*.55+pow(abs(cos(ang*2.0+1.05)),8.0)*.45;
                float ray=saturate(1.0-r)*pow(saturate(1.0-r*1.6),1.5)*lobes*3.2;
                float core=exp(-r*r*14.0)*2.4;
                float fade=saturate((1.0-r)*6.0);
                float a=(core+ray)*fade;
                half3 col=_Tint.rgb*(1.0+.35*saturate(1.0-r*2.0));
                return half4(col*a,a);
            }
            ENDHLSL
        }
    }
}
