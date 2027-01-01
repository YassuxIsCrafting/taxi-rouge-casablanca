// Dead leaves (StreetParticles): pointed oval with its stem and ribs, both sides, the sun shining through.
Shader "GTA/Blown Leaf"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "StreetParticles.hlsl"
            UNITY_INSTANCING_BUFFER_START(Leaves)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
            UNITY_INSTANCING_BUFFER_END(Leaves)

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 uvf : TEXCOORD0; half3 n : TEXCOORD1; half4 sun : TEXCOORD2; half3 tint : TEXCOORD3; half3 lamps : TEXCOORD4; };

            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(p); o.uvf = float3(i.uv, ComputeFogFactor(o.pos.z)); o.n = TransformObjectToWorldNormal(i.n);
                o.sun = half4(_MainLightColor.rgb * SunReaches(p + _MainLightPosition.xyz * 0.15), saturate(dot(normalize(p - _WorldSpaceCameraPos), _MainLightPosition.xyz)));
                o.tint = UNITY_ACCESS_INSTANCED_PROP(Leaves, _Tint).rgb; o.lamps = Lamps(p);
                return o;
            }

            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half x = abs(i.uvf.x * 2 - 1), y = i.uvf.y * 2 - 1;
                clip((1 - y * y) * (1 - 0.3 * y) - x);
                half stem = 1 - smoothstep(0.05, 0.12, x), rib = smoothstep(0.30, 0.45, abs(frac(i.uvf.y * 6 - x * 0.7) - 0.5)) * (1 - stem);
                half3 n = normalize(i.n) * (front ? 1 : -1); half s = dot(n, _MainLightPosition.xyz);
                half3 albedo = i.tint * (1 - 0.35 * stem - 0.2 * rib);
                half through = saturate(-s) * (1 - 0.8 * stem) * (1 - 0.5 * rib) * (0.6 + 1.6 * pow(i.sun.w, 4));
                half3 c = albedo * (SampleSH(n) + i.lamps + i.sun.rgb * (saturate(s) + through * half3(1.1, 1.0, 0.4)));
                return half4(MixFog(c, i.uvf.z), 1);
            }
            ENDHLSL
        }
    }
}
