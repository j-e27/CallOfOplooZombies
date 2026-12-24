Shader "Oploo/Box beacon" {
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        _Height ("Height", Float) = 105
        _Width ("Base Half Width", Float) = 0.8
        _Spread ("Spread Per Height", Float) = 4
        _Alpha ("Opacity", Float) = 1
        _Clear ("Clear Height", Float) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent+25" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend SrcAlpha One
            Cull Back ZWrite Off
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
                float _Clear;
            CBUFFER_END
            struct V {float4 position:SV_POSITION; float height:TEXCOORD0; float3 world:TEXCOORD1; float3 normal:TEXCOORD2;};
            V Vert(float3 p:POSITION,float3 normal:NORMAL) {
                V o;
                float h=saturate(p.y*.5+.5);
                o.world=TransformObjectToWorld(float3(p.x*2*(_Width+h*_Spread),h*_Height,p.z*2*(_Width+h*_Spread)));
                o.position=TransformWorldToHClip(o.world);
                o.height=h;
                o.normal=normal;
                return o;
            }
            half4 Frag(V i):SV_Target {
                clip(.5-abs(i.normal.y));
                float2 view=_WorldSpaceCameraPos.xz-i.world.xz;
                float facing=saturate(dot(normalize(i.normal.xz),view/max(.001,length(view))));
                float light=pow(facing,10);
                half3 rgb=half3(.23+light*.37,.39+light*.49,1.4)*_Color.rgb;
                half a=light*(1-i.height)*(.74+.14*sin(4*_Time.y))*_Color.a*_Alpha*smoothstep(_Clear,_Clear*1.6+.001,i.height*_Height);
                return half4(rgb,a);
            }
            ENDHLSL
        }
    }
}
