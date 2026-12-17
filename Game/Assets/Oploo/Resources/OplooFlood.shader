Shader "Oploo/High water" {
Properties {
    _Clouds ("Ripples",2D)="gray"{}
    _Color ("Shallow tint",Color)=(0.27,0.46,0.46,1)
    _SkyColor ("Sky reflection",Color)=(0.11,0.17,0.24,1)
    _SunColor ("Sun glint",Color)=(0.86,0.29,0.038,1)
    _Foam ("Foam",Color)=(0.62,0.70,0.72,1)
    _Flow ("Flow xyz (xz direction, speed m/s)",Vector)=(-0.69,0.72,0.35,0)
    _Refraction ("Refraction",Range(0,0.08))=0.028
}
SubShader {
    // Transparent queue: the water samples the opaque colour/depth (refraction, edge foam), so it
    // must draw after URP's opaque copy and before the OplooAir effects at Transparent+15.
    Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
    Pass {
        ZWrite On
        Cull Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
        TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
        CBUFFER_START(UnityPerMaterial)
        half4 _Color;
        half4 _SkyColor;
        half4 _SunColor;
        half4 _Foam;
        float4 _Flow;
        float _Refraction;
        CBUFFER_END
        struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;float eye:TEXCOORD1;};
        V Vert(float3 p:POSITION) {
            V o;
            o.world=TransformObjectToWorld(p);
            o.position=TransformWorldToHClip(o.world);
            o.eye=-TransformWorldToView(o.world).z;
            return o;
        }
        float Ripple(float2 q) { return SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,q).r; }
        half4 Frag(V i):SV_Target {
            float t=_Time.y;
            float2 dir=normalize(_Flow.xy+float2(1e-4,0));
            float2 side=float2(-dir.y,dir.x);
            float across=dot(i.world.xz,side),along=dot(i.world.xz,dir);
            // Ripple cells stretched along the flow; the pattern advects down the race.
            float2 q=float2(across*.18,along*.085-_Flow.z*t*.085);
            float n0=Ripple(q+float2(0,t*.017));
            float nx=Ripple(q+float2(.015,t*.017));
            float nz=Ripple(q+float2(0,t*.017+.022));
            float3 n=normalize(float3((n0-nx)*1.9,1.0,(n0-nz)*2.4));

            float3 toEye=_WorldSpaceCameraPos-i.world;
            float3 v=normalize(toEye);
            float nDotV=saturate(dot(n,v));
            float fres=.02+.98*pow(1.0-nDotV,5);

            // Refracted opaque scene, offset by the ripple normal and guarded so foreground
            // geometry is never pulled into the water.
            float2 suv=GetNormalizedScreenSpaceUV(i.position);
            float2 off=n.xz*_Refraction*saturate(6.0/max(i.eye,1.0));
            float2 ruv=clamp(suv+off,float2(.002,.002),float2(.998,.998));
            if(LinearEyeDepth(SampleSceneDepth(ruv),_ZBufferParams)<i.eye) ruv=suv;
            half3 refracted=SampleSceneColor(ruv);

            // Murky body tinted by _Color, with the refracted bed beneath it.
            half3 body=_Color.rgb*(.13+.22*n0);
            half3 under=refracted*half3(.62,.78,.78)+body;

            // Fresnel sky reflection with a warm horizon toward the sun.
            float3 sunDir=normalize(_MainLightPosition.xyz);
            float3 rdir=reflect(-v,n);
            half3 skyCol=lerp(_SunColor.rgb*1.15,_SkyColor.rgb,saturate(rdir.y*1.6));
            skyCol+=_SunColor.rgb*pow(saturate(dot(rdir,sunDir)),5.0)*.55;
            half3 c=lerp(under,skyCol,saturate(fres*.92));

            // Sun glint from the main light.
            float3 hv=normalize(sunDir+v);
            float spec=pow(saturate(dot(n,hv)),240.0);
            c+=_SunColor.rgb*spec*(.45+.75*n0);

            // Depth-based edge foam where the opaque surface rises through the water surface:
            // both points lie on the same view ray, so vertical rise = depth difference * ray.y.
            float raw=SampleSceneDepth(suv);
            float sceneEye=LinearEyeDepth(raw,_ZBufferParams);
            float rise=(sceneEye-i.eye)*v.y;
            float contact=step(-.012,rise)*saturate(1.0-rise/.16);
            float2 fuv=float2(across*.9,along*.5-_Flow.z*t*.5);
            float fn=Ripple(fuv)+Ripple(fuv*2.3+float2(.37,.11));
            float lace=smoothstep(.5,1.05,fn+contact*.3);
            float foam=saturate(contact*lace*1.7);
            c=lerp(c,_Foam.rgb*(.55+.25*fn),foam*.85);
            // Faint drifting whitecap streaks down the race.
            float streak=smoothstep(.66,.97,Ripple(float2(across*1.4,along*.22-_Flow.z*t*.22)));
            c=lerp(c,_Foam.rgb,streak*.10*(.35+fres));

            return half4(lerp(c,unity_FogColor.rgb,saturate(length(toEye)/78.0)),1);
        }
        ENDHLSL
    }
}
}
