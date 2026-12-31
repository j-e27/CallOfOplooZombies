// The daytime sky: near-black purple overhead, blood red and burnt orange low down, brightest on the side of the sun.
// At night smoke covers the stars, and distant fires light it from below.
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
// How far the village has fallen: 0 at the start, 1, 2 and 3 from rounds 5, 10 and 15. Set by VillageWalk.UpdateFall.
float _OplooFall;
// Fires beyond the horizon, in the same places as the columns of smoke in Horizon.cs.
half OplooFires(float3 ray) {
    float2 d=ray.xz/max(.05,length(ray.xz));
    half4 near=saturate(half4(dot(d,float2(.407,.914)),dot(d,float2(.883,-.469)),dot(d,float2(-.839,-.545)),dot(d,float2(-.276,-.961))));
    near*=near;near*=near;near*=near;
    half4 pulse=.86+.14*sin(_Time.y*half4(.9,1.3,1.1,.7)+half4(0,2,4,1));
    return (.16+dot(near*pulse,half4(.72,1,.92,.5)))*(1+.22*_OplooFall);
}
half3 OplooNightSky(float3 ray,half3 horizon) {
    float h=saturate(ray.y);
    half fire=OplooFires(ray);
    half3 sky=lerp(horizon,half3(.050,.046,.043),smoothstep(0,.24,h));
    sky=lerp(sky,half3(.011,.011,.014),smoothstep(.16,.85,h));
    return sky+half3(.40,.085,.008)*(fire*smoothstep(0,.035,h)*exp(-h*8.5));
}
// Thick smoke: nearly black above, a dull glow where a fire burns below it.
half3 OplooNightCloud(float3 ray,half thick) {
    half low=exp(-saturate(ray.y)*4.2);
    return lerp(half3(.048,.045,.045),half3(.019,.018,.020),thick)+half3(.20,.041,.006)*(OplooFires(ray)*low*(1-.55*thick));
}
#endif
