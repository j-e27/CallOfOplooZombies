Shader "Oploo/Jewels"
{
    Properties
    {
        _BumpMap ("Engraving",2D)="bump"{}
        _Mask ("Surface",2D)="white"{}
        _Metal ("Polish",Color)=(1,.685,.145,1)
        _Diamond ("Diamond",Float)=0
        _Gold ("Engraved gold",Float)=0
        _Sights ("Rear and front sights",Vector)=(1,0,1,0)
        _Grip ("Grip position and angle",Vector)=(-1,0,0,0)
        _Butt ("Butt plate",Float)=-1
        _Barrel ("Barrel start",Float)=1
        _Rail ("Sight height",Float)=1
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Retain a little of the lit base coat, including light from nearby effects.
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off ZTest LEqual
            Offset -1,-1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                half4 _Metal;
                float4 _Sights,_Grip;
                float _Diamond,_Barrel,_Rail,_Gold,_Butt;
            CBUFFER_END
            struct Input { float4 position:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; };
            struct Output
            {
                float4 position:SV_POSITION;
                float3 at:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float3 world:TEXCOORD2;
                float4 tangent:TEXCOORD3;
                float2 uv:TEXCOORD4;
            };
            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.position.xyz);
                o.position=TransformWorldToHClip(o.world);
                o.at=v.position.xyz;
                o.normal=v.normal;
                o.tangent=v.tangent;
                o.uv=v.uv;
                return o;
            }
            float Hash(float2 cell)
            {
                float3 p=frac(cell.xyx*float3(.1031,.11369,.13787));
                p+=dot(p,p.yzx+19.19);
                return frac((p.x+p.y)*p.z);
            }
            float Band(float x,float width)
            {
                return exp2(-x*x*width);
            }
            half3 Polished(float3 r,float3 p,float grazing,float dark)
            {
                // Reflected sky and two long soft lights to define the bevels even indoors.
                half3 sky=GlossyEnvironmentReflection(r,.14h,1.h,true);
                float h=r.y+.22*r.x+.12*r.z+.14*p.z;
                float key=Band(h-.48,16)+1.4*Band(h-.51,360);
                float rim=Band(h+.36,100)+.78*Band(r.x-.78+.23*r.z,410);
                float sweep=Band(frac(.72*p.z+.32*p.y+.13*r.x-_Time.y*.21)-.5,210);
                // A polished top edge and a darker reflection below the rail distinguish gold from satin metals.
                if(_Gold>.5)
                {
                    key+=1.75*Band(h-.76,135)+.58*Band(h-.19,440);
                    rim*=.5;
                }
                float luminance=.073+.37*smoothstep(-.08,.24,h)+key+1.08*rim+.55*sweep+.13*grazing;
                luminance*=.79+.21*sin(15*h+3*r.x);
                half3 metal=lerp(_Metal.rgb,half3(.048,.056,.067),dark);
                half3 shine=lerp(metal,half3(1,.94,.76),.07*grazing+.22*saturate(key-1));
                if(_Gold>.5)
                {
                    shine=lerp(shine,half3(1,.86,.46),.42*saturate(key-.55));
                    luminance*=.68+.54*smoothstep(-.24,.35,h);
                }
                return shine*(luminance+.19*min(sky,2))+.06*rim;
            }
            half3 Stones(float2 grid,float3 r,float3 view,float light)
            {
                float fade=smoothstep(.29,1.1,length(fwidth(grid)));
                grid.x+=.5*fmod(abs(floor(grid.y)),2);
                float2 cell=floor(grid);
                float2 q=frac(grid)*2-1;
                float2 a=abs(q);
                float radius=max(max(a.x,a.y),.707107*(a.x+a.y));
                // Split each octagonal crown into alternating triangular facets.
                float seed=Hash(cell);
                float angle=floor(atan2(q.y,q.x+.00001)*1.27324+.5)*.785398;
                float2 facet=float2(cos(angle),sin(angle));
                float split=step(abs(dot(q,float2(-facet.y,facet.x))),.62*(radius-.39));
                float tilt=radius<.39?.13:lerp(.42,.85,split);
                float phase=seed*6.28318+dot(view,float3(2,3,4));
                float reflection=dot(facet,r.xy)*tilt+r.z*(1-tilt)+.28*sin(phase);
                float flash=Band(reflection-.29,62)+.64*Band(reflection+.42,110);
                float fire=sin(phase+reflection*5+.68*_Time.y);
                half3 tint=lerp(half3(.65,.84,1),half3(1,.88,.99),fire*.5+.5);
                half3 gem=tint*(.18+.28*seed+flash*1.27+.20*fire);
                gem+=.42*Band(radius-.43,440);
                gem=lerp(gem,half3(.031,.055,.086),smoothstep(.74,.90,radius));
                gem+=.48*Band(radius-.86,840);
                float glint=pow(saturate(sin(phase*7+_Time.y*(2.1+seed))),18);
                float star=exp2(-dot(q,q)*7)+.62*exp2(-min(a.x,a.y)*24-dot(q,q)*2);
                return lerp(gem+star*glint*3,half3(.32,.43,.63),fade)*light;
            }
            float SightMask(float3 p)
            {
                float2 distanceToSight=abs(p.z-_Sights.yw);
                float2 height=p.y-_Sights.xz;
                float2 mask=(1-smoothstep(.021,.026,distanceToSight))*smoothstep(-.009,-.005,height);
                return max(mask.x,mask.y)*(1-smoothstep(.014,.019,abs(p.x)));
            }
            half4 Frag(Output i):SV_Target
            {
                float3 baseN=normalize(i.normal);
                float3 T=i.tangent.xyz,B=cross(baseN,T)*i.tangent.w;
                float3 detail=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv));
                float3 N=TransformObjectToWorldNormal(baseN+.58*(T*detail.x+B*detail.y));
                float3 V=GetWorldSpaceNormalizeViewDir(i.world);
                float3 R=reflect(-V,N);
                float grazing=pow(1-saturate(dot(N,V)),3);
                half4 surface=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv);
                float occlusion=surface.g;
                float light=.36+.31*saturate(dot(N,GetMainLight().direction)*.5+.5)+.39*saturate(N.y+.27);
                float3 n=abs(baseN);
                float2 plane=n.x>max(n.y,n.z)?i.at.zy:n.y>n.z?i.at.zx:i.at.xy;
                // Leave the aiming notch, grip and butt plate dark even under the inspection lights.
                float gripAxis=_Grip.y+(i.at.y-_Grip.x)*_Grip.z;
                bool grip=abs(i.at.z-gripAxis)<_Grip.w && i.at.y<_Grip.x*.46;
                bool hardware=grip || i.at.z<_Butt;
                bool barrel=i.at.z>_Barrel || i.at.y>_Rail;
                float bevel=1-max(max(n.x,n.y),n.z);
                float edge=smoothstep(.06,.22,bevel);
                float recess=1-smoothstep(.59,.94,occlusion);
                float3 color=Polished(R,i.at,grazing,barrel && _Diamond<.5?1:0)*light;
                float2 grid=plane*206;
                float3 gems=0;
                if(_Diamond>.5) gems=Stones(grid,R,V,light);
                if(_Diamond>.5 && !barrel)
                {
                    // Warm mountings along rolled edges. Leave dark space around the stones.
                    float mounting=max(edge,smoothstep(.32,.78,recess));
                    color=lerp(gems,color,mounting);
                    color*=.65+.35*saturate(.55+N.y);
                }
                if(_Gold>.5 && !barrel)
                {
                    // Cross-cut guilloche and hairline brushing on the broad side plates.
                    float2 cuts=plane*float2(390,980);
                    float wave=sin(cuts.y+1.6*sin(cuts.x))*sin(cuts.y-1.6*sin(cuts.x));
                    float visibility=1-smoothstep(.9,3.8,length(fwidth(cuts)));
                    float brush=Hash(floor(plane*float2(240,3600)))-.5;
                    float etch=lerp(.98,1.16,wave)+brush*.12;
                    color*=lerp(1,etch,visibility*n.x);
                    color+=half3(1,.73,.23)*edge*(.23+.46*grazing);
                }
                float3 steel=half3(.023,.026,.032)*(.6+light+2*edge+grazing);
                if(hardware) return half4(steel*occlusion,1);
                color=lerp(color,steel,.74*recess);
                return lerp(half4(color*lerp(.12,1,occlusion),.94),half4(.014,.016,.02,1),SightMask(i.at));
            }
            ENDHLSL
        }
    }
}
