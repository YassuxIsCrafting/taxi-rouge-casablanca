// The sky of the hour: two neighbouring HDR panoramas of the day-night series mixed and turned to the sun (DayNight sets everything),
// then what moves on its own: drifting clouds lit by the same sun or moon, the discs, the stars.
Shader "GTA/City Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Cloud noise (tiles)", 2D) = "black" {}
        _Cover ("Cover", Range(0, 1)) = 0.46
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            TEXTURE2D_ARRAY(_SkyPanoramas);
            CBUFFER_START(UnityPerMaterial)
                half _Cover;
            CBUFFER_END
            float4 _SkyMix, _SkySun, _SkyDisc, _SkyMoon, _SkyCloudLit, _SkyCloudShade, _SkyHaze;

            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.cs = TransformObjectToHClip(i.p.xyz); o.dir = i.p.xyz; return o;
            }

            half Density(float2 uv)
            {
                half big = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, uv).r;
                half small = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, uv * 3.7 + 0.31).r;
                return big * 0.74 + small * 0.26;
            }

            // the panoramas have the sun's azimuth in their middle column and are symmetric about it
            half3 Panorama(float3 d)
            {
                float2 s = normalize(_SkySun.xz + float2(1e-5, 0)), h = normalize(d.xz + float2(1e-5, 0));
                float2 uv = float2(0.5 + acos(clamp(dot(s, h), -1, 1)) * INV_TWO_PI, 0.5 + asin(clamp(d.y, -1, 1)) * INV_PI);
                uv.x = min(uv.x, 1 - 0.5 / 512.0);
                half3 a = SAMPLE_TEXTURE2D_ARRAY_LOD(_SkyPanoramas, sampler_LinearClamp, uv, _SkyMix.x, 0).rgb;
                half3 b = SAMPLE_TEXTURE2D_ARRAY_LOD(_SkyPanoramas, sampler_LinearClamp, uv, _SkyMix.x + 1, 0).rgb;
                return lerp(a, b, _SkyMix.y);
            }

            half Stars(float3 d)
            {
                float3 p = d * 150, c = floor(p);
                float3 q = frac(c * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); q = frac((q.xxy + q.yzz) * q.zyx);
                float r = length(p - c - 0.25 - 0.5 * q);
                return smoothstep(0.24, 0.04, r) * step(0.965, q.x) * (0.25 + q.y * q.y);
            }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir), s = normalize(_SkySun.xyz);
                half3 c = Panorama(d);
                c += Stars(d) * _SkyMix.z * saturate(d.y * 5) * half3(0.85, 0.93, 1.1);

                float2 uv = d.xz / (max(d.y, 0) + 0.16) * 0.115 + _Time.y * float2(0.0006, 0.0003);
                half n = Density(uv), a = smoothstep(1 - _Cover, 1 - _Cover + 0.26, n);
                float3 from = s.y > -0.035 ? s : -s;                          // lit by the sun, then by the moon
                half toLight = saturate(dot(d, from)), ahead = Density(uv + from.xz * 0.018);
                half lit = saturate(0.62 + (n - ahead) * 3.4 + pow(toLight, 8) * 0.4);
                half3 cloud = lerp(_SkyCloudShade.rgb, _SkyCloudLit.rgb, lit);
                half veil = a * 0.92 * smoothstep(0.03, 0.16, d.y);
                half3 behind = c;
                c = lerp(c, lerp(behind, cloud, smoothstep(0.02, 0.30, d.y)), veil);

                half open = 1 - veil;
                c += _SkyDisc.rgb * smoothstep(0.99965, 0.99985, dot(d, s)) * open * saturate(d.y * 60 + 0.5);
                float m = dot(d, -s);
                UNITY_BRANCH if (m > 0.9996)
                {
                    float3 side = normalize(cross(s, float3(0, 1, 0))), top = cross(side, s);
                    float2 on = float2(dot(d, side), dot(d, top));
                    half seas = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, on * 9 + 0.4, 0).r;
                    c += _SkyMoon.rgb * (0.55 + 0.7 * smoothstep(0.35, 0.65, seas)) * smoothstep(0.99980, 0.99984, m) * open;
                }
                c = lerp(_SkyHaze.rgb, c, 0.25 + 0.75 * smoothstep(0, 0.05, d.y));      // the far city melts into it
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
