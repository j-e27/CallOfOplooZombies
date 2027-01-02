Shader "Oploo/Glint"
{
    Properties
    {
        _Tint ("Reflection",Color)=(1,1,1,1)
        _Strength ("Intensity",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Strength;
            CBUFFER_END
            struct Input { float4 position:POSITION; float3 normal:NORMAL; };
            struct Output { float4 position:SV_POSITION; float3 at:TEXCOORD0; float3 normal:TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.at=v.position.xyz;
                o.normal=v.normal;
                return o;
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
                return half4(_Tint.rgb*_Strength*(sparkle*1.85+sheen*.105),0);
            }
            ENDHLSL
        }
    }
}
