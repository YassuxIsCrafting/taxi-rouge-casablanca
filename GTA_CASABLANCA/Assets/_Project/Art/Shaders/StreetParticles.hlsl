// Light on small things in the air: sky, sun or moon with its shadow, street lamps (same map as Weathered.hlsl).
#ifndef GTA_STREET_PARTICLES_INCLUDED
#define GTA_STREET_PARTICLES_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_LampMap); SAMPLER(sampler_LampMap);
float4 _LampRect, _NightLight;

half SunReaches(float3 p)
{
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        half c = ComputeCascadeIndex(p);
        if (c < 4) return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, mul(_MainLightWorldToShadow[c], float4(p, 1)).xyz);
    #endif
    return 1;
}

half3 Lamps(float3 p)
{
    half on = SAMPLE_TEXTURE2D_LOD(_LampMap, sampler_LampMap, (p.xz - _LampRect.xy) * _LampRect.zw, 0).r * 1.5;
    return half3(1.0, 0.60, 0.27) * (on * _NightLight.x * 1.6 * step(0, _LampRect.z - 1e-7));
}
#endif
