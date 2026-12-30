Shader "Oploo/Quarantine"
{
    Properties { [PerRendererData] _MainTex ("Mill", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 photo = tex2D(_MainTex, i.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                photo = LinearToGammaSpace(photo);
                #endif
                half grey = dot(photo, half3(.2126, .7152, .0722));
                half3 ink = max(0, ((grey - .5) * 1.23 + .5) * .72);
                // One fine line every four display pixels, independent of UI scale.
                ink *= lerp(.87, 1, step(.25, frac(i.position.y * .25)));
                ink = lerp(ink, half3(.078, .027, .027), .87 * saturate((.68 - i.uv.y) / .60));
                #ifndef UNITY_COLORSPACE_GAMMA
                ink = GammaToLinearSpace(ink);
                #endif
                return half4(ink, 1);
            }
            ENDCG
        }
    }
}
