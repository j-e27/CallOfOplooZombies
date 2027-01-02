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
            #include "Assets/Oploo/OplooSunset.hlsl"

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
                float2 uv = ray.xz * float2(.086,.155) / (height + .032);
                half clouds = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv+float2(_Time.y*.00075,0)).r;
                half cover = smoothstep(.16-.13*_OplooDusk,.66-.16*_OplooDusk,clouds) * smoothstep(.02,.23,height);
                // Rolling smoke at night: a finer layer that drifts faster below the clouds.
                half fine = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*2.3+float2(_Time.y*.0031,_Time.y*.0011)).r;
                half thick = saturate(clouds*.9+fine*.75-.35);
                // Most of the time it is either day or night, and only one of the two skies has to be worked out.
                half3 sky = 0, cloudColour = 0;
                UNITY_BRANCH
                if (_OplooDusk < .999)
                {
                    sky = OplooDaySky(ray,horizon);
                    cloudColour = OplooDayCloud(ray);
                }
                UNITY_BRANCH
                if (_OplooDusk > .001)
                {
                    half night = _OplooDusk < .999 ? _OplooDusk : 1;
                    sky = lerp(sky,OplooNightSky(ray,horizon),night);
                    cloudColour = lerp(cloudColour,OplooNightCloud(ray,thick),night);
                }
                sky = lerp(sky,cloudColour,lerp(.8,.9,_OplooDusk)*cover);

                // Cool upper sky, stars in the gaps and a copper rim of moonlit smoke.
                UNITY_BRANCH
                if (_OplooDusk > .001)
                {
                    half clearSky=smoothstep(.08,.72,height)*(1-cover*.87);
                    sky=lerp(sky,half3(.018,.033,.084),_OplooDusk*clearSky*.78);
                    float2 field=ray.xz/(1+height)*245;
                    float2 cell=floor(field);
                    float3 hash=frac(cell.xyx*float3(.1031,.1030,.0973));
                    hash+=dot(hash,hash.yzx+33.33);
                    float3 seed=frac((hash.xxy+hash.yzz)*hash.zyx);
                    float radius=length(frac(field)-.18-.64*seed.xy);
                    half star=(1-smoothstep(.025,.16,radius))*smoothstep(.964,1,seed.z);
                    sky+=star*clearSky*_OplooDusk*lerp(half3(.53,.71,1),half3(1,.81,.61),seed.x);
                    float3 moonDir = normalize(float3(-.317,.416,-.852));
                    float facing = dot(ray,moonDir);
                    half disc = smoothstep(.99935,.99955,facing);
                    half halo = pow(saturate(facing),220)*.30 + pow(saturate(facing),26)*.055;
                    // Darker seas on the disc, and wisps of smoke across it.
                    float3 side = normalize(cross(moonDir,float3(0,1,0)));
                    float2 at = float2(dot(ray,side),ray.y)*9;
                    half seas = SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,at,0).r;
                    half veil = 1-.68*smoothstep(.25,.85,thick)*cover;
                    half3 face = half3(1.34,.48,.21)*(.52+.75*seas)*(.72+.28*smoothstep(.99935,.9999,facing));
                    sky = lerp(sky,face,_OplooDusk*disc*veil);
                    sky += _OplooDusk*(1-disc)*veil*halo*half3(.88,.29,.12)*(1+fine*.8);
                }

                UNITY_BRANCH
                if (_OplooDusk < .999)
                {
                    half facing = saturate(dot(ray,normalize(OplooDaySun)));
                    half glow = .18*pow(facing,10)+.55*pow(facing,200)+smoothstep(.99988,.99995,facing);
                    sky += glow * half3(1,.62,.26) * ((1-_OplooDusk)*(1-.7*cover));
                }
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
