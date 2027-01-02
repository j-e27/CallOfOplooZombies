// The eight lamps that matter most around the player, for the lowest quality level. URP looks up the lamps of every
// pixel in lists per tile and per depth, which the processor does slower than the light itself.
// Filled in by GraphicsLevel.Nearest. Include after Core.hlsl.
#ifndef OPLOO_LAMPS
#define OPLOO_LAMPS
// Place and 1/reach^2, colour and the offset of the cone, direction and the scale of the cone.
// Four more places are for lamps that are still fading out.
float4 _OplooLampAt[12],_OplooLampTone[12],_OplooLampWay[12];
float _OplooLampCount;
// `wrap` is how much of the light also reaches the side that is turned away.
half3 OplooLamps(float3 p,half3 n,half wrap) {
    half3 sum=0;
    int count=(int)_OplooLampCount;
    UNITY_LOOP
    for(int i=0;i<count;i++) {
        float3 to=_OplooLampAt[i].xyz-p;
        float gap=dot(to,to),share=gap*_OplooLampAt[i].w;
        UNITY_BRANCH
        if(share<1) {
            float near=rsqrt(max(gap,1e-4));
            float fade=(1-share*share)*near;
            float cone=saturate(dot(_OplooLampWay[i].xyz,to)*near*_OplooLampWay[i].w+_OplooLampTone[i].w);
            sum+=_OplooLampTone[i].rgb*(fade*fade*cone*cone*saturate(dot(n,to)*near*(1-wrap)+wrap));
        }
    }
    return sum;
}
#endif
