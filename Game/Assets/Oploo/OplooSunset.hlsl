// The daytime sky: near-black purple overhead, blood red and burnt orange low down, brightest on the side of the sun.
// Everything that mirrors the sky uses the same colours.
#ifndef OPLOO_SUNSET
#define OPLOO_SUNSET
// Towards the daytime sun. VillageWalk.ApplyLight turns the light the same way.
static const float3 OplooDaySun=float3(.611,.309,-.729);
half OplooSunSide(float3 ray) {
    return saturate(.5+.5*dot(ray.xz,OplooDaySun.xz)/max(.05,length(ray.xz)*length(OplooDaySun.xz)));
}
half3 OplooDaySky(float3 ray,half3 horizon) {
    float h=saturate(ray.y);
    half side=OplooSunSide(ray);
    half3 low=lerp(half3(.27,.030,.030),half3(.80,.125,.035),side);
    half3 middle=lerp(half3(.080,.011,.034),half3(.25,.018,.022),side);
    half3 sky=lerp(horizon,low,smoothstep(0,.17,h));
    sky=lerp(sky,middle,smoothstep(.10,.45,h));
    sky=lerp(sky,half3(.026,.010,.052),smoothstep(.36,.92,h));
    return sky+half3(.52,.20,.025)*pow(max(side,1e-4),5)*smoothstep(0,.05,h)*(1-smoothstep(.05,.30,h));
}
// Clouds catch the light on the side of the sun and are dark smoke elsewhere.
half3 OplooDayCloud(float3 ray) {
    half warm=pow(max(OplooSunSide(ray),1e-4),2.5)*(1-.8*smoothstep(.05,.75,ray.y));
    return lerp(half3(.038,.017,.024),half3(.78,.15,.045),warm);
}
#endif
