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

            float Hash31(float3 p)
            {
                p = frac(p * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float height = saturate(ray.y);
                half3 horizon = unity_FogColor.rgb;
                half3 zenith = half3(.023,.036,.105);
                half3 sky = lerp(OplooDaySky(ray,horizon),lerp(horizon,zenith,smoothstep(0,.82,pow(height,.65))),_OplooDusk);
                // Dusk afterglow: a tighter band hugging the horizon.
                sky += _OplooDusk*half3(.39,.097,.012)*smoothstep(.0,.042,height)*(1-smoothstep(.042,.185,height))*saturate(.51+.49*ray.x);
                float2 uv = ray.xz * float2(.086,.155) / (height + .032);
                half clouds = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv+float2(_Time.y*.00075,0)).r;
                half cover = smoothstep(.16-.13*_OplooDusk,.66-.16*_OplooDusk,clouds) * smoothstep(.02,.23,height);
                half3 cloudColour = lerp(OplooDayCloud(ray),half3(.152,.163,.208),_OplooDusk);
                sky = lerp(sky,cloudColour,(.8-.08*_OplooDusk)*cover);

                // Stars: one hashed pin-point per direction cell, fading in at dusk, twinkling,
                // hidden near the horizon and behind cloud cover.
                float starFade = .32 * _OplooDusk * smoothstep(.05,.32,height) * (1-.9*cover);
                if (starFade > .001)
                {
                    float3 g = ray * 210.0;
                    float3 cell = floor(g);
                    float3 local = frac(g) - .5;
                    float h = Hash31(cell);
                    float dotMask = smoothstep(.34,.02,length(local * float3(.85,1.05,.85)));
                    float bright = step(.9945,h) * dotMask;
                    float twinkle = .62+.38*sin(_Time.y*(1.7+h*11)+h*70);
                    half3 starTint = lerp(half3(.74,.82,1),half3(1,.9,.78),frac(h*37.1));
                    sky += starFade * bright * twinkle * starTint * 1.25;
                }

                // Moon: fixed disc with a soft halo, only visible once the sun is down.
                float3 moonDir = normalize(float3(-.32,.42,-.86));
                half mfacing = dot(ray,moonDir);
                if (_OplooDusk > .001)
                {
                    half disc = smoothstep(.99955,.99985,mfacing);
                    half halo = pow(saturate(mfacing),140)*.28 + pow(saturate(mfacing),18)*.045;
                    half moonVis = _OplooDusk*(1-.72*cover);
                    sky += moonVis*(disc*half3(.86,.9,1.0)*1.35 + halo*half3(.47,.58,.84));
                }

                float3 sun = normalize(lerp(OplooDaySun,float3(.626,.225,-.747),_OplooDusk));
                half facing = saturate(dot(ray,sun));
                half glow = .18*pow(facing,10)+.55*pow(facing,200)+smoothstep(.99988,.99995,facing);
                sky += glow * lerp(half3(1,.62,.26),half3(1,.43,.12),_OplooDusk) * (1-.7*cover);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
