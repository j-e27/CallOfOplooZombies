// A furnished room behind a closed window, without any geometry (interior mapping). Follows the
// view through the pane until it meets a wall, the floor or a piece of furniture. Metres, seen
// from the street: X to the right along the wall, Y up and Z into the house, from the room's lower left corner.
#ifndef OPLOO_ROOM
#define OPLOO_ROOM

// Without a sine, so that every graphics card gives a window the same room.
float4 RoomHash(float seed) {
    float4 p=frac(seed*float4(443.897,397.297,491.187,351.719));
    return frac(p*(p.wxyz+19.19)*float4(1.3,1.7,1.1,1.5));
}

// Soft-edged rectangle. Pixel is the width of one pixel at that distance.
float RoomPatch(float2 p,float2 centre,float2 extent,float pixel) {
    float2 d=(extent-abs(p-centre))/pixel+.5;
    return saturate(d.x)*saturate(d.y);
}

// Distance to a box along the view, or far away when it misses. Gives the face through axis.
float RoomBox(float3 from,float3 inverse,float3 low,float3 high,out float3 axis) {
    float3 a=(low-from)*inverse,b=(high-from)*inverse;
    float3 first=min(a,b),last=max(a,b);
    float enter=max(first.x,max(first.y,first.z)),leave=min(last.x,min(last.y,last.z));
    axis=step(enter,first);
    return enter<leave && enter>0?enter:1000;
}

// Dark at the skirting, corners and ceiling, and brighter close to the window.
float RoomShade(float3 p,float3 size) {
    float3 wall=min(p,size-p);
    float corner=saturate(.42+wall.x*1.5)*saturate(.42+wall.y*1.5)*saturate(.5+(size.z-p.z)*1.2);
    return corner/(1+.16*p.z*p.z);
}

