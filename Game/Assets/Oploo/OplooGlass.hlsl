// How a window breaks. Cracks run outwards from the shot, with others across them. Together they cut the
// pane into pieces. The pieces near the shot fall out first, and some stay stuck in the frame. All sizes in metres.
#ifndef OPLOO_GLASS
#define OPLOO_GLASS
#include "Assets/Oploo/OplooRoom.hlsl"

static const float GlassRays=11,GlassFirst=.034,GlassStep=1.72;

// Noise for crumbs too small to compare between computers.
float GlassGrain(float2 cell,float seed) {
    return frac(sin(dot(cell,float2(12.9898,78.233))+seed*31)*43758.547);
}
// A line of this width that fades when it gets thinner than a pixel.
float GlassLine(float away,float width,float pixel) {
    return saturate((width+pixel-abs(away))/pixel)*saturate(2*width/pixel+.12);
}
float4 GlassRay(float ray,float seed) {
    return RoomHash(seed+fmod(ray+GlassRays,GlassRays)*1.37+.5);
}
float GlassTurn(float ray,float seed) {
    return (ray+.66*(GlassRay(ray,seed).x-.5))*6.2831853/GlassRays-3.14159265;
}
// Distance to the crack that runs across between two rays, positive outside it.
float GlassAcross(float2 q,float2 a,float2 b,float part,float ring,float seed) {
    if(ring<0) return 1000;
    float size=GlassFirst*pow(GlassStep,ring);
    a*=size*(.8+.45*RoomHash(seed+ring*5.13+fmod(part+GlassRays,GlassRays)*1.71).y);
    b*=size*(.8+.45*RoomHash(seed+ring*5.13+fmod(part+1+GlassRays,GlassRays)*1.71).y);
    float2 along=b-a;
    return dot(q-a,float2(along.y,-along.x))/max(1e-5,length(along));
}
// Laminated glass, as in a windscreen, holds together.
bool GlassFallen(float ring,float part,float radius,float seed,float style) {
    if(ring<0) return true;
    if(style>1.5) return false;
    float size=GlassFirst*pow(GlassStep,ring);
    return size*(.75+.95*RoomHash(seed+3.3+ring*2.71+fmod(part+GlassRays,GlassRays)*4.19).z)<radius;
}
// Pieces that stay stuck in one side of the frame. Distance from them, positive in the open.
float GlassStuck(float along,float away,float limit,float width,float chance,float seed) {
    float u=along/width+seed*31,cell=floor(u),f=u-cell;
    float4 h=RoomHash(frac(seed*7.3+cell*.1373)+.11);
    float low=.3*h.w,top=low+(1-low)*(.12+.76*h.y);
    float high=h.x<chance?limit*(.18+.82*h.z*h.z):0;
    float side=f<top?(f-low)/(top-low):(1-f)/(1-top);
    float slope=high/max(.004,width*(f<top?top-low:1-top));
    return (away-high*saturate(side)-.003)/sqrt(1+slope*slope);
}

