// Light that hangs in the damp air. One material draws one volume: the glow around a lamp,
// the sun between trees and houses, or the beams from the church windows.
Shader "Oploo/Haze"
{
    Properties
    {
        [HideInInspector] _Kind ("Lamp, sun or church",Float)=0
        [HideInInspector] _Lamp ("Lamp position and range",Vector)=(0,0,0,1)
        [HideInInspector] _Cone ("Lamp direction and cosine of its edge",Vector)=(0,-1,0,-2)
        [HideInInspector] _Glow ("Light",Color)=(0,0,0,0)
        [HideInInspector] _Low ("Lowest corner",Vector)=(0,0,0,0)
        [HideInInspector] _High ("Highest corner",Vector)=(1,1,1,0)
        [HideInInspector] _Clouds ("Noise",2D)="gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            // The far side of the volume, so it also shows from the inside.
            Blend One OneMinusSrcAlpha
            Cull Front ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 5.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/Oploo/OplooBeams.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lamp;
                float4 _Cone;
                float4 _Low;
                float4 _High;
                half4 _Glow;
                float _Kind;
            CBUFFER_END
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            struct Output { float4 position:SV_POSITION; float3 world:TEXCOORD0; };
            Output Vert(float3 p:POSITION)
            {
                Output o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                return o;
            }
            // Patches of thicker air that drift slowly.
            float2 CloudOffset(float3 p)
            {
                return p.xz*float2(.041,.057)+p.y*.09;
            }
            float2 CloudUV(float3 p)
            {
                return CloudOffset(p)+float2(_Time.y*.011,-_Time.y*.007);
            }
            half Damp(float2 uv)
            {
                return .55+.9*SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,uv,0).r;
            }
            half3 Around(float3 eye,float3 ray,float limit,float jitter)
            {
                float3 to=_Lamp.xyz-eye;
                float middle=dot(to,ray),range=_Lamp.w;
                float beside=dot(to,to)-middle*middle;
                if(beside>=range*range) return 0;
                float reach=sqrt(range*range-beside);
                float start=max(0,middle-reach),end=min(limit,middle+reach);
                if(end<=start) return 0;
                // Steps at equal angles seen from the lamp, so most of them fall where it is brightest.
                float b=sqrt(max(0,beside)+.014);
                float from=atan((start-middle)/b),till=atan((end-middle)/b);
                float sum=0;
                UNITY_LOOP
                for(int s=0;s<8;s++)
                {
                    float t=middle+b*tan(lerp(from,till,(s+jitter)/8));
                    float3 v=eye+ray*t-_Lamp.xyz;
                    float d=dot(v,v),fade=saturate(1-d/(range*range));
                    sum+=fade*fade*smoothstep(_Cone.w,_Cone.w+.22,dot(v,_Cone.xyz)*rsqrt(d+1e-4));
                }
                return _Glow.rgb*(sum/8*(till-from)/b*Damp(CloudUV(eye+ray*clamp(middle,start,end)))*exp(-start*.022));
            }
            float _OplooLightSteps;
            half3 Sun(float3 eye,float3 ray,float limit,float jitter)
            {
                int steps=_OplooLightSteps>0?(int)_OplooLightSteps:7;
                const float g=.62;
                float toward=dot(ray,_MainLightPosition.xyz);
                float phase=(1-g*g)/(12.566*pow(abs(1+g*g-2*g*toward),1.5));
                float reach=min(limit,_Lamp.w),sum=0;
                // March through cloud UVs along the same ray as the shadow samples.
                float2 uv=CloudUV(eye),delta=CloudOffset(ray);
                float falloff=-max(0,ray.y)*.05;
                float invSteps=rcp((float)steps);
                UNITY_LOOP
                for(int s=0;s<steps;s++)
                {
                    // Short steps close by and longer ones further away.
                    float u=(s+jitter)*invSteps,weight=sqrt(u),t=reach*u*weight;
                    float3 p=eye+ray*t;
                    float lit=GetMainLight(TransformWorldToShadowCoord(p,false),true,false).shadowAttenuation;
                    sum+=lit*weight*exp(falloff*t)*Damp(uv+delta*t)*smoothstep(1,.7,t/_Lamp.w);
                }
                return _MainLightColor.rgb*_Glow.rgb*(phase*sum*1.5*reach/steps);
            }
            half3 Church(float3 eye,float3 ray,float limit,float jitter,float2 screen,float3 across)
            {
                float3 o=TransformWorldToObject(eye),d=TransformWorldToObjectDir(ray,false);
                d=abs(d)<1e-5?1e-5:d;
                float3 a=(_Low.xyz-o)/d,b=(_High.xyz-o)/d;
                float3 first=min(a,b),last=max(a,b);
                float start=max(0,max(first.x,max(first.y,first.z)));
                float room=min(last.x,min(last.y,last.z)),end=min(limit,room);
                if(end<=start) return 0;
                half3 sum=0;
                float stride=(end-start)/22;
                UNITY_LOOP
                for(int s=0;s<22;s++)
                    sum+=ChurchLight(o+d*(start+stride*(s+jitter)),.02);
                half3 light=sum*stride*.015;
                // Where a beam lands it colours the floor and the pews.
                if(limit<room+.1)
                {
                    float3 at=o+d*limit;
                    float3 n=normalize(TransformWorldToObjectDir(across,false)+1e-9);
                    n*=dot(n,d)>0?-1:1;
                    light+=ChurchLight(at,.05)*saturate(-dot(n,normalize(beamSlope)))*2.6
                        *SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,screen,0).rgb;
                }
                return light*_Glow.rgb;
            }
            float _OplooDusk, _OplooPlain;
            half4 Mist(float3 eye,float3 ray,float limit,float jitter)
            {
                float3 o=TransformWorldToObject(eye),d=TransformWorldToObjectDir(ray,false);
                float3 a=(-.5-o)/(d+1e-8),b=(.5-o)/(d+1e-8);
                float3 lo=min(a,b),hi=max(a,b);
                float start=max(0,max(lo.x,max(lo.y,lo.z)));
                float end=min(limit,min(hi.x,min(hi.y,hi.z)));
                if(end<=start || start>75 || _OplooDusk<.01 || _OplooPlain>1.5) return 0;
                float stride=(end-start)/10,depth=0;
                for(int stepIndex=0;stepIndex<10;stepIndex++)
                {
                    float t=start+(stepIndex+jitter)*stride;
                    float3 local=o+d*t,p=eye+ray*t;
                    float2 uv=CloudUV(p);
                    float cloud=Damp(uv)+.55*Damp(uv*2.7+p.y*.19-_Time.y*.035);
                    float falloff=saturate(1-4*dot(local,local));
                    depth+=falloff*smoothstep(1.21,1.84,cloud)*saturate(t*.4);
                }
                float alpha=(1-exp(-depth*stride*.052))*saturate((75-start)/30)*_OplooDusk;
                return half4(half3(.29,.36,.46)*alpha,alpha);
            }
            half4 Frag(Output i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos,ray=normalize(i.world-eye);
                float2 screen=GetNormalizedScreenSpaceUV(i.position);
                // Metres along the ray to whatever stands in the way.
                float limit=LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams)/max(.05,-dot(ray,UNITY_MATRIX_V[2].xyz));
                float jitter=InterleavedGradientNoise(i.position.xy,0);
                // Each block of two by two pixels shares its samples, so half as many give the same soft light.
                float2 odd=fmod(floor(i.position.xy),2);
                if(_Kind>.5 && _Kind<1.5) jitter=frac(InterleavedGradientNoise(floor(i.position.xy*.5),0)+odd.x*.5+odd.y*.25);
                // The surface behind the air, taken here because every pixel has to do this.
                float3 surface=ray*limit,across=cross(ddy(surface),ddx(surface));
                if(_Kind>2.5) return Mist(eye,ray,limit,jitter);
                half3 light;
                UNITY_BRANCH
                if(_Kind<.5) light=Around(eye,ray,limit,jitter);
                else if(_Kind<1.5) light=Sun(eye,ray,limit,jitter);
                else light=Church(eye,ray,limit,jitter,screen,across);
                if(_Kind>.5 && _Kind<1.5)
                {
                    // Not across the outline of something nearby, where the air ends much sooner.
                    float2 jump=float2(ddx_fine(limit),ddy_fine(limit));
                    float same=saturate(2-(abs(jump.x)+abs(jump.y))/(.05*min(limit,_Lamp.w)+.1));
                    float2 side=(.5-odd)*same;
                    light+=ddx_fine(light)*side.x;
                    light+=ddy_fine(light)*side.y;
                }
                return half4(min(light,2),0);
            }
            ENDHLSL
        }
    }
}
