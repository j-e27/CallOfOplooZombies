// Specks of dust around the player. They only show where sunlight, a lamp or a church window lights them.
Shader "Oploo/Dust"
{
    Properties { [HideInInspector] _Power ("Strength",Float)=1 }
    SubShader
    {
        Tags { "Queue"="Transparent+21" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Oploo/OplooBeams.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Power;
            CBUFFER_END
            // Lamps close to the player: position and range, and light.
            float4 _DustLamps[4];
            float4 _DustLights[4];
            // From the world to metres in the church, and the strength of the light there.
            float4x4 _DustChurch;
            float4 _DustBeams;
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half3 light:TEXCOORD1; };
            Output Vert(float3 seed:POSITION,float2 corner:TEXCOORD0)
            {
                Output o;
                const float size=9;
                float3 eye=_WorldSpaceCameraPos;
                float k=frac(seed.x*17+seed.y*31+seed.z*7),t=_Time.y;
                float3 p=seed*size+float3(t*.05,-t*.022,t*.034)
                    +.16*sin(float3(.31,.23,.27)*t*(1+k)+seed.zxy*40);
                // The same specks repeat every few metres, so there are always some around the player.
                p=eye+(frac((p-eye)/size)-.5)*size;
                float3 v=p-eye;
                float away=length(v);
                half fade=smoothstep(.35,1.1,away)*smoothstep(size*.5,size*.3,away);
                float toward=dot(v/max(away,.01),_MainLightPosition.xyz);
                half3 light=_MainLightColor.rgb*(.05+.6*pow(saturate(toward),6))*GetMainLight(TransformWorldToShadowCoord(p,false),true,false).shadowAttenuation;
                for(int i=0;i<4;i++)
                {
                    float3 to=_DustLamps[i].xyz-p;
                    float d=dot(to,to),edge=saturate(1-d/(_DustLamps[i].w*_DustLamps[i].w+1e-3));
                    light+=_DustLights[i].rgb*(edge*edge/(d+.25));
                }
                float3 q=mul(_DustChurch,float4(p,1)).xyz;
                if(q.x>2&&q.x<34&&abs(q.z)<5.1&&q.y>0&&q.y<9) light+=ChurchLight(q,.02)*_DustBeams.rgb;
                p+=(UNITY_MATRIX_V[0].xyz*corner.x+UNITY_MATRIX_V[1].xyz*corner.y)*(.0032+.0038*k);
                o.position=TransformWorldToHClip(p);
                o.uv=corner;
                o.light=light*fade*_Power;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                return half4(min(i.light,3)*saturate(1-dot(i.uv,i.uv)),0);
            }
            ENDHLSL
        }
    }
}