// Day is the brightness of the sky, lamp that of the lamp in this room. Without detail there is
// no furniture, for the lowest level.
// Pixel is the width of one pixel per metre of distance, eye the distance to the glass.
float3 Room(float3 from,float3 ray,float3 size,float seed,float eye,float pixel,bool detail,float day,float3 lamp) {
    float4 pick=RoomHash(seed),more=RoomHash(seed+3.7);
    // No part of the view may run exactly along a wall.
    ray=(ray>=0?1:-1)*max(abs(ray),.0001);
    float3 inverse=1/ray;
    // A room is furnished around its middle. The hall has a row of tables, 3 m apart, and the view meets one of them.
    float middle=size.x*.5;
    if(size.x>6) middle=(clamp(floor((from.x+ray.x*(size.z*.45-from.z)*inverse.z)/2.96),0,floor(size.x/2.96)-1)+.5)*2.96;
    float3 ends=((ray>0?size:0)-from)*inverse;
    float reach=min(ends.x,min(ends.y,ends.z));
    float3 p=from+ray*reach;
    pixel*=eye+reach;

    // Faded paint: cream, sage, blue grey or old rose.
    float3 paint=pick.x<.4?float3(.62,.52,.36):pick.x<.6?float3(.31,.38,.27):pick.x<.8?float3(.25,.33,.38):float3(.50,.29,.23);
    float3 wood=lerp(float3(.21,.105,.05),float3(.40,.25,.13),pick.y);
    float3 colour;
    if(reach==ends.y) {
        float board=abs(frac(p.x*5)-.5)*.2;
        colour=ray.y>0?float3(.60,.58,.53):wood*(1-.45*saturate((board-.088)/pixel+.5)*saturate(.03/pixel));
        // A rug in front of the window.
        if(detail && ray.y<0 && size.x<6) {
            float2 at=p.xz-float2(middle,size.z*.45);
            float rug=RoomPatch(at,0,float2(1.05,.75),pixel),field=RoomPatch(at,0,float2(.92,.62),pixel);
            colour=lerp(colour,lerp(float3(.46,.38,.26),lerp(float3(.30,.055,.045),float3(.06,.11,.19),step(.5,more.x)),field),rug);
        }
    }
    else {
        bool back=reach==ends.z;
        float along=back?p.x:p.z;
        colour=paint;
        // Striped paper in a third of the rooms.
        if(pick.z<.34) colour*=1-.2*saturate((abs(frac(along*4)-.5)-.25)*.25/pixel+.5)*saturate(.06/pixel);
        colour=lerp(colour,float3(.56,.54,.49),saturate((.12-p.y)/pixel+.5));
        if(back) {
            // A door left open onto a dark hall, and a picture on the other side.
            float side=pick.w<.5?-1:1;
            float2 door=p.xy-float2(size.x*.5+side*(size.x*.5-.85),1.03);
            colour=lerp(colour,float3(.56,.54,.49),RoomPatch(door,0,float2(.52,1.11),pixel));
            colour=lerp(colour,float3(.018,.016,.014),RoomPatch(door,float2(0,-.04),float2(.43,1.0),pixel));
            if(detail) {
                float2 frame=p.xy-float2(size.x*.5-side*.35,1.62);
                // A classroom has a blackboard there. The hall is wider.
                bool lesson=size.x>8 && size.x<10;
                float2 canvas=lesson?float2(1.5,.56):float2(.30+.16*more.y,.27);
                colour=lerp(colour,wood*.6,RoomPatch(frame,0,canvas+.045,pixel));
                float3 scene=lerp(float3(.17,.22,.12),float3(.44,.49,.50),saturate((frame.y+.04+.05*sin(frame.x*9+seed*7))/pixel+.5));
                if(lesson) scene=float3(.045,.085,.06)+.05*saturate(sin(frame.x*5+seed*9)*sin(frame.y*4));
                colour=lerp(colour,scene,RoomPatch(frame,0,canvas,pixel));
            }
        }
    }
    float shade=RoomShade(p,size);

    if(detail) {
        // A cupboard or bookcase against a side wall, and a sofa or table with its back to the room.
        float hand=more.z<.5?0:1;
        float tall=1.25+.75*more.w,deep=.42;
        float left=hand*(size.x-deep),start=size.z-2.1;
        float3 face,other;
        float cupboard=RoomBox(from,inverse,float3(left,0,start),float3(left+deep,tall,start+1.3),face);
        bool table=size.x>6 || more.x>.55;
        float3 low=float3(middle-(table?.75:.95),table?.70:.12,size.z*.45-(table?.42:.4));
        float3 high=float3(middle+(table?.75:.95),table?.76:.46,size.z*.45+(table?.42:.45));
        float seat=RoomBox(from,inverse,low,high,other);
        float hit=min(reach,min(cupboard,seat));
        float3 cloth=pick.y<.35?float3(.20,.045,.035):pick.y<.7?float3(.08,.12,.09):float3(.17,.12,.075);
        if(hit<reach) {
            p=from+ray*hit;
            if(cupboard==hit) {
                colour=wood*.7;
                // Books or crockery on the side that faces the room.
                float2 cell=float2((p.z-start)/.065,p.y/.36);
                float shelf=frac(cell.y);
                float inside=RoomPatch(float2(p.z-start,p.y),float2(.65,tall*.5),float2(.60,tall*.5-.06),pixel)*face.x;
                float4 book=RoomHash(floor(cell.x)*.37+floor(cell.y)*2.3+seed);
                float3 spine=lerp(float3(.30,.08,.05),float3(.10,.17,.20),book.x)*(.5+book.y);
                spine=lerp(float3(.035,.024,.017),spine,step(shelf,.45+.35*book.z)*step(.12,book.w));
                spine=lerp(float3(.13,.09,.06),spine,saturate(.05/pixel));
                colour=lerp(colour,lerp(spine,wood*.7,step(shelf,.07)),inside);
            }
            else colour=table?wood*1.15:cloth;
            // Tops catch the daylight, sides stand in their own shade.
            float3 axis=cupboard==hit?face:other;
            shade=RoomShade(clamp(p,.25,size-.25),size)*(axis.y>.5?1.25:axis.z>.5?.8:.62);
            reach=hit;
        }
        // Backrest of the sofa, or the foot under the table.
        float3 under=table?float3(middle-.09,0,size.z*.45-.09):float3(low.x,.12,high.z-.02);
        float3 over=table?float3(middle+.09,.7,size.z*.45+.09):float3(high.x,.88,high.z+.2);
        float rest=RoomBox(from,inverse,under,over,other);
        if(rest<reach) {
            reach=rest;
            p=from+ray*rest;
            colour=table?wood*.7:cloth;
            shade=RoomShade(clamp(p,.25,size-.25),size)*(other.y>.5?1.2:.78);
        }
        // Contact shadow on the floor.
        if(p.y<.01) {
            float2 gap=max(0,abs(p.xz-float2(middle,size.z*.47))-(high.xz-low.xz)*.5);
            shade*=lerp(table?.72:.45,1,saturate(length(gap)*4));
        }
    }
    // A lamp hangs from the ceiling. Its light falls off faster than the daylight.
    float3 bulb=float3(middle,size.y-.62,size.z*.5),toward=bulb-p;
    float glow=(.35+.65*saturate(toward.y+.5))/(1+.9*dot(toward,toward));
    if(detail) {
        float t=(bulb.z-from.z)*inverse.z;
        float2 at=(from+ray*t).xy-bulb.xy;
        if(t<reach) {
            float cord=RoomPatch(at,float2(0,.36),float2(.012,.26),pixel);
            float cone=RoomPatch(at,0,float2(.17-.6*at.y,.1),pixel);
            colour=lerp(lerp(colour,.02,cord),float3(.60,.47,.30),cone);
            shade=lerp(shade,.5,cone);
            glow=lerp(glow,2.6,cone);
        }
    }
    return colour*(shade*day+glow*lamp);
}
#endif
