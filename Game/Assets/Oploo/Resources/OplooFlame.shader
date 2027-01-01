Shader "Oploo/Flame"
{
    Properties { _Noise ("Turbulence", 3D) = "white" {} _Reach ("Visible from", Float) = 86 }
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Trace from the near face to the first opaque surface or the back face.
            Cull Front ZTest Always ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);
            float _OplooDusk,_Reach;
            struct V { float4 position:SV_POSITION; float3 world:TEXCOORD0; float seed:TEXCOORD1; };
            V Vert(float3 p:POSITION)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.seed=dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(.73,.38));
                return o;
            }
            float Noise(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Noise,sampler_Noise,p/32,0).r-.5;
            }
            half4 Frag(V i):SV_Target
            {
                float3 ray=i.world-_WorldSpaceCameraPos;
                float farT=length(ray);
                if(farT>_Reach) discard;
                ray/=max(farT,.0001);
                float3 origin=TransformWorldToObject(_WorldSpaceCameraPos);
                float3 dir=TransformWorldToObjectDir(ray,false);
                float3 inv=rcp(dir+1e-7);
                float3 nearFace=min((-.5-origin)*inv,(.5-origin)*inv);
                float start=max(0,max(nearFace.x,max(nearFace.y,nearFace.z)));
                float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.position));
                float solid=LinearEyeDepth(depth,_ZBufferParams)/max(.001,-TransformWorldToViewDir(ray).z);
                float end=min(farT,solid);
                if(end<=start) discard;

                // Local metres relative to the bonnet. Hot gas rises quickly and
                // spreads into slower, wind-blown smoke as it cools.
                float3 size=float3(3.2,4,3.2);
                float3 delta=dir*size;
                float3 basePos=origin*size+float3(0,1.85,0);
                int steps=farT<12?28:_Reach>86?22:14;
                float dt=(end-start)/steps;
                float jitter=frac(52.982*frac(dot(i.position.xy,float2(.06711,.00584))));
                float3 p=basePos+delta*(start+dt*jitter);
                float t=_Time.y;
                float3 rgb=0;
                float trans=1;
                [loop] for(int j=0;j<steps;j++,p+=delta*dt)
                {
                    float h=max(0,p.y);
                    // Wind shear builds with height. Pulses travel from the bonnet into the plume.
                    float pulse=sin(t*6.4-h*5+i.seed)*.11+sin(t*11.7-h*7)*.065;
                    float2 wind=float2(.14+.07*sin(t*1.7+i.seed),.052*cos(t*2.3));
                    float2 axis=p.xz-wind*h*(.5+.4*h);
                    float2 radius=float2(.68,.37)+h*float2(.072,.16);
                    float r=length(axis/radius);
                    if(p.y<-.08 || r>1.5) continue;
                    float3 q=float3(axis.x*5.2+i.seed,h*2.25-t*3.15,axis.y*3.7);
                    float bend=Noise(q*.62+float3(0,t*.4,2));
                    q.xz+=bend*float2(1.3,-.84);
                    float eddy=Noise(q)+.5*Noise(q*2.36+t*.51)+.23*Noise(q*5.17-t*.91);
                    float envelope=(1-smoothstep(1.1,1.48,r))*smoothstep(-.08,.04,p.y);
                    // Separate fuel sources across the seams of the engine bay.
                    // Stretch the fine turbulence vertically so wisps shear away.
                    float2 jet=axis+float2(bend,.45*eddy)*(.14+h*.46);
                    jet.x+=h*(.085*sin(h*9.1-t*6+i.seed)+.041*sin(h*16-t*9.8));
                    float centre=length(jet*float2(2.75,3.8));
                    float left=length((jet+float2(.45,.095))*float2(3.9,5.6));
                    float right=length((jet-float2(.38,.057))*float2(4.5,5.2));
                    float fuel=max(1.05-centre-.77*h,max(1.04-left-1.08*h,1.08-right-1.21*h));
                    float curl=Noise(q*float3(2.7,.76,1.3)+eddy*.61);
                    float heat=fuel+pulse+eddy*1.08+bend*.55+curl*.78;
                    float burn=smoothstep(.02,.17,heat)*envelope*(1-smoothstep(1.15,1.73,h));
                    float soot=saturate(.89-r+eddy*.83)*smoothstep(.38,1.24,h)
                              *(1-smoothstep(1.7,3.78,h))*envelope;
                    float flame=burn*(3.6+3.1*saturate(heat));
                    float smoke=soot*(1.9+.68*eddy);
                    float density=flame+smoke;
                    float opacity=1-exp(-density*dt);
                    float3 hot=lerp(float3(.84,.021,.001),float3(2.45,.42,.015),smoothstep(.08,.47,heat));
                    hot=lerp(hot,float3(4.2,2.75,.97),smoothstep(.48,.97,heat));
                    float3 ash=lerp(float3(.092,.091,.087),float3(.021,.022,.028),_OplooDusk)
                              +float3(.45,.088,.012)*saturate(1.45-h);
                    rgb+=trans*opacity*(hot*flame+ash*smoke)/max(.0001,density);
                    trans*=1-opacity;
                    if(trans<.015) break;
                }
                return half4(rgb,1-trans)*saturate((_Reach-farT)/35);
            }
            ENDHLSL
        }
    }
}
