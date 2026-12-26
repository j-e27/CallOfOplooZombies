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
    // For water that ends on the ground: the mesh UVs hold how far a point is from the edge and
    // how much it belongs to the deep part.
    _Shore ("Thins out at its edge",Range(0,1))=0
    _Drop ("Pumped out",Range(0,1))=0
    // Position (x, z), strength and reach of the light of three discharges.
    _VoltA ("Discharge",Vector)=(0,0,0,1)
    _VoltB ("Discharge",Vector)=(0,0,0,1)
    _VoltC ("Discharge",Vector)=(0,0,0,1)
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
        TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
        TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
        CBUFFER_START(UnityPerMaterial)
        half4 _Silt;
        float4 _Flow;
        float _Chop;
        float _Murk;
        float _Shore;
        float _Drop;
        float4 _VoltA,_VoltB,_VoltC;
        CBUFFER_END
        float _OplooDusk;

        struct V {float4 position:SV_POSITION;float3 world:TEXCOORD0;float eye:TEXCOORD1;float2 shore:TEXCOORD2;};
        V Vert(float3 p:POSITION,float2 shore:TEXCOORD0) {
            V o;
            o.shore=lerp(float2(1,0),shore,_Shore);
            o.world=TransformObjectToWorld(p);
            // The water sinks away below the road, first at the edges.
            o.world.y-=_Drop*(.08+.3*o.shore.y);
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
        // Light of a discharge that spreads through the silt, brightest along the veins of the ripples.
        half Volt(float4 at,float2 w,half veins) {
            float2 d=(w-at.xy)/at.w;
            float r=dot(d,d);
            return at.z*exp(-r*3)*(.35+.65*veins+1.4*exp(-r*26));
        }
        #include "Assets/Oploo/OplooMirror.hlsl"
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
            half murk=max(_Murk,.94*i.shore.y);
            half3 clear=exp(-path*half3(2.4,2.1,3.2))*(1-murk);

            Light sun=GetMainLight();
            half3 ambient=SampleSH(half3(0,1,0));
            half3 body=_Silt.rgb*(1+1.5*dusk)*(max(ambient,dusk*half3(.10,.12,.17))+sun.color*saturate(sun.direction.y)*.45);
            // Wet ground under a film of water is darker than dry ground.
            half3 under=body;
            UNITY_BRANCH
            if(_OplooPlain<1.5) under=lerp(body,SampleSceneColor(ruv)*half3(.70,.69,.63),clear);

            float3 r=reflect(-v,n);
            r=normalize(float3(r.x,abs(r.y)+.004,r.z));
            half3 mirror=Sky(r);
            // A reflection too weak to see is not worth the march.
            half4 hit=fresnel>.035?Mirror(i.world,r,i.position.xy):0;
            mirror=lerp(mirror,hit.rgb,hit.a);
            half3 col=lerp(under,mirror,fresnel);

            // The sun breaks up on the ripples: a tight core and a faint wide path.
            float ndh=saturate(dot(n,normalize(sun.direction+v)));
            col+=sun.color*(pow(ndh,700)*1.5+pow(ndh,90)*.05)*(1-hit.a);

            // A thin broken line of scum where something stands in the water.
            float rise=(scene-eye)*away/eye*v.y;
            float contact=saturate(1-rise/.05)*saturate(rise/.004)*(1-_Murk);
            // Where the water stops at a hard edge, the scum would speckle all of its shallow rim.
            if(_OplooPlain>1.5) contact*=1-_Shore;
            float lace=smoothstep(.50,.62,SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,(w-flow*.3)*.8).b);
            col=lerp(col,half3(.30,.30,.26)*(ambient+sun.color*.3),contact*lace*.35);

            UNITY_BRANCH
            if(_VoltA.z+_VoltB.z+_VoltC.z>.001) {
                half veins=1-saturate(abs(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,w*.55+slope*.6).b-.5)*7);
                half volt=Volt(_VoltA,w,veins)+Volt(_VoltB,w,veins)+Volt(_VoltC,w,veins);
                col+=volt*lerp(half3(.10,.34,1),half3(.62,.84,1),saturate(volt*.6));
            }
            col=BlendDistanceFog(col,i.position);

            // Towards its edge the water gets thinner until only wet ground is left.
            UNITY_BRANCH
            if(_Shore>.5) {
                half ragged=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,w*.31).b-.5;
                half edge=smoothstep(.10,.32,i.shore.x+.12*ragged);
                UNITY_BRANCH
                // Without a copy of the screen the water cannot thin out. It then covers all that lies under it, also a kerb.
                if(_OplooPlain>1.5) clip(edge-.45);
                else {
                    half film=edge*smoothstep(.02,.034+.03*saturate(1-away/30),max(rise,0)+.02*ragged);
                    half wet=smoothstep(0,.16,i.shore.x+.10*ragged);
                    col=lerp(SampleSceneColor(suv)*lerp(1,half3(.70,.68,.64),wet),col,film);
                }
            }
            return half4(col,1);
        }
        ENDHLSL
    }
}
}
