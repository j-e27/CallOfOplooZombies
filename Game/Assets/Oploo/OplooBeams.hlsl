// Light that falls through the stained glass into the nave of Sint Matthias.
// Places are metres in the church: x along the nave, y up, z across it.
#ifndef OPLOO_BEAMS
#define OPLOO_BEAMS
// Where the light goes, for every metre across the nave. The windows stand on the side it comes from.
static const float3 beamSlope=float3(-.35,-.62,1);
static const float beamWall=-5.05;
// Colour of the light in this place, and black outside the beams. `blur` widens the edges.
half3 ChurchLight(float3 p,float blur) {
    float gone=p.z-beamWall;
    if(gone<0) return 0;
    float2 q=p.xy-beamSlope.xy*gone;
    float window=clamp(round((q.x-5.8)/4.8),0,5);
    float x=q.x-5.8-4.8*window;
    float edge=.03+blur+.018*gone;
    // Straight up to the spring of the arch, then rounded.
    float arch=1.32*sqrt(saturate(1-pow(max(0,q.y-5.86)/1.9,2)));
    float inside=smoothstep(arch+edge,arch-edge,abs(x))*smoothstep(1.89-edge,1.89+edge,q.y);
    if(inside<=0) return 0;
    // The same pattern as the panes in the wall.
    float j=round(x/.53),k=round((q.y-2.11)/.5);
    half3 glass=half3(.20,.40,1);
    if(j==0||k==5) glass=half3(1,.68,.24);
    else if(fmod(k+abs(j)+3,3)<.5) glass=half3(1,.15,.09);
    // Colours run together further from the window.
    glass=lerp(glass,half3(.62,.46,.58),saturate(.25+.05*gone+blur));
    return glass*inside*exp(-.07*gone);
}
#endif
