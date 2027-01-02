// The even light from the sky. Include after Lighting.hlsl. Light that bounces off the street and
// off walls comes on top of it later, for the whole screen at once: see OplooBounce.shader.
#ifndef OPLOO_SHADE_INCLUDED
#define OPLOO_SHADE_INCLUDED

half3 OplooShade(half3 normal,float2 pixel)
{
    return SampleSH(normal);
}
#endif
