// Pale light that falls through a hole in a roof. A tapering tube that is brightest where one looks
// straight at it and disappears at its edges, with slow dust in it.
Shader "Oploo/Shaft"
{
    Properties { _Clouds ("Dust",2D)="gray" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            Cull Back ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            float _OplooDusk;
            // uv.y runs from the floor to the hole.
            struct Input { float3 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Output { float4 position:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            Output Vert(Input i)
            {
                Output o;
                o.world=TransformObjectToWorld(i.position);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.uv=i.uv;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float3 view=_WorldSpaceCameraPos-i.world;
                float away=length(view);
                half facing=saturate(dot(normalize(i.normal.xz),normalize(view.xz+1e-4)));
                half body=facing*facing*smoothstep(0,.1,i.uv.y)*lerp(.45,1,i.uv.y);
                float2 at=float2(dot(i.world.xz,float2(.31,-.27)),i.world.y*.16);
                half dust=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,at+_Time.y*float2(.006,.011)).r;
                dust=lerp(.55,1.35,dust);
                half3 light=lerp(half3(.20,.13,.085),half3(.115,.125,.135),_OplooDusk);
                return half4(light*(body*dust*smoothstep(.6,3.2,away)),0);
            }
            ENDHLSL
        }
    }
}
