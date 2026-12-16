Shader "Oploo/Village sky"
{
    Properties
    {
        _Clouds ("Cloud cover", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            half _OplooDusk;

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(position);
                o.ray = position;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float height = saturate(ray.y);
                half3 horizon = unity_FogColor.rgb;
                half3 zenith = lerp(half3(.083,.254,.55),half3(.023,.036,.105),_OplooDusk);
                half3 sky = lerp(horizon,zenith,smoothstep(0,.82,pow(height,.65)));
                sky += _OplooDusk*half3(.39,.097,.012)*smoothstep(.0,.055,height)*(1-smoothstep(.055,.245,height))*saturate(.51+.49*ray.x);
                float2 uv = ray.xz * float2(.086,.155) / (height + .032);
                half clouds = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv+float2(_Time.y*.00075,0)).r;
                half cover = smoothstep(.16,.66,clouds) * smoothstep(.02,.23,height);
                half3 cloudColour = lerp(half3(.86,.91,.98),half3(.205,.143,.132),_OplooDusk);
                sky = lerp(sky,cloudColour,.72*cover);
                float3 sun = normalize(lerp(float3(.396,.788,-.472),float3(.626,.225,-.747),_OplooDusk));
                half facing = saturate(dot(ray,sun));
                half glow = .18*pow(facing,10)+.55*pow(facing,200)+smoothstep(.99988,.99995,facing);
                sky += glow * lerp(half3(1,.95,.8),half3(1,.43,.12),_OplooDusk) * (1-.7*cover);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
