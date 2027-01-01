// Motion blur of the very high speeds (SpeedBlur.cs). Pass 0: the longest way travelled on the screen in each tile. Pass 1: the same with the tiles
// around. Pass 2: mean of several instants along that way; an instant counts when what it shows really passed over this pixel. Pass 3: a short smoothing
// along the trail, which removes the grain left between neighbouring pixels.
Shader "Hidden/GTA/Speed Blur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #pragma fragment Frag
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4x4 _SpeedBefore, _SpeedToCar; float4 _SpeedCarCentre, _SpeedCarHalf, _SpeedSettings;      // settings: instants, share of the frame, tile
        TEXTURE2D(_SpeedSource); TEXTURE2D(_SpeedTiles);

        float4 Vert(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

        // Way travelled on the screen while the shutter is open (pixels) by what is seen here; nothing for the player's car, which moves with the camera
        float2 Way(float2 px, float raw, out bool car)
        {
            float ndc = raw;
            #if !UNITY_REVERSED_Z
                ndc = raw * 2 - 1;
            #endif
            float2 uv = px / _ScaledScreenParams.xy; float3 p = ComputeWorldSpacePosition(uv, ndc, unity_MatrixInvVP);
            car = all(abs(mul(_SpeedToCar, float4(p, 1)).xyz - _SpeedCarCentre.xyz) < _SpeedCarHalf.xyz);
            if (car) return 0;
            float4 c = mul(_SpeedBefore, float4(p, 1)); float2 was = c.xy / max(c.w, 0.05) * 0.5 + 0.5;       // both count y upwards: URP draws into its textures that way
            float2 v = (uv - was) * _ScaledScreenParams.xy * _SpeedSettings.y; float l = length(v), most = 2 * _SpeedSettings.z;
            return l > most ? v * (most / l) : v;
        }
        float Calm(float3 c) { return 1 / (1 + max(c.r, max(c.g, c.b))); }       // one dazzling glint does not leave a spark
        ENDHLSL

        Pass
        {
            Name "SpeedTiles"
            HLSLPROGRAM
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 corner = floor(pos.xy) * _SpeedSettings.z, best = 0; float most = 0;
                for (int i = 0; i < 36; i++)
                {
                    float2 px = min(corner + floor((float2(i % 6, i / 6) + 0.5) * _SpeedSettings.z / 6) + 0.5, _ScaledScreenParams.xy - 0.5); bool car;
                    float2 v = Way(px, LoadSceneDepth(px), car); float l = dot(v, v); if (l > most) { most = l; best = v; }
                }
                return float4(best, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "SpeedAround"
            HLSLPROGRAM
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                int2 last = (int2)ceil(_ScaledScreenParams.xy / _SpeedSettings.z) - 1; float2 best = 0; float most = 0;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 v = LOAD_TEXTURE2D(_SpeedTiles, clamp((int2)pos.xy + int2(x, y), 0, last)).xy; float l = dot(v, v); if (l > most) { most = l; best = v; }
                }
                return float4(best, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "SpeedMean"
            HLSLPROGRAM
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float4 mid = LOAD_TEXTURE2D(_SpeedSource, pos.xy); float2 around = LOAD_TEXTURE2D(_SpeedTiles, (int2)(pos.xy / _SpeedSettings.z)).xy;
                if (dot(around, around) < 1) return mid;
                float raw = LoadSceneDepth(pos.xy); bool car; float2 own = Way(pos.xy, raw, car); if (car) return mid;
                float z = LinearEyeDepth(raw, _ZBufferParams), mine = length(own) * 0.5; if (mine < 1) own = around;
                float noise = frac(52.9829189 * frac(dot(floor(pos.xy), float2(0.06711056, 0.00583715)))); int n = (int)_SpeedSettings.x;
                float all = Calm(mid.rgb); float3 sum = mid.rgb * all;
                for (int i = 0; i < n; i++)
                {
                    float2 off = ((i & 1) ? around : own) * ((i + noise) / n - 0.5), at = pos.xy + off; float far = length(off);
                    if (any(at < 0) || any(at >= _ScaledScreenParams.xy)) continue;
                    at = floor(at) + 0.5; float r = LoadSceneDepth(at), s = LinearEyeDepth(r, _ZBufferParams); bool isCar; float its = length(Way(at, r, isCar)) * 0.5;
                    if (isCar) continue;
                    // in front: it counts if it went as far as here; behind: if this pixel itself went as far as there
                    float front = saturate(0.5 + (z - s) / (0.05 * z)), w = front * saturate(its - far + 1) + (1 - front) * saturate(mine - far + 1);
                    float3 c = LOAD_TEXTURE2D(_SpeedSource, at).rgb; w *= Calm(c); sum += c * w; all += w;
                }
                return float4(sum / all, mid.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "SpeedSmooth"
            HLSLPROGRAM
            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float4 mid = LOAD_TEXTURE2D(_SpeedSource, pos.xy); float2 around = LOAD_TEXTURE2D(_SpeedTiles, (int2)(pos.xy / _SpeedSettings.z)).xy;
                if (dot(around, around) < 16) return mid;
                bool car; float2 own = Way(pos.xy, LoadSceneDepth(pos.xy), car); float l = length(own); if (car || l < 2) return mid;
                float all = Calm(mid.rgb); float3 sum = mid.rgb * all; float2 dir = own / l; float reach = min(l / 12, 1.5);
                for (int i = -2; i <= 2; i++)
                {
                    float2 at = floor(pos.xy + dir * i * reach) + 0.5; if (i == 0 || any(at < 0) || any(at >= _ScaledScreenParams.xy)) continue;
                    Way(at, LoadSceneDepth(at), car); if (car) continue;
                    float3 c = LOAD_TEXTURE2D(_SpeedSource, at).rgb; float w = Calm(c); sum += c * w; all += w;
                }
                return float4(sum / all, mid.a);
            }
            ENDHLSL
        }
    }
}
