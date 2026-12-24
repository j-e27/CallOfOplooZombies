// The shadow, depth and normals passes of a solid shader without cutouts. Include this after its
// UnityPerMaterial buffer. The passes of URP's own shaders have another buffer, and Unity then
// draws every object that borrows them the slow way.
#ifndef OPLOO_DEPTH
#define OPLOO_DEPTH
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

float3 _LightDirection;
float3 _LightPosition;

float4 ShadowVert(float3 p:POSITION,float3 n:NORMAL):SV_POSITION {
    float3 world=TransformObjectToWorld(p);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 light=normalize(_LightPosition-world);
    #else
    float3 light=_LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,TransformObjectToWorldNormal(n),light)));
}
half4 ShadowFrag():SV_Target { return 0; }

float4 DepthVert(float3 p:POSITION):SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(p)); }
half DepthFrag(float4 position:SV_POSITION):SV_Target { return position.z; }

struct NormalsVaryings { float4 position:SV_POSITION; float3 normal:TEXCOORD0; };
NormalsVaryings NormalsVert(float3 p:POSITION,float3 n:NORMAL) {
    NormalsVaryings o;
    o.position=TransformWorldToHClip(TransformObjectToWorld(p));
    o.normal=NormalizeNormalPerVertex(TransformObjectToWorldNormal(n));
    return o;
}
half4 NormalsFrag(NormalsVaryings i):SV_Target {
    return half4(PackNormalWSToTexture(NormalizeNormalPerPixel(i.normal,false)),0);
}
#endif
