// What water mirrors: the night or day sky and the objects around it.
// Needs _Clouds and _OplooDusk, and a queue after the opaque copy.
#ifndef OPLOO_MIRROR
#define OPLOO_MIRROR
#include "Assets/Oploo/OplooSunset.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
// The same sky as OplooSky, without its moon, over a dark rim of trees and roofs.
half3 Sky(float3 ray) {
    half dusk=saturate(_OplooDusk);
    float height=saturate(ray.y);
    half3 sky=lerp(OplooDaySky(ray,unity_FogColor.rgb),OplooNightSky(ray,unity_FogColor.rgb),dusk);
    float2 uv=ray.xz*float2(.086,.155)/(height+.032)+float2(_Time.y*.00075,0);
    half clouds=SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).r;
    half cover=smoothstep(.16-.13*dusk,.66-.16*dusk,clouds)*smoothstep(.02,.23,height);
    sky=lerp(sky,lerp(OplooDayCloud(ray),OplooNightCloud(ray,clouds),dusk),lerp(.8,.9,dusk)*cover);
    half3 rim=unity_FogColor.rgb*lerp(half3(.30,.33,.27),half3(.20,.21,.20),dusk);
    return lerp(rim,sky,smoothstep(.05,.24,height));
}
// Quality level: 0 draws everything, 1 leaves out the objects mirrored in water, 2 also the mist and
// what shows through water: the lowest level makes no copy of the screen.
float _OplooPlain;
// Short march through the depth buffer, so walls, trees and lamps stand in the water.
half4 Mirror(float3 world,float3 ray,float2 pixel) {
    UNITY_BRANCH
    if(_OplooPlain>.5) return 0;
    float reach=.45*(.9+.2*InterleavedGradientNoise(pixel,0));
    float gone=reach;
    // Project the ray once. Its direction has no translation in homogeneous coordinates.
    float4 origin=TransformWorldToHClip(world);
    float4 direction=mul(UNITY_MATRIX_VP,float4(ray,0));
    UNITY_LOOP
    for(int s=0;s<10;s++) {
        float4 clip=origin+direction*gone;
        if(clip.w<=.05) break;
        float2 uv=clip.xy/clip.w*.5+.5;
        #if UNITY_UV_STARTS_AT_TOP
        uv.y=1-uv.y;
        #endif
        if(any(uv<=0)||any(uv>=1)) break;
        float raw=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r;
        float behind=clip.w-LinearEyeDepth(raw,_ZBufferParams);
        if(behind>0&&behind<reach*1.6+.25) {
            // Halve the last step a few times, so that neighbouring pixels end on the same object.
            float near=gone-reach,far=gone;
            UNITY_UNROLL
            for(int k=0;k<3;k++) {
                float middle=(near+far)*.5;
                float4 at=origin+direction*middle;
                float2 spot=at.xy/max(.05,at.w)*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                spot.y=1-spot.y;
                #endif
                float deep=LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,spot,0).r,_ZBufferParams);
                if(at.w>deep) { far=middle; uv=spot; } else near=middle;
            }
            float2 rim=smoothstep(0,.09,uv)*smoothstep(0,.09,1-uv);
            // A lamp may not fill single pixels with white.
            return half4(min(SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv,0).rgb,1.5),rim.x*rim.y*saturate((60-gone)/20));
        }
        reach*=1.5;
        gone+=reach;
    }
    return 0;
}
#endif
