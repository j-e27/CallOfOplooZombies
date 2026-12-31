Shader "Oploo/Street glazing"
{
    Properties { _Clouds ("Cloud cover", 2D) = "gray" {} _Blinds ("Venetian blinds", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        // All passes share one material buffer, so that Unity can draw in batches.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Blinds;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Assets/Oploo/OplooRoom.hlsl"
            #include "Assets/Oploo/OplooSunset.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            float _OplooDusk,_OplooPlain;
            struct Varyings
            {
                float4 position:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float4 pane:TEXCOORD2;
                // Number of the room, or 0 for none. Middle of the pane from its left wall and floor, and the room's width.
                nointerpolation float4 room:TEXCOORD3;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float4 pane:TEXCOORD0,float4 room:TEXCOORD1)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.pane=pane;
                o.room=room;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float3 right=cross(float3(0,1,0),i.normal);
                float facing=saturate(dot(eye,i.normal));
                float2 uv=i.pane.xy, size=i.pane.zw;
                float2 offset=(uv-.5)*size;
                float3 centre=i.world-right*offset.x-float3(0,offset.y,0);
                bool furnished=i.room.x>0 && _Blinds<.5;
                float seed=furnished?i.room.x:frac(dot(centre,float3(.71,.32,.27)));
                // Project the view onto pleated linen 14 cm behind the closed glass.
                float2 cloth=uv-.14*float2(dot(eye,right),eye.y)/(max(.2,facing)*size);
                float gather=sin(saturate(cloth.y)*3.14159);
                float x=cloth.x+.013*sin(5*cloth.y+seed*9);
                float gap=abs(x-.47)-(.07+.24*seed+.07*gather);
                // Most people left their curtains open, and a few drew them.
                float4 habit=RoomHash(seed+8.1);
                if(furnished) gap=abs(x-.5)-(habit.x<.62?.37:habit.x<.86?.24:.05)-.05*gather;
                float phase=x*size.x*51+seed*31+1.4*sin(x*18+cloth.y*2)+gather*(x-.5)*5;
                float fold=.72+.16*cos(phase)+.055*cos(phase*2.15);
                float curtain=smoothstep(-.006,.006,gap);
                float3 linen=lerp(float3(.13,.105,.079),float3(.078,.095,.102),seed);
                float day=lerp(1,.065,_OplooDusk);
                // One lamp in nine still burns at night.
                float3 lamp=habit.y<.11*(1-.26*_OplooFall)?float3(1.15,.62,.25)*_OplooDusk:0;
                // Without a graphics card: curtains or a dark room, and the colour of the sky on the glass.
                UNITY_BRANCH
                if(_OplooPlain>1.5) {
                    float2 rim=min(uv,1-uv)*size;
                    float3 behind=_Blinds>.5?float3(.19,.15,.095)*day:lerp(float3(.012,.017,.02)*day+lamp*.3,linen*fold*day+lamp*linen,furnished || i.room.x==0?curtain:0);
                    behind*=lerp(.3,1,smoothstep(.06,.18,min(rim.x,rim.y)));
                    float3 up=reflect(-eye,i.normal);
                    float3 glass=unity_FogColor.rgb*smoothstep(-.05,.3,up.y);
                    return half4(BlendDistanceFog(lerp(behind,glass,.19+.76*pow(1-facing,5)),i.position),1);
                }
                float3 inside=float3(.009,.015,.018)*day;
                // Curtains hide the room behind them.
                if(furnished && curtain<1) {
                    float away=distance(_WorldSpaceCameraPos,i.world);
                    float3 space=float3(i.room.w,2.65,3.4+1.4*habit.z);
                    float3 from=float3(clamp(i.room.yz+offset,.01,space.xy-.01),0);
                    inside=Room(from,float3(-dot(eye,right),-eye.y,max(.02,facing)),space,seed,away,
                        2/(_ScreenParams.y*abs(UNITY_MATRIX_P._m11)),_OplooPlain<1.5,.85*day,lamp);
                }
                float3 room=linen*fold*(day+(furnished?lamp*1.3:0));
                // Closed slats, 35 mm apart and 3 cm behind the glass.
                float drop=offset.y-.03*eye.y/max(.2,facing);
                float slat=frac(drop/.035);
                float fine=saturate(1.6-fwidth(drop)/.0175);
                float shade=lerp(.72,.5+.5*slat-.38*smoothstep(.9,1,slat),fine);
                room=lerp(room,float3(.27,.215,.135)*shade*day,_Blinds);
                room*=.5+.5*smoothstep(.04,.78,cloth.y);
                float2 edge=min(uv,1-uv)*size;
                room*=lerp(.24,1,smoothstep(.08,.2,min(edge.x,edge.y)));
                // Behind the reveal, which only shades the curtain.
                room=_Blinds>.5?room:lerp(inside*lerp(.55,1,smoothstep(.06,.16,min(edge.x,edge.y))),room,curtain);

                // Storefronts have a recessed display instead of domestic curtains.
                if(i.room.x<0) {
                    float2 shelf=offset-.92*float2(dot(eye,right),eye.y)/max(.15,facing);
                    float2 grid=(shelf+float2(0,1.25))*float2(5,2.6);
                    float2 cell=frac(grid);
                    float4 pack=RoomHash(floor(grid.x)+floor(grid.y)*71+seed);
                    float occupied=step(.08,cell.x)*step(cell.y,.48+.41*pack.y);
                    float3 box=lerp(float3(.29,.062,.025),float3(.025,.16,.12),step(.5,pack.x));
                    box=lerp(box,float3(.62,.44,.17),step(.74,pack.z));
                    box*=.52+.48*step(.28,cell.y);
                    float3 display=lerp(float3(.017,.017,.013),box,occupied);
                    display=lerp(display,float3(.29,.26,.18),step(cell.y,.08));
                    float visible=step(0,grid.y)*step(grid.y,5)*saturate(2-distance(i.world,_WorldSpaceCameraPos)/22);
                    room=lerp(float3(.012,.017,.021),display,visible)*day;
                }

                // Approximate the village sky with its cloud field and dusk transition.
                float3 ray=reflect(-eye,i.normal);
                float h=saturate(ray.y);
                float2 skyUV=ray.xz*float2(.086,.155)/(h+.032)+float2(_Time.y*.00075,0);
                float cloud=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,skyUV).r;
                float smoke=smoothstep(.16,.66,cloud);
                float3 night=lerp(OplooNightSky(ray,float3(.050,.054,.048)),OplooNightCloud(ray,cloud),.85*smoke);
                float3 sunset=lerp(OplooDaySky(ray,float3(.31,.080,.050)),OplooDayCloud(ray),.8*smoke);
                float3 sky=lerp(sunset,night*.62,_OplooDusk);
                float3 env=lerp(float3(.035,.044,.038)*(1-.9*_OplooDusk),sky,smoothstep(.015,.23,h));
                float3 colour=lerp(room,env,.19+.76*pow(1-facing,5));
                // Two windows in five are smashed. WatchView.Ruins.Windows blackens the wall above some of them.
                if(furnished && frac(i.room.x*29)<.42) {
                    float2 q=offset-(float2(frac(seed*17),frac(seed*23))-.5)*.3*size;
                    float r=length(q),turn=(atan2(q.y,q.x)/6.2831853+.5)*13,part=floor(turn);
                    float4 here=RoomHash(seed+part*1.37+.5),next=RoomHash(seed+fmod(part+1,13)*1.37+.5);
                    float bite=lerp(here.x,next.x,turn-part)*.5+abs(turn-part-.5)*(.3+.9*here.y);
                    float hole=min(size.x,size.y)*(.24+.5*bite)-r;
                    float soft=max(.002,fwidth(r));
                    float3 gone=lerp(inside,room,.22)*(frac(i.room.x*29)<.17?.25:.8);
                    float seam=smoothstep(soft*1.5+.004,0,min(abs(turn-part),1-abs(turn-part))*6.2831853/13*r)
                        *step(hole,0)*smoothstep(-.55,0,hole);
                    colour+=(.16*seam+.3*smoothstep(soft+.008,0,abs(hole)))*day;
                    colour=lerp(colour,gone,smoothstep(-soft,soft,hole));
                }
                float streak=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,offset*float2(1.3,.09)+seed).r;
                float dust=(.018+.12*(1-smoothstep(.08,.26,edge.y)))*streak;
                colour=lerp(colour,float3(.21,.19,.15)*(1-.93*_OplooDusk),dust);
                return half4(BlendDistanceFog(colour,i.position),1);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
        Pass {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Assets/Oploo/OplooDepth.hlsl"
            ENDHLSL
        }
    }
}
