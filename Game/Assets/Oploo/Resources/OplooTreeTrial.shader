Shader "Oploo/Tree trial"
{
    Properties { _Tree ("Tree",2D)="white" {} }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="BakeTree" }
            HLSLPROGRAM
            #pragma vertex Project
            #pragma fragment Paint
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            float2 _Tile;
            half4 _Tint;
            half _Leaves;
            struct Projected { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half open:TEXCOORD1; };
            Projected Project(float3 p:POSITION,float2 uv:TEXCOORD0,half4 shade:COLOR)
            {
                Projected o;
                o.pos=float4(p.x/4,p.y/4-1,.5+p.z/8,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                o.uv=uv*.5+_Tile;
                o.open=shade.r;
                return o;
            }
            half4 Paint(Projected i):SV_Target
            {
                if(_Leaves<.5) return half4(_Tint.rgb*.22,1);
                half4 leaf=SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv);
                clip(leaf.a-.4);
                return half4(leaf.rgb*_Tint.rgb*i.open,1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Face
            #pragma fragment Shade
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            TEXTURE2D(_Tree);
            SAMPLER(sampler_Tree);
            struct View { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 normal:TEXCOORD1; };
            View Face(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                View o;
                float3 foot=TransformObjectToWorld(float3(0,0,0));
                float3 toEye=GetCameraPositionWS()-foot;
                float3 right=normalize(float3(toEye.z,0,-toEye.x));
                float3 up=TransformObjectToWorldDir(float3(0,1,0),false);
                float3 world=foot+right*(p.x*length(up))+up*p.y;
                o.pos=TransformWorldToHClip(world);
                o.uv=uv;
                o.normal=cross(right,float3(0,1,0))+right*p.x*.65+float3(0,(p.y-4)*.65,0);
                return o;
            }
            half4 Shade(View i):SV_Target
            {
                half4 tree=SAMPLE_TEXTURE2D(_Tree,sampler_Tree,i.uv);
                clip(tree.a-.35);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(i.pos);
                #endif
                Light sun=GetMainLight();
                half3 normal=normalize(i.normal);
                half3 light=SampleSH(normal)*1.1+sun.color*(.18+.82*saturate(dot(normal,sun.direction)));
                return half4(BlendDistanceFog(tree.rgb*light,i.pos),1);
            }
            ENDHLSL
        }
    }
}
