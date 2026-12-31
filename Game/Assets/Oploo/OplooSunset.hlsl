// The daytime sky: deep purple overhead, red and gold low down, warmest on the side of the sun.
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
    half3 low=lerp(half3(.37,.066,.19),half3(.86,.125,.085),side);
    half3 middle=lerp(half3(.135,.022,.17),half3(.33,.033,.155),side);
    half3 sky=lerp(horizon,low,smoothstep(0,.17,h));
    sky=lerp(sky,middle,smoothstep(.10,.45,h));
    sky=lerp(sky,half3(.040,.014,.125),smoothstep(.36,.92,h));
    return sky+half3(.52,.20,.025)*pow(max(side,1e-4),5)*smoothstep(0,.05,h)*(1-smoothstep(.05,.30,h));
}
// Clouds catch the light on the side of the sun and are dark violet elsewhere.
half3 OplooDayCloud(float3 ray) {
    half warm=pow(max(OplooSunSide(ray),1e-4),2.5)*(1-.8*smoothstep(.05,.75,ray.y));
    return lerp(half3(.145,.045,.155),half3(1.05,.25,.17),warm);
}
#endif
