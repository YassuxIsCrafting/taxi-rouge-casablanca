// Dust in the air: soft puffs lit by the sky and the sun, glowing when the sun is behind them. Fades into the ground without needing the depth texture.
Shader "GTA/Tyre Dust"
{
    Properties { _SurfaceNoise ("Noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "StreetParticles.hlsl"
            TEXTURE2D(_SurfaceNoise); SAMPLER(sampler_SurfaceNoise);

            struct A { float4 pos : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 color : COLOR; float3 uvh : TEXCOORD0; half3 light : TEXCOORD1; half fog : TEXCOORD2; float2 noise : TEXCOORD3; };

            V Vert(A i)
            {
                V o; float3 p = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(p); o.color = i.color; o.uvh = float3(i.uv, p.y); o.fog = ComputeFogFactor(o.pos.z);
                half behind = saturate(dot(normalize(p - _WorldSpaceCameraPos), _MainLightPosition.xyz));
                o.light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * (SunReaches(p + float3(0, 0.3, 0)) * (0.28 + 0.5 * pow(behind, 6))) + Lamps(p);
                o.noise = i.uv * 0.35 + i.color.a * 7;      // each puff has its own pattern
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half r = length(i.uvh.xy * 2 - 1);
                half n = SAMPLE_TEXTURE2D(_SurfaceNoise, sampler_SurfaceNoise, i.noise).r;
                half a = smoothstep(1, 0.15, r + (n - 0.5) * 0.9) * smoothstep(1, 0.8, r) * saturate(i.uvh.z / 0.4);
                half3 c = MixFog(i.color.rgb * i.light, i.fog);
                return half4(c, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