struct GlassBreak {
    // Positive where the glass is gone: the distance to what is left.
    float hole;
    // Brightness of the cracks and of the broken edges.
    float crack,edge;
    // How much the pieces here have come loose, and four numbers of the piece.
    float loose;
    float4 piece;
};
// offset: from the middle of the pane. shot: middle of the hole, its radius and a number of its own for the pane.
// style: 0 window glass, 1 car glass that falls into crumbs, 2 a windscreen.
GlassBreak ShatterGlass(float2 offset,float2 size,float4 shot,float style,float pixel) {
    GlassBreak o;
    float2 q=offset-shot.xy;
    float r=max(1e-4,length(q)),radius=shot.z,seed=shot.w;
    // Cracks are never quite straight.
    float turn=atan2(q.y,q.x)+.016*sin(r*13+seed*40)+.008*sin(r*37+seed*90);
    q=r*float2(cos(turn),sin(turn));
    float part=floor((turn+3.14159265)*GlassRays/6.2831853);
    if(turn<GlassTurn(part,seed)) part-=1;
    else if(turn>=GlassTurn(part+1,seed)) part+=1;
    float first=GlassTurn(part,seed),last=GlassTurn(part+1,seed);
    float2 a=float2(cos(first),sin(first)),b=float2(cos(last),sin(last));
    float ring=clamp(floor(log(r/GlassFirst)/log(GlassStep)),-1,9);
    float inner=GlassAcross(q,a,b,part,ring,seed),outer=GlassAcross(q,a,b,part,ring+1,seed);
    if(inner<0) { ring-=1; outer=inner; inner=GlassAcross(q,a,b,part,ring,seed); }
    else if(outer>=0) { ring+=1; inner=outer; outer=GlassAcross(q,a,b,part,ring+1,seed); }
    float before=r*sin(min(1.5,turn-first)),after=r*sin(min(1.5,last-turn));

    bool gone=GlassFallen(ring,part,radius,seed,style);
    float near=1000;
    if(GlassFallen(ring,part-1,radius,seed,style)!=gone) near=min(near,before);
    if(GlassFallen(ring,part+1,radius,seed,style)!=gone) near=min(near,after);
    if(GlassFallen(ring-1,part,radius,seed,style)!=gone) near=min(near,inner);
    if(GlassFallen(ring+1,part,radius,seed,style)!=gone) near=min(near,-outer);
    near=max(0,near);
    o.hole=gone?near:-near;
    o.piece=RoomHash(seed+ring*3.17+fmod(part+GlassRays,GlassRays)*2.29+7.7);

    float2 rim=size*.5-abs(offset);
    float limit=min(size.x,size.y);
    if(style<.5) {
        float2 side=sign(offset);
        float big=min(.30,limit*.42),small=min(.07,limit*.14);
        float stuck=min(GlassStuck(offset.y,rim.x,big,.31,.42,frac(seed+side.x*.21+.3)),
            GlassStuck(offset.x,rim.y,big,.27,side.y<0?.55:.35,frac(seed+side.y*.17+.6)));
        stuck=min(stuck,min(GlassStuck(offset.y,rim.x,small,.093,.5,frac(seed+side.x*.13+.4)),
            GlassStuck(offset.x,rim.y,small,.081,.6,frac(seed+side.y*.11+.8))));
        o.hole=min(o.hole,stuck);
    }
    else if(style<1.5) {
        // Crumbs the size of a fingernail in the rubber.
        float crumb=GlassGrain(floor(offset/.013),seed);
        o.hole=min(o.hole,min(rim.x,rim.y)-.006-.028*crumb*crumb);
    }

    // Cracks reach farther than the hole, each its own way, and the last ones end in the glass.
    float4 left=GlassRay(part,seed),right=GlassRay(part+1,seed);
    float2 reach=.16+radius*(1.7+3.2*float2(left.z,right.z));
    float2 fade=1-smoothstep(reach*.55,reach,r);
    float thin=.0011+.0009*o.piece.w;
    float rays=max(GlassLine(before,thin,pixel)*fade.x*(.35+.65*left.w),GlassLine(after,thin,pixel)*fade.y*(.35+.65*right.w));
    float around=radius*(1.1+.9*o.piece.y)+.05;
    float across=max(GlassLine(inner,thin,pixel)*step(r,around),GlassLine(outer,thin,pixel)*step(r*1.15,around))*(.3+.6*o.piece.z);
    // Crushed white around a bullet hole.
    float dusty=GlassGrain(floor(q/.004),seed);
    float crush=(1-smoothstep(.018,.062,r))*saturate(.25+.9*dusty-.35*saturate(pixel/.004));
    if(style>1.5) {
        float mesh=(1-smoothstep(radius*.6,radius*1.5+.05,r));
        float grain=GlassGrain(floor(q/.009),seed);
        crush=max(crush,mesh*(.14+.30*grain*grain*saturate(.018/pixel)));
        across=max(across,max(GlassLine(inner,thin,pixel),GlassLine(outer,thin,pixel))*mesh*.8);
    }
    o.crack=saturate(max(max(rays,across),crush))*step(o.hole,0);
    o.loose=saturate(1.15-r/max(.01,max(reach.x,reach.y)*.8));
    if(style>1.5) o.loose*=.35;
    // The broken side of the glass is 4 mm of bright green. How much you see of it differs for every edge.
    o.edge=GlassLine(o.hole+.0015,.0022,pixel)*(.25+.75*o.piece.x);
    return o;
}
#endif
