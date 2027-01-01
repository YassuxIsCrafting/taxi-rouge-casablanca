// Light seen in the air (AirLight.cs). Pass 0: along the ray of each pixel of a small picture, what the dusty air sends back of the sun where
// the sun reaches it (its shadow map), and of the headlights inside their cones. Pass 1: smoothing. Pass 2: added to the image.
Shader "Hidden/GTA/Air Light"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _AirSettings, _AirSun, _AirSize, _AirWay, _BeamLight, _BeamAt[8], _BeamTo[8];     // settings: steps, reach, beams; size: full / small, small size
        TEXTURE2D(_Air);

        float4 Vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
        ENDHLSL

        Pass
        {
            Name "AirLight"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_AirGaps); SAMPLER(sampler_AirGaps);

            bool Lit(float3 p)
            {
                int c = ComputeCascadeIndex(p); if (c >= 4) return true;
                float3 s = mul(_MainLightWorldToShadow[c], float4(p, 1)).xyz;
                return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, s).r > 0.5;
            }

            // dust sends the light mostly forward: bright when facing the lamp
            float Phase(float c, float g) { return (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-3), 1.5); }

            float3 Beam(float3 eye, float3 dir, float far, float3 at, float3 to, float noise)
            {
                const float Reach = 30, Cos2 = 0.964;                        // half angle 11 degrees
                float3 o = eye - at; float dd = dot(dir, to), od = dot(o, to);
                float A = dd * dd - Cos2, B = dd * od - Cos2 * dot(dir, o), C = od * od - Cos2 * dot(o, o), D = B * B - A * C;
                float t0 = 0, t1 = far;
                if (D > 0)
                {
                    float r = sqrt(D), a = (-B - r) / A, b = (-B + r) / A, lo = min(a, b), hi = max(a, b);
                    if (A < 0) { t0 = max(t0, lo); t1 = min(t1, hi); }
                    else if (dd > 0) t0 = max(t0, hi); else t1 = min(t1, lo);
                }
                else if (A < 0) return 0;
                // between the lamp and the end of the beam
                float s = abs(dd) < 1e-4 ? 1e-4 : dd, e0 = (0.02 - od) / s, e1 = (Reach - od) / s;
                t0 = max(t0, min(e0, e1)); t1 = min(t1, max(e0, e1));
                if (t1 <= t0) return 0;
                const int N = 8; float sum = 0, len = (t1 - t0) / N;
                for (int i = 0; i < N; i++)
                {
                    float3 q = o + dir * (t0 + (i + noise) * len); float h = max(dot(q, to), 0.02);
                    float side = saturate(1 - (dot(q, q) / (h * h) - 1) / (1 / Cos2 - 1)), end = saturate(1 - h / Reach);
                    sum += side * sqrt(side) * end * end / (0.6 + h * h * 0.09);
                }
                return _BeamLight.rgb * (sum * len * (1.1 + 0.15 * Phase(dot(to, -dir), 0.55)));
            }

            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 px = min(floor(pos.xy * _AirSize.xy) + 0.5, _ScaledScreenParams.xy - 0.5); float raw = LoadSceneDepth(px), ndc = raw;
                #if !UNITY_REVERSED_Z
                    ndc = raw * 2 - 1;
                #endif
                float3 eye = GetCameraPositionWS(), way = ComputeWorldSpacePosition(px / _ScaledScreenParams.xy, ndc, unity_MatrixInvVP) - eye;
                float far = length(way); float3 dir = way / max(far, 1e-4);
                float noise = frac(52.9829189 * frac(dot(floor(pos.xy), float2(0.06711056, 0.00583715)))); float3 sum = 0;

                if (_AirSun.r + _AirSun.g + _AirSun.b > 1e-5)
                {
                    int n = (int)_AirSettings.x; float end = min(far, _AirSettings.y), before = 0, lit = 0;
                    // uneven dust and cloud: the same all along the sun's way, which makes the shafts
                    float3 sunTo = _MainLightPosition.xyz, across = normalize(cross(sunTo, abs(sunTo.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0))), over = cross(across, sunTo);
                    for (int i = 0; i < n; i++)
                    {
                        // closer together near the eye
                        float u = (i + 1.0) / n, t = end * u * sqrt(u), len = t - before; float3 p = eye + dir * (before + len * noise);
                        float air = exp(-max(p.y, 0) / 45) * saturate(2 - 2 * (before + len * noise) / _AirSettings.y);
                        if (Lit(p))
                        {
                            float2 g = float2(dot(p, across), dot(p, over)) / 55 + _Time.x * 0.03;
                            lit += len * air * (0.10 + 2.6 * smoothstep(0.50, 0.66, SAMPLE_TEXTURE2D_LOD(_AirGaps, sampler_AirGaps, g, 2).r));
                        }
                        before = t;
                    }
                    sum += _AirSun.rgb * (lit * (0.12 + 0.22 * Phase(dot(dir, _MainLightPosition.xyz), 0.6)));
                }
                for (int b = 0; b < (int)_AirSettings.z; b++) sum += Beam(eye, dir, far, _BeamAt[b].xyz, _BeamTo[b].xyz, noise);
                return float4(sum, LinearEyeDepth(raw, _ZBufferParams));
            }
            ENDHLSL
        }

        Pass
        {
            Name "AirLightSmooth"
            HLSLPROGRAM
            #pragma fragment Frag
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                int2 px = pos.xy, last = (int2)_AirSize.zw - 1; float4 mid = LOAD_TEXTURE2D(_Air, px); float3 sum = mid.rgb; float all = 1;
                for (int i = -4; i <= 4; i++)
                {
                    if (i == 0) continue;
                    float4 s = LOAD_TEXTURE2D(_Air, clamp(px + (int2)_AirWay.xy * i, 0, last));
                    float w = exp(-i * i * 0.09) * saturate(1.2 - abs(s.a - mid.a) / (0.12 * mid.a + 0.2)); sum += s.rgb * w; all += w;
                }
                return float4(sum / all, mid.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AirLightAdd"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma fragment Frag
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float z = LinearEyeDepth(LoadSceneDepth(pos.xy), _ZBufferParams); float2 at = pos.xy / _AirSize.xy - 0.5, f = frac(at); int2 base = floor(at), last = (int2)_AirSize.zw - 1;
                float3 sum = 0; float all = 0;
                for (int i = 0; i < 4; i++)
                {
                    int2 o = int2(i & 1, i >> 1); float4 s = LOAD_TEXTURE2D(_Air, clamp(base + o, 0, last));
                    float w = (o.x ? f.x : 1 - f.x) * (o.y ? f.y : 1 - f.y) / (0.02 + abs(s.a - z) / z) + 1e-5; sum += s.rgb * w; all += w;
                }
                return float4(sum / all, 0);
            }
            ENDHLSL
        }
    }
}
