Shader "Oploo/Box beacon" {
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        _Height ("Height", Float) = 105
        _Width ("Base Half Width", Float) = 0.8
        _Spread ("Spread Per Height", Float) = 4
        _Alpha ("Opacity", Float) = 1
    }
    SubShader {
        Tags { "Queue"="Transparent+25" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend SrcAlpha One
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Height;
                float _Width;
                float _Spread;
                float _Alpha;
            CBUFFER_END
            struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0) {
                V o;
                float3 centre=TransformObjectToWorld(float3(0,0,0));
                float3 world=centre+UNITY_MATRIX_V[0].xyz*p.x*2*(_Width+uv.y*_Spread)+float3(0,uv.y*_Height,0);
                o.position=TransformWorldToHClip(world);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target {
                float x=abs(i.uv.x*2-1);
                float light=pow(saturate(1-x),3);
                half3 rgb=half3(.23+light*.37,.39+light*.49,1.4)*_Color.rgb;
                half a=light*(1-i.uv.y)*(.74+.14*sin(4*_Time.y))*_Color.a*_Alpha;
                return half4(rgb,a);
            }
            ENDHLSL
        }
    }
}
