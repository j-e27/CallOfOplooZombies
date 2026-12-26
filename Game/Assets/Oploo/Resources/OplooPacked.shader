Shader "Oploo/Packed"
{
    // Drawn over a gun from the Pack-a-Punch: thin veins of light that creep over the steel.
    Properties
    {
        _Low ("Deep colour",Color)=(.42,.10,1,1)
        _High ("Bright colour",Color)=(.10,.75,1,1)
        _Power ("Power",Float)=.85
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Low,_High;
            float _Power;
            struct Input { float4 position:POSITION; float3 normal:NORMAL; };
            struct Output { float4 position:SV_POSITION; float3 at:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.position.xyz);
                o.position=TransformWorldToHClip(o.world);
                o.at=v.position.xyz;
                o.normal=TransformObjectToWorldNormal(v.normal);
                return o;
            }
            float Hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise(float3 p)
            {
                float3 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                    lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
            }
            half4 Frag(Output i):SV_Target
            {
                // Metres on the gun, so every weapon carries veins of the same size.
                float t=_Time.y;
                float3 p=i.at*42+100;
                float bend=Noise(p*.6+float3(0,t*.11,-t*.17));
                float field=Noise(p+bend*2.4+float3(0,0,-t*.35))*.68+Noise(p*2.3+bend*3)*.32;
                float ridge=1-abs(field*2-1);
                float vein=pow(saturate(ridge),18);
                float halo=pow(saturate(ridge),5)*.16;
                // A pulse runs from the stock to the muzzle.
                float pulse=.55+.9*pow(.5+.5*sin(i.at.z*9-t*2.6),6);
                float rim=pow(1-saturate(dot(normalize(i.normal),normalize(GetWorldSpaceViewDir(i.world)))),3)*.10;
                float3 colour=lerp(_Low.rgb,_High.rgb,saturate(bend*1.7-.35));
                return half4(colour*(_Power*(vein*pulse*1.5+halo+rim)),0);
            }
            ENDHLSL
        }
    }
}
