// Depth without geometry: fissures in the road, holes in walls and roofs, and cracks in brickwork.
// WatchView.RuinMesh lays flat patches over the village. Every pixel follows the view into the ground
// or the building, so a hole shifts with the viewer and its sides show how thick the wall is.
Shader "Oploo/Ruin" {
    Properties { _Noise ("Weather pattern",2D)="gray" {} }
    SubShader {
        Tags { "Queue"="Geometry+60" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Offset -2,-2
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Assets/Oploo/OplooShade.hlsl"
            #include "Assets/Oploo/OplooLamps.hlsl"

            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            float _OplooDusk,_OplooFall,_OplooPlain;

            // uv: metres along and across the patch. shape: half width, half height or depth, seed, kind.
            // The kinds are 0 a fissure, 1 one that still glows, 2 a wall, 3 a roof, 4 a crack in a wall, 5 soot and 6 old blood.
            struct V {
                float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half3 right:TEXCOORD2;
                half3 up:TEXCOORD3; float2 uv:TEXCOORD4; float2 size:TEXCOORD5; nointerpolation float2 kind:TEXCOORD6;
            };
            V Vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float2 uv:TEXCOORD0,float4 shape:TEXCOORD1)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.right=TransformObjectToWorldDir(t.xyz);
                o.up=cross(o.normal,o.right)*t.w;
                o.uv=uv;
                o.size=shape.xy;
                o.kind=shape.zw;
                return o;
            }

            static float blur;
            half Cloud(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,uv,blur).r; }
            float Hash(float n) { return frac(sin(n*12.9898)*43758.547); }
            // A line with sharp bends, between 0 and 1.
            float Jag(float x) { float i=floor(x); return lerp(Hash(i),Hash(i+1),x-i); }
            float Wander(float s,float seed)
            {
                return .56*(Jag(s*.8+seed*7)-.5)+.27*(Jag(s*2.3+seed*13)-.5)+.09*(Jag(s*8.1+seed*3)-.5);
            }

            half3 Lamps(float3 p,half3 n,float2 screen)
            {
                half3 sum=0;
                UNITY_BRANCH
                if(_OplooPlain>1.5) return OplooLamps(p,n,.25);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=p;
                inputData.normalizedScreenSpaceUV=screen;
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalPerObjectLight(lightIndex,p);
                    sum+=lamp.color*lamp.distanceAttenuation*(.25+.75*saturate(dot(n,lamp.direction)));
                LIGHT_LOOP_END
                #endif
                return sum;
            }

            // Positive inside the hole. Bricks and tiles leave a stepped rim.
            float Hole(float2 p,float2 size,float seed,float2 unit)
            {
                float row=floor(p.y/unit.y);
                float shift=.5*fmod(abs(row),2);
                float2 q=float2((floor(p.x/unit.x+shift)+.5-shift)*unit.x,(row+.5)*unit.y);
                float2 r=q/size;
                float angle=atan2(r.y,r.x)*1.909859;
                // Whole periods, so that both ends of the circle meet.
                float edge=.74+.26*sin(angle*.5235988*3+seed*5)*sin(angle*.5235988*2+seed*11)
                    +.13*(Hash(row*3.7+floor(q.x/unit.x)*1.3+seed)-.5);
                return edge-length(r);
            }

            half4 Frag(V i):SV_Target
            {
                float2 pixel=fwidth(i.uv);
                blur=max(0,log2(max(pixel.x,pixel.y)*400+1e-5));
                half3 n=normalize(i.normal),right=normalize(i.right),up=normalize(i.up);
                float3 ray=normalize(i.world-_WorldSpaceCameraPos);
                float sink=max(.04,-dot(ray,n));
                // How far the view moves sideways for each metre of depth.
                float2 slide=float2(dot(ray,right),dot(ray,up))/sink;
                float seed=i.kind.x;
                int kind=(int)(i.kind.y+.5);
                float2 screen=GetNormalizedScreenSpaceUV(i.clip);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world,false),true,false);
                half3 sky=OplooShade(n,i.clip.xy);
                half3 direct=sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation*sun.distanceAttenuation;
                half3 light=sky+direct+Lamps(i.world,n,screen);
                half3 colour=0;
                half alpha=0;

                if(kind<2 || kind==4)
                {
                    float s=i.uv.x;
                    bool wall=kind==4;
                    float scale=wall?2.1:1;
                    float middle=Wander(s*scale,seed)/scale*(wall?.75:1);
                    float ahead=Wander((s+.05)*scale,seed)/scale*(wall?.75:1);
                    float half0=i.size.x*(.45+1.1*Jag(s*.7*scale+seed*5))+(wall?.004:.022)*(Jag(s*11+seed)-.5);
                    half0=max(half0,0);
                    float q=i.uv.y-middle;
                    float soft=max(.5*fwidth(half0-abs(q)),max(pixel.y,.0015));
                    float depth=max(.02,min(i.size.y,half0*6));
                    // Both walls lean towards each other and meet at the bottom.
                    float drift=slide.y-(ahead-middle)*20*slide.x;
                    float slope=half0/depth;
                    float first=(half0-q)/max(1e-4,drift+slope),second=(half0+q)/max(1e-4,-drift+slope);
                    float down=min(drift+slope>1e-4?first:1e4,-drift+slope>1e-4?second:1e4);
                    // Outside the lip a negative depth used to amplify light exponentially
                    // at grazing angles, flashing through the antialiased edge.
                    down=clamp(down,0,depth);
                    float t=saturate(down/depth);
                    float2 at=float2(s+slide.x*down,down);
                    half grain=Cloud(at*float2(.9,2.3)+seed);
                    half3 crust=wall?half3(.33,.15,.10):half3(.13,.115,.10);
                    half3 soil=wall?half3(.10,.055,.04):lerp(half3(.085,.055,.035),half3(.03,.022,.018),t);
                    colour=lerp(crust,soil,smoothstep(.02,.07,down+.05*grain))*(.55+.9*grain);
                    colour*=light*exp(-down*(wall?16:6.5));
                    if(kind==1)
                    {
                        half heat=smoothstep(.55-.08*_OplooFall,1,t+.35*grain)*smoothstep(.42-.05*_OplooFall,.62-.05*_OplooFall,Cloud(float2(s*.047+seed,.37)));
                        heat*=.75+.25*sin(_Time.y*1.7+s*2.1+grain*9);
                        colour+=half3(1.5,.30,.035)*heat*(.35+.65*saturate(_OplooDusk));
                    }
                    half inside=smoothstep(-soft,soft,half0-abs(q))*saturate(half0*2.4/soft);
                    // Broken crumbs and a dirty rim, and hairlines that split off.
                    half rim=exp(-max(0,abs(q)-half0)*(wall?38:11))*smoothstep(0,.02,half0)*(.35+.65*Cloud(i.uv*.7+seed));
                    float side=i.uv.y-middle*.4-.42*(Jag(s*.9+seed*17)-.5);
                    half hair=(1-smoothstep(.003,.006+soft,abs(side)))*saturate(.012/soft)*step(.45,Jag(s*.31+seed*23));
                    half outside=max(rim*(wall?.5:.62),hair*.7)*smoothstep(0,.012,i.size.x);
                    colour=lerp(half3(.055,.045,.038)*light,colour,inside);
                    alpha=max(inside,outside);
                }
                else if(kind==5)
                {
                    // Widest and blackest just above the lintel, with ragged tongues.
                    float2 r=i.uv/i.size;
                    half grain=Cloud(i.uv*float2(.7,.16)+seed),fine=Cloud(i.uv*.9+seed*.3);
                    float rise=saturate(r.y/1.7);
                    float side=abs(r.x)/(1.05-.3*rise+.3*grain);
                    alpha=.95*smoothstep(1.05,.3,side)*smoothstep(1,.1,rise+.55*(grain-.35))*smoothstep(-.9,.05,r.y)*(.6+.5*fine);
                    float2 border=abs(r)/float2(1.5,1.75);
                    alpha=saturate(alpha)*smoothstep(1,.8,max(border.x,border.y));
                    colour=half3(.018,.016,.015)*light;
                }
                else if(kind==6)
                {
                    // Dried weeks ago: a ragged pool with a dark rim, and drops around it.
                    float away=length(i.uv/i.size);
                    half grain=Cloud(i.uv*.55+seed*.37),fine=Cloud(i.uv*2.3+seed*.71);
                    half body=1.12-away+.9*(grain-.5)+.35*(fine-.5);
                    half pool=smoothstep(0,.10,body);
                    half drops=smoothstep(.66,.72,Cloud(i.uv*1.7+seed*.19))*smoothstep(1.55,1,away);
                    float2 border=abs(i.uv)/(i.size*float2(1.5,1.75));
                    alpha=max(pool*(.78+.22*fine),.8*drops)*smoothstep(1,.8,max(border.x,border.y));
                    colour=lerp(half3(.055,.006,.005),half3(.19,.014,.009),smoothstep(.05,.45,body)*(.5+.7*grain))*light;
                }
                else
                {
                    bool roof=kind==3;
                    float2 unit=roof?float2(.23,.29):float2(.215,.066);
                    float thick=roof?.05:.24;
                    float rim=Hole(i.uv,i.size,seed,unit);
                    float soft=max(pixel.x,pixel.y);
                    half open=step(0,rim);
                    if(open>.5)
                    {
                        // Is the side of the hole in the way?
                        float side=-1;
                        for(int k=1;k<=6;k++)
                            if(side<0 && Hole(i.uv+slide*(thick*k/6),i.size,seed,unit)<0) side=thick*(k-.5)/6;
                        float2 behind=i.uv+slide*thick;
                        half grain=Cloud(i.uv*.8+seed);
                        if(side>=0)
                        {
                            float course=frac((i.uv.y+slide.y*side)/.066);
                            half joint=smoothstep(.06,.16,course)*smoothstep(.99,.9,course);
                            colour=roof?half3(.10,.075,.06):lerp(half3(.30,.27,.23),half3(.36,.135,.075)*(.6+.8*grain),joint);
                            colour*=light*(1-.55*side/thick);
                        }
                        else
                        {
                            float beam=-1;
                            half3 wood=half3(.17,.115,.07);
                            if(roof)
                            {
                                // Battens and rafters. A few have snapped.
                                float2 a=i.uv+slide*.06,b=i.uv+slide*.12;
                                float lath=floor(a.y/.34),rafter=floor(b.x/.62);
                                if(abs(frac(a.y/.34)-.5)*.34<.021 && Jag(a.x*1.7+lath*9+seed*31)>.36) beam=.06;
                                else if(abs(frac(b.x/.62)-.5)*.62<.042 && Hash(rafter*5+seed*3)>.2) beam=.12;
                            }
                            if(beam>=0) colour=wood*(.6+.9*Cloud(i.uv*float2(1.1,.17)+seed))*light*(roof?.72:.5);
                            else
                            {
                                // The room behind is a box, larger than the hole.
                                float2 room=float2(i.size.x+1.35,i.size.y+(roof?.9:.55));
                                float back=roof?2.1:3.1;
                                float2 wallAt=(sign(slide)*room-behind)/(abs(slide)<1e-4?1e-4:slide);
                                float far=min(back,min(wallAt.x,wallAt.y));
                                float3 q=float3(behind+slide*far,far);
                                half dust=Cloud((far==back?q.xy:far==wallAt.x?q.zy:q.xz)*.31+seed);
                                half3 paint=far==back?half3(.33,.29,.22):far==wallAt.x?half3(.27,.25,.20)
                                    :slide.y>0?half3(.24,.22,.19):half3(.15,.11,.075);
                                if(roof) paint=wood*.7;
                                paint*=.35+1.1*dust;
                                // Paper hangs from the wall in strips.
                                if(!roof && far==back) paint*=.55+.45*step(.38,Jag(q.x*3+seed*9)*.6+.4*frac(q.y*.4+.5));
                                float away=length(q.xy/(i.size+.6))+far*.55;
                                colour=paint*light*.62*exp(-away*1.02);
                            }
                        }
                        // Dark bricks around the opening keep the edge readable.
                        alpha=1;
                    }
                    else
                    {
                        // Bare, sooty masonry. The soot rises from the top of the hole.
                        float bare=Hole(i.uv,i.size*1.2,seed+.7,unit);
                        half grain=Cloud(i.uv*.63+seed*.3);
                        float2 r=i.uv/i.size;
                        float soot=exp(-max(0,-rim)*2.6)*(.35+.75*grain);
                        soot=max(soot,exp(-abs(r.x)*1.9)*smoothstep(-.1,.9,r.y)*(.3+grain)*(roof?.35:.8));
                        colour=bare>0 && !roof?half3(.21,.085,.05)*(.5+grain)*light:half3(.028,.025,.023)*light;
                        alpha=bare>0 && !roof?.86:saturate(soot)*.8;
                        // Nothing shows where the patch ends.
                        float2 border=abs(i.uv)/(i.size*float2(1.5,1.75));
                        alpha*=smoothstep(1,.72,max(border.x,border.y));
                    }
                    alpha*=saturate(1.5-soft*1.2);
                }
                clip(alpha-.004);
                colour=BlendDistanceFog(colour,i.clip);
                return half4(colour,alpha);
            }
            ENDHLSL
        }
    }
}
