// The hole in a shot window, drawn just in front of the pane that is still there. Around the hole
// only the cracks show. Glass you can look through is not there any more, so for that this draws
// what is left of it and leaves the hole open. World/Glazing.cs makes the meshes.
Shader "Oploo/Shot glazing"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Assets/Oploo/OplooRoom.hlsl"
            #include "Assets/Oploo/OplooSunset.hlsl"
            float _OplooDusk,_OplooPlain;
            struct Varyings
            {
                float4 position:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                // Metres from the middle of the pane, and its size.
                float4 pane:TEXCOORD2;
                // The same room as in OplooWindow.
                nointerpolation float4 room:TEXCOORD3;
                // Middle of the hole, its radius, and a number of its own for every pane.
                nointerpolation float4 shot:TEXCOORD4;
                // One for glass you can look through.
                nointerpolation float clear:TEXCOORD5;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float4 pane:TEXCOORD0,float4 room:TEXCOORD1,float4 shot:TEXCOORD2,float4 kind:TEXCOORD3)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.pane=pane;
                o.room=room;
                o.shot=shot;
                o.clear=kind.x;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 normal=normalize(i.normal);
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float2 offset=i.pane.xy,size=i.pane.zw;
                float day=lerp(1,.065,_OplooDusk),seed=i.shot.w;
                // Thirteen points around the shot, each with its own depth.
                float2 q=offset-i.shot.xy;
                float r=length(q),wide=max(.0015,.7*length(fwidth(offset)));
                float turn=(atan2(q.y,q.x)/6.2831853+.5)*13,part=min(12,floor(turn)),along=turn-part;
                float4 here=RoomHash(seed+part*1.37+.5),next=RoomHash(seed+fmod(part+1,13)*1.37+.5);
                float bite=lerp(here.x,next.x,along)*.34+abs(along-.5)*(.16+.5*here.y);
                float hole=i.shot.z*(.66+bite)-r;
                // Some teeth stay in the frame, however often it is hit.
                float2 rim=size*.5-abs(offset);
                float walk=(rim.x<rim.y?offset.y+sign(offset.x)*size.x:offset.x+sign(offset.y)*size.y*2.3)/.13+seed*40;
                float4 tooth=RoomHash(frac(seed+floor(walk)*.137)+.21);
                float high=min(.17,min(size.x,size.y)*.24)*tooth.x*tooth.x*(1-abs(frac(walk)-tooth.y)/max(tooth.y,1-tooth.y));
                hole=min(hole,min(rim.x,rim.y)-high-.006);
                float open=smoothstep(-wide,wide,hole);
                float edge=smoothstep(wide*1.5+.006,0,abs(hole))*step(.02,r);
                // Cracks run on from the points of the hole.
                float seam=min(along,1-along)*6.2831853/13*r;
                float crack=smoothstep(wide+.0025,0,seam)*(1-open)*smoothstep(-(.25+.75*here.z)*(i.shot.z+.12),0,hole);

                float3 cut=lerp(OplooDaySky(float3(eye.x,.3,eye.z),float3(.31,.080,.050))+.16,float3(.33,.38,.42),.6)*day;
                half4 result;
                if(i.clear>.5) {
                    float grazing=pow(saturate(1-abs(dot(eye,normal))),5);
                    float3 mirror=lerp(OplooDaySky(reflect(-eye,normal),float3(.31,.080,.050)),float3(.01,.017,.04),_OplooDusk);
                    result=half4(lerp(float3(.30,.36,.37)*day,mirror,saturate(grazing+.3)),(1-open)*(.12+.55*grazing));
                    float streak=max(edge*.75,crack*.5);
                    result=half4(lerp(result.rgb,cut,streak),max(result.a,streak));
                }
                else {
                    float3 right=cross(float3(0,1,0),normal);
                    float facing=max(.02,dot(eye,normal));
                    float3 inside=float3(.009,.013,.015)*day;
                    if(i.room.x>0 && open>0) {
                        float4 habit=RoomHash(i.room.x+8.1);
                        float3 lamp=habit.y<.11?float3(1.15,.62,.25)*_OplooDusk:0;
                        float3 space=float3(i.room.w,2.65,3.4+1.4*habit.z);
                        float3 from=float3(clamp(i.room.yz+offset,.01,space.xy-.01),0);
                        inside=Room(from,float3(-dot(eye,right),-eye.y,facing),space,i.room.x,distance(_WorldSpaceCameraPos,i.world),
                            2/(_ScreenParams.y*abs(UNITY_MATRIX_P._m11)),_OplooPlain<1.5,.8*day,lamp);
                    }
                    // The wall and the glass that is left shade the edge of the hole.
                    inside*=lerp(.45,1,smoothstep(0,.09,hole));
                    float streak=max(edge*.8,crack*.55);
                    result=half4(lerp(inside,cut,streak),max(open,streak));
                }
                clip(result.a-.004);
                return half4(BlendDistanceFog(result.rgb,i.position),result.a);
            }
            ENDHLSL
        }
    }
}
