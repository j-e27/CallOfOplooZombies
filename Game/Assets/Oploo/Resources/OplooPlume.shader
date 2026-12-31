// Columns of smoke on the horizon, from villages that burn far away. Each column stands at a fixed
// bearing from the camera and is drawn only where the sky shows, so nothing nearby is ever behind it.
Shader "Oploo/Plume"
{
    Properties
    {
        _Clouds ("Smoke",2D)="gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Oploo/OplooSunset.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            half _OplooDusk;
            // x: side of the column, y: height in it, z: a random number.
            // place: bearing (x, z), and half the width and the height at a distance of one.
            struct Input { float3 corner:POSITION; float4 place:TANGENT; };
            struct Output { float4 position:SV_POSITION; float3 at:TEXCOORD0; nointerpolation half warm:TEXCOORD1; };
            Output Vert(Input i)
            {
                Output o;
                const float far=900;
                float3 ahead=float3(i.place.x,0,i.place.y),aside=float3(i.place.y,0,-i.place.x);
                float3 world=_WorldSpaceCameraPos+far*(ahead+aside*(i.corner.x*i.place.z)+float3(0,i.corner.y*i.place.w-.012,0));
                o.position=TransformWorldToHClip(world);
                // On the far plane, however far that is.
                o.position.z=UNITY_RAW_FAR_CLIP_VALUE*o.position.w;
                o.at=i.corner;
                o.warm=OplooSunSide(ahead);
                return o;
            }
            half Smoke(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,uv,0).r; }
            half4 Frag(Output i):SV_Target
            {
                float x=i.at.x,y=saturate(i.at.y),seed=i.at.z,t=_Time.y;
                half slow=Smoke(float2(x*.11+seed,y*.34-t*.0035));
                half fine=Smoke(float2(x*.31-seed,y*.92-t*.0075));
                // The wind takes the top along.
                float lean=.62*y*y+(slow-.5)*.5*y;
                float wide=lerp(.055,.36,pow(y,.75));
                float across=(x+.35-lean)/wide;
                half body=1-abs(across)+(fine-.5)*1.1+(slow-.5)*.5;
                half alpha=smoothstep(.05,.62,body)*(1-smoothstep(.42,1,y+(slow-.5)*.35))*smoothstep(0,.02,y);
                half lit=saturate(.5+.45*across)*fine;
                half3 day=lerp(half3(.020,.011,.014),lerp(half3(.075,.022,.024),half3(.30,.085,.035),i.warm),lit);
                day=lerp(day,unity_FogColor.rgb,.45*(1-smoothstep(0,.22,y)));
                half3 night=lerp(half3(.012,.015,.020),half3(.045,.050,.060),lit);
                half3 colour=lerp(day,night,_OplooDusk);
                // Whatever burns below lights the foot of the column.
                half flicker=.8+.2*sin(t*2.3+seed*40)*sin(t*3.7+seed*17);
                colour+=half3(.62,.15,.02)*(exp(-y*17)*flicker*(.35+.65*_OplooDusk));
                // From high up the ground ends below the foot of the column. Let it rise out of the haze there.
                alpha*=lerp(1,smoothstep(0,.34,y),saturate((_WorldSpaceCameraPos.y-6)/12));
                alpha*=.86;
                return half4(colour*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
