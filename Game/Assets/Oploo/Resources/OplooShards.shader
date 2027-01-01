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
            #include "Assets/Oploo/OplooGlass.hlsl"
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
                // x: 1 for glass you can look through, 2 for a loose piece. y: the sort of glass. z: 1 with a blind behind it. w: 1 for whole glass that shows the view outside.
                nointerpolation float4 kind:TEXCOORD5;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,float4 pane:TEXCOORD0,float4 room:TEXCOORD1,float4 shot:TEXCOORD2,float4 kind:TEXCOORD3)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                // Far away the gap to the pane behind it is too small for the depth buffer, so that grows with the distance.
                // Pieces on the ground may lie just under the paving. They are drawn as if they lay 5 cm higher on the same line of sight.
                o.position=TransformWorldToHClip(o.world);
                float4 front=TransformWorldToHClip(lerp(o.world,_WorldSpaceCameraPos,kind.x>1.5?.05/max(.5,_WorldSpaceCameraPos.y-o.world.y):.0009));
                o.position.z=front.z/max(1e-4,front.w)*o.position.w;
                o.normal=TransformObjectToWorldNormal(n);
                o.pane=pane;
                o.room=room;
                o.shot=shot;
                o.kind=kind;
                return o;
            }
            float3 Mirror(float3 ray)
            {
                float3 up=float3(ray.x,max(ray.y,.02),ray.z);
                float3 sky=lerp(OplooDaySky(up,float3(.31,.080,.050)),OplooNightSky(up,float3(.050,.054,.048)),_OplooDusk);
                return lerp(float3(.045,.032,.024)*(1-.85*_OplooDusk),sky,smoothstep(-.02,.09,ray.y));
            }
            // Roofs and treetops all around, as an angle above the ground.
            float Skyline(float turn,float seed)
            {
                float cell=turn*8+seed*3,part=frac(cell);
                float4 house=RoomHash(frac(floor(cell)*.1371+seed)+.13);
                float trees=.022+.010*house.w+.006*sin(turn*57+seed)+.004*sin(turn*139+2)+.003*sin(turn*331)+.002*sin(turn*787);
                float wide=.27+.2*house.y,side=abs(part-.5);
                float roof=.024+.010*house.z+.021*saturate(1-side/wide)*(house.y<.75?1:.25);
                return house.x<.62 && side<wide?max(trees,roof):trees;
            }
            // From inside a building: the sky over dark roofs and trees, with paler ones behind them.
            float3 Outdoors(float3 ray)
            {
                float turn=atan2(ray.z,ray.x),soft=max(.0008,fwidth(ray.y));
                float3 sky=Mirror(float3(ray.x,max(ray.y,.05),ray.z));
                float3 ground=lerp(float3(.040,.026,.019),float3(.085,.052,.026),saturate(-ray.y*3))*lerp(1,.08,_OplooDusk);
                float3 behind=lerp(ground,Mirror(float3(ray.x,.05,ray.z)),.42);
                float3 view=lerp(behind,sky,saturate((ray.y-Skyline(turn*1.7+.4,.37)*.8-.014)/soft+.5));
                return lerp(ground,view,saturate((ray.y-Skyline(turn,.71))/soft+.5));
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 normal=normalize(i.normal);
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float2 offset=i.pane.xy,size=i.pane.zw;
                float day=lerp(1,.065,_OplooDusk);
                half4 result;
                // A loose piece that falls or lies on the ground. pane.x is 0 in its middle and 1 along its edge.
                if(i.kind.x>1.5) {
                    if(dot(normal,eye)<0) normal=-normal;
                    float3 ray=reflect(-eye,normal);
                    float3 mirror=Mirror(ray);
                    float glint=pow(saturate(dot(ray,OplooDaySun)),60)*(1-_OplooDusk);
                    float side=smoothstep(.86,.97,i.pane.x);
                    float grazing=pow(saturate(1-dot(eye,normal)),4);
                    result=half4(lerp(mirror+glint*float3(1.6,.9,.45),float3(.42,.52,.50)*day,side*.7),
                        saturate(.20+.6*grazing+.5*side+glint)*i.pane.y);
                    return half4(BlendDistanceFog(result.rgb,i.position),result.a);
                }
                float pixel=max(.0006,.7*length(fwidth(offset)));
                GlassBreak glass=ShatterGlass(offset,size,i.shot,i.kind.y,pixel);
                float open=saturate(glass.hole/pixel+.5);

                // Every loose piece hangs at its own angle and mirrors another part of the sky.
                float3 right=cross(float3(0,1,0),normal);
                float3 tilted=normalize(normal*sign(dot(eye,normal)+1e-4)+(right*(glass.piece.x-.5)+float3(0,1,0)*(glass.piece.y-.5))*.34*glass.loose);
                float3 mirror=Mirror(reflect(-eye,tilted));
                float grazing=pow(saturate(1-abs(dot(eye,normal))),5);
                float3 cut=lerp(mirror+.10*day,float3(.40,.50,.48)*day,.6);
                float streak=saturate(max(glass.edge*.85,glass.crack*.7));
                if(i.kind.x>.5) {
                    float veil=.10+.5*grazing+.14*glass.loose*glass.piece.z;
                    result=half4(lerp(float3(.24,.29,.29)*day,mirror,saturate(grazing+.45)),(1-open)*veil);
                    result=half4(lerp(result.rgb,cut,streak),max(result.a,streak));
                }
                else {
                    float facing=max(.02,dot(eye,normal));
                    float3 inside=float3(.016,.017,.017)*day;
                    if(open>0 || i.kind.w>.5) {
                        if(i.room.x>0) {
                            float4 habit=RoomHash(i.room.x+8.1);
                            float3 lamp=habit.y<.11*(1-.26*_OplooFall)?float3(1.15,.62,.25)*_OplooDusk:0;
                            float3 space=float3(i.room.w,2.65,3.4+1.4*habit.z);
                            float3 from=float3(clamp(i.room.yz+offset,.01,space.xy-.01),0);
                            inside=Room(from,float3(-dot(eye,right),-eye.y,facing),space,i.room.x,distance(_WorldSpaceCameraPos,i.world),
                                2/(_ScreenParams.y*abs(UNITY_MATRIX_P._m11)),_OplooPlain<1.5,.8*day,lamp);
                        }
                        else if(i.room.x<0) inside=Outdoors(-eye);
                        // What is left of a blind: some slats are gone and others hang askew.
                        if(i.kind.z>.5) {
                            float drop=offset.y-.03*eye.y/max(.2,facing);
                            float4 slat=RoomHash(frac(floor(drop/.035)*.137+i.shot.w)+.19);
                            drop+=(slat.x<.3?(slat.y-.5)*.16:0)*offset.x;
                            float f=frac(drop/.035),near=length(offset-i.shot.xy)/max(.05,i.shot.z);
                            float there=step(f,.72)*step(saturate(.9-.45*near),slat.z);
                            inside=lerp(inside,float3(.27,.215,.135)*(.45+.6*f)*day,there);
                        }
                    }
                    // The wall and the glass that is left shade the edge of the hole.
                    float2 rim=size*.5-abs(offset);
                    inside*=lerp(i.room.x<0?.8:.5,1,smoothstep(0,.10,min(rim.x,rim.y)));
                    float gloss=glass.loose*(.04+.24*glass.piece.z+.3*grazing)*(1-open);
                    float3 colour=lerp(mirror,inside,open);
                    float cover=max(open,gloss);
                    if(i.kind.w>.5) {
                        // Dirty glass, darker towards its edges.
                        float grime=.72-.22*(1-smoothstep(0,.22,min(rim.x,rim.y)));
                        float3 through=inside*grime+float3(.020,.016,.013)*day;
                        colour=lerp(lerp(through,mirror,saturate(.06+grazing+gloss)),inside,open);
                        cover=1;
                    }
                    result=half4(lerp(colour,cut,streak),max(cover,streak));
                }
                clip(result.a-.004);
                return half4(BlendDistanceFog(result.rgb,i.position),result.a);
            }
            ENDHLSL
        }
    }
}
