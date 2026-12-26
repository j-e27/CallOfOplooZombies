// Light from the sky and off nearby walls. On the levels that follow bounced light it stands ready
// for every pixel on the screen. Include after Lighting.hlsl, with #include_with_pragmas.
#ifndef OPLOO_SHADE_INCLUDED
#define OPLOO_SHADE_INCLUDED
#pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE

half3 OplooShade(half3 normal,float2 pixel)
{
    #if defined(_SCREEN_SPACE_IRRADIANCE)
        return SampleScreenSpaceGI(pixel,GetInvPreExposureMultiplier());
    #else
        return SampleSH(normal);
    #endif
}
#endif
