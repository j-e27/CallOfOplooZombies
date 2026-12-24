// The stream, the flood and the puddles. Dark silty water that mirrors the village, the sky
// and the low sun, with the ground showing through where it is shallow.
Shader "Oploo/High water" {
Properties {
    _Clouds ("Cloud cover",2D)="gray"{}
    _Ripples ("Ripple slope",2D)="gray"{}
    _Silt ("Silt",Color)=(0.066,0.078,0.046,1)
    _Flow ("Flow xyz (xz direction, speed m/s)",Vector)=(-0.69,0.72,0.35,0)
    _Chop ("Ripple strength",Range(0,2))=1
    _Murk ("Hides the bed",Range(0,1))=0
}
SubShader {
    // Transparent queue: the water samples the opaque colour and depth, so it must draw after
    // URP's opaque copy and before the OplooAir effects at Transparent+15.
    Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
    Pass {
        ZWrite On
        Cull Off
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 3.0
        #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
        TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
        TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
        CBUFFER_START(UnityPerMaterial)
        half4 _Silt;
        float4 _Flow;
        float _Chop;
        float _Murk;
        CBUFFER_END
        float _OplooDusk;

        struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;float eye:TEXCOORD1;};
        V Vert(float3 p:POSITION) {
            V o;
            o.world=TransformObjectToWorld(p);
            o.position=TransformWorldToHClip(o.world);
            o.eye=-TransformWorldToView(o.world).z;
            return o;
        }
        float2 Slope(float2 uv) { return SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,uv).rg*2-1; }
        float2 Hash(float2 p) {
            float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
            q+=dot(q,q.yzx+33.33);
            return frac((q.xx+q.yz)*q.zy);
        }
        // Rings of falling drops: one per cell, each at its own moment.
        float2 Rings(float2 p,float t) {
            float2 cell=floor(p),h=Hash(cell);
            float age=t*.9+h.x*7;
            h=Hash(cell+floor(age)*17.3);
            age=frac(age);
            float2 d=frac(p)-(.3+.4*h);
            float r=length(d),edge=r-age*.3;
            return d/max(r,.01)*sin(edge*95)*exp(-abs(edge)*38)*(1-age)*(1-age);
        }
        // The same sky as OplooSky, without its stars, over a dark rim of trees and roofs.
        half3 Sky(float3 ray) {
            half dusk=saturate(_OplooDusk);
            float height=saturate(ray.y);
            half3 zenith=lerp(half3(.083,.254,.55),half3(.023,.036,.105),dusk);
            half3 sky=lerp(unity_FogColor.rgb,zenith,smoothstep(0,.82,pow(height,.65)));
            sky+=dusk*half3(.39,.097,.012)*smoothstep(0,.042,height)*(1-smoothstep(.042,.185,height))*saturate(.51+.49*ray.x);
            float2 uv=ray.xz*float2(.086,.155)/(height+.032)+float2(_Time.y*.00075,0);
            half clouds=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
            half cover=smoothstep(.16-.13*dusk,.66-.16*dusk,clouds)*smoothstep(.02,.23,height);
            sky=lerp(sky,lerp(half3(.86,.91,.98),half3(.152,.163,.208),dusk),.72*cover);
            half3 rim=unity_FogColor.rgb*lerp(half3(.30,.33,.27),half3(.20,.21,.20),dusk);
            return lerp(rim,sky,smoothstep(.05,.24,height));
        }
        // Short march through the depth buffer, so walls, trees and lamps stand in the water.
        half4 Mirror(float3 world,float3 ray,float2 pixel) {
            float reach=.45*(.7+.6*InterleavedGradientNoise(pixel,0));
            float gone=reach;
            UNITY_LOOP
            for(int s=0;s<10;s++) {
                float4 clip=TransformWorldToHClip(world+ray*gone);
                if(clip.w<=.05) break;
                float2 uv=clip.xy/clip.w*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y=1-uv.y;
                #endif
                if(any(uv<=0)||any(uv>=1)) break;
                float raw=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r;
                float behind=clip.w-LinearEyeDepth(raw,_ZBufferParams);
                if(behind>0&&behind<reach*1.6+.25) {
                    float2 rim=smoothstep(0,.09,uv)*smoothstep(0,.09,1-uv);
                    return half4(SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv,0).rgb,rim.x*rim.y*saturate((60-gone)/20));
                }
                reach*=1.5;
                gone+=reach;
            }
            return 0;
        }
        half4 Frag(V i):SV_Target {
            float t=_Time.y;
            float3 toEye=_WorldSpaceCameraPos-i.world;
            float away=length(toEye);
            float3 v=toEye/away;
            half dusk=saturate(_OplooDusk);

            // Two sets of ripples cross each other while the current carries both along.
            float2 w=i.world.xz,flow=normalize(_Flow.xy+float2(1e-4,0))*_Flow.z*t;
            float2 a=(w-flow)*.21+float2(t*.011,t*.006);
            float2 b=(w-flow*1.35)*.57+float2(-t*.021,t*.017);
            float2 c=(w-flow*.6)*.047;
            float2 slope=Slope(a)*.55+Slope(float2(b.y,-b.x)).yx*.45+Slope(c)*.35;
            // Far ripples are smaller than a pixel and only blur the reflection.
            slope*=.17*_Chop/(1+away*.035);
            float drops=dusk*saturate(1-away/16);
            if(drops>0) slope+=(Rings(w*2.1,t)+Rings(w*2.9+.37,t+.4))*.30*drops;
            float3 n=normalize(float3(-slope.x,1,-slope.y));

            float ndv=saturate(dot(n,v));
            float fresnel=.02+.98*pow(1-ndv,5)/(1+1.2*_Chop*saturate(away/40));

            // At night the bed is black, so the surface itself has to show: it mirrors more of the sky and lamps.
            fresnel=lerp(fresnel,.36+.64*fresnel,dusk);

            // The bed bends with the ripples. Objects in front of the water never smear into it.
            float2 suv=GetNormalizedScreenSpaceUV(i.position);
            float eye=i.eye;
            float scene=LinearEyeDepth(SampleSceneDepth(suv),_ZBufferParams);
            float2 ruv=clamp(suv+n.xz*.10*saturate(5/max(eye,1))*saturate((scene-eye)*4),.002,.998);
            float bed=LinearEyeDepth(SampleSceneDepth(ruv),_ZBufferParams);
            if(bed<eye) {ruv=suv;bed=scene;}
            float path=max(0,bed-eye)*away/eye;
            half3 clear=exp(-path*half3(2.4,2.1,3.2))*(1-_Murk);

            Light sun=GetMainLight();
            half3 ambient=SampleSH(half3(0,1,0));
            half3 body=_Silt.rgb*(1+1.5*dusk)*(max(ambient,dusk*half3(.10,.12,.17))+sun.color*saturate(sun.direction.y)*.45);
            // Wet ground under a film of water is darker than dry ground.
            half3 under=lerp(body,SampleSceneColor(ruv)*half3(.70,.69,.63),clear);
            // The night grade turns anything below about .003 black. Suspended silt keeps the surface above that.
            under+=dusk*half3(.011,.015,.018);

            float3 r=reflect(-v,n);
            r=normalize(float3(r.x,abs(r.y)+.004,r.z));
            half3 mirror=Sky(r);
            // A reflection too weak to see is not worth the march.
            half4 hit=fresnel>.035?Mirror(i.world,r,i.position.xy):0;
            mirror=lerp(mirror,hit.rgb,hit.a)*(1+1.5*dusk);
            half3 col=lerp(under,mirror,fresnel);

            // The sun breaks up on the ripples: a tight core and a faint wide path.
            float ndh=saturate(dot(n,normalize(sun.direction+v)));
            col+=sun.color*(pow(ndh,700)*1.5+pow(ndh,90)*.05)*(1-hit.a);

            // A thin broken line of scum where something stands in the water.
            float rise=(scene-eye)*away/eye*v.y;
            float contact=saturate(1-rise/.05)*saturate(rise/.004)*(1-_Murk);
            float lace=smoothstep(.50,.62,SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,(w-flow*.3)*.8).b);
            col=lerp(col,half3(.30,.30,.26)*(ambient+sun.color*.3),contact*lace*.35);

            col=BlendDistanceFog(col,i.position);
            return half4(col,1);
        }
        ENDHLSL
    }
}
}
