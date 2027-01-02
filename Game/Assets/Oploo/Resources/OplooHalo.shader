// The glow around a warning lamp. See LampHalos for the mesh: all corners of a card lie on the lamp.
Shader "Oploo/Halo"
{
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _OplooDusk,_OplooClock;
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half power:TEXCOORD1; };
            Output Vert(float3 p:POSITION,float2 corner:TEXCOORD0,float2 beat:TEXCOORD1)
            {
                Output o;
                float3 world=TransformObjectToWorld(p),eye=_WorldSpaceCameraPos-world;
                float away=max(length(eye),.01);
                // In front of the lens, so that the lamp does not cut through its own glow.
                world+=eye/away*min(.14,away*.5);
                // The same rhythm as the light in WatchView.Draw.
                half on=beat.y<.5?.55:sin(_OplooClock*5+beat.x)>.54?1:.06;
                world+=(UNITY_MATRIX_V[0].xyz*corner.x+UNITY_MATRIX_V[1].xyz*corner.y)*.42;
                o.position=TransformWorldToHClip(world);
                o.uv=corner;
                o.power=on*lerp(.22,1,saturate(_OplooDusk))*saturate((70-away)/35)*saturate(away*1.5-.6);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half rest=saturate(1-length(i.uv)),soft=rest*rest;
                // A small bright heart inside a wide, faint glow.
                return half4((half3(1,.23,.04)*soft*.34+half3(1,.52,.2)*soft*soft*soft*.9)*i.power,0);
            }
            ENDHLSL
        }
    }
}
