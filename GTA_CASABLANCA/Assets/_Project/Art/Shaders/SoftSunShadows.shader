// Shadows of the sun (or moon) with a real penumbra: sharp where the wall meets the ground, wider and wider the further the light has
// travelled since the edge that hides it. Drawn once per pixel of the screen by URP's Screen Space Shadows feature (see
// LookSetup.SoftShadows), so that every opaque surface gets it whatever its shader.
Shader "Hidden/GTA/Soft Sun Shadows"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "SoftSunShadows"
            ZTest Always ZWrite Off Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/ImageBasedLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #if defined(_SHADOWS_SOFT_HIGH)
                #define SEARCH 16
                #define TAPS 32
            #else
                #define SEARCH 10
                #define TAPS 16
            #endif

            float _ShadowSoftness;              // half width of the penumbra for 1 m between the edge and its shadow (DayNight)
            static const float Widest = 2.5;    // metres

            float3 World(float2 px)
            {
                px = clamp(px, 0.5, _ScaledScreenParams.xy - 0.5);
                float d = LoadSceneDepth(px);
                #if !UNITY_REVERSED_Z
                    d = d * 2 - 1;
                #endif
                return ComputeWorldSpacePosition(px / _ScaledScreenParams.xy, d, unity_MatrixInvVP);
            }

            // the flattest of both sides: no false normal along the outline of things
            float3 Side(float2 px, float2 step, float3 p)
            {
                float3 a = World(px + step) - p, b = p - World(px - step);
                return dot(a, a) < dot(b, b) ? a : b;
            }

            // denser in the middle when spread = 1: thin things close by are not missed
            float2 Disc(int i, int n, float turn, float spread)
            {
                float r = pow(max(i + 0.5, 0.5) / n, spread), a = i * 2.39996323 + turn; float2 d; sincos(a, d.y, d.x); return d * r;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 px = input.positionCS.xy;
                float raw = LoadSceneDepth(px);
                #if UNITY_REVERSED_Z
                    if (raw <= 0) return 1;
                #else
                    if (raw >= 1) return 1;
                #endif
                float3 p = World(px);
                #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    int cascade = ComputeCascadeIndex(p); if (cascade >= 4) return 1;
                    float tile = 0.5;                    // 3 or 4 cascades: two by two in the map
                #else
                    int cascade = 0; float tile = 1;
                #endif
                float4x4 M = _MainLightWorldToShadow[cascade];
                float3 c = mul(M, float4(p, 1)).xyz, L = _MainLightPosition.xyz;
                float perMetre = length(M[0].xyz);       // the map is square to the light: uv for a metre
                float depthPerMetre = dot(M[2].xyz, L);  // signed: towards the light
                float3 X = M[0].xyz / perMetre, Y = M[1].xyz / perMetre;
                float texel = _MainLightShadowmapSize.x / perMetre;      // metres
                float2 from = floor(c.xy / tile) * tile + _MainLightShadowmapSize.x * 1.5, to = from + tile - _MainLightShadowmapSize.x * 3;

                // how the surface itself climbs towards the light around this point, so that it never shades itself
                float3 N = normalize(cross(Side(px, float2(0, 1), p), Side(px, float2(1, 0), p)));
                if (dot(N, GetWorldSpaceNormalizeViewDir(p)) < 0) N = -N;
                float facing = dot(N, L);
                float2 climb = abs(facing) > 0.02 ? -float2(dot(X, N), dot(Y, N)) / facing : 0;
                climb *= min(1, 12 / max(length(climb), 1e-4));

                float turn = InterleavedGradientNoise(px, 0) * TWO_PI;
                float reach = clamp(_ShadowSoftness * 120, texel * 1.5, Widest), slack = texel * 0.6 + 0.03;

                // what hides the light: only edges far enough to blur this much count, which keeps the foot of the walls sharp
                // pixels per metre here: wide penumbrae seen from close by need more samples to stay free of grain
                float zoom = _ScaledScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11) / max(LinearEyeDepth(raw, _ZBufferParams), 0.1);
                int search = zoom * reach > 60 ? SEARCH * 2 : SEARCH;
                float sum = 0, found = 0, covered = 0;
                for (int i = 0; i < search; i++)
                {
                    float2 o = Disc(i, search, turn, 1.5) * reach;
                    float z = SAMPLE_TEXTURE2D_LOD(_MainLightShadowmapTexture, sampler_PointClamp, clamp(c.xy + o * perMetre, from, to), 0).r;
                    float away = (z - c.z) / depthPerMetre - dot(o, climb);
                    if (away > slack + texel * length(climb) * 0.5)
                    {
                        covered++;
                        if (away * _ShadowSoftness + texel * 1.5 >= length(o)) { sum += away; found++; }
                    }
                }
                if (covered == 0) return 1;

                float radius = clamp(found > 0 ? sum / found * _ShadowSoftness : 0, texel * 1.2, reach), lit = 0;
                int taps = zoom * radius > 24 ? TAPS * 2 : TAPS;
                for (int k = 0; k < taps; k++)
                {
                    float2 o = Disc(k, taps, turn, 0.5) * radius;
                    float z = c.z + (dot(o, climb) + slack * 0.5) * depthPerMetre;
                    lit += SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(clamp(c.xy + o * perMetre, from, to), z));
                }
                lit /= taps;
                return LerpWhiteTo(lit, _MainLightShadowParams.x);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
