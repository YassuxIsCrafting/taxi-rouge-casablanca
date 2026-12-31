#ifndef GTA_FOLIAGE_INCLUDED
#define GTA_FOLIAGE_INCLUDED

// leaves between the camera and what it follows open up (xyz = followed point, w = 1 while a camera follows something)
float4 _FoliageFocus;
void OpenFoliage(float3 positionWS, float2 pixel)
{
    float3 path = _FoliageFocus.xyz - _WorldSpaceCameraPos, p = positionWS - _WorldSpaceCameraPos;
    float len = max(length(path), 0.01), along = dot(p, path / len);
    float aside = length(p - path / len * clamp(along, 0, len));
    float shown = saturate(max((aside - 2.8) / 1.2, along - len));
    clip(lerp(1, shown, _FoliageFocus.w) - InterleavedGradientNoise(pixel, 0) * 0.98 - 0.01);
}

void OpenFoliage(float4 positionCS)
{
    OpenFoliage(ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(positionCS), positionCS.z, UNITY_MATRIX_I_VP), positionCS.xy);
}
#endif
