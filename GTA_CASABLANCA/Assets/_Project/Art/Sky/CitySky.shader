// Late-afternoon sky over the Atlantic: gradient, sun with its glow, two layers of drifting clouds lit from the sun's side.
// The horizon is the fog colour, so the far city melts into it.
Shader "GTA/City Sky"
{
    Properties
    {
        [HDR] _Zenith ("Zenith", Color) = (0.10, 0.27, 0.58, 1)
        [HDR] _Horizon ("Horizon (fog colour)", Color) = (0.86, 0.78, 0.68, 1)
        [HDR] _Glow ("Glow round the sun", Color) = (1.0, 0.62, 0.30, 1)
        [HDR] _Sun ("Sun", Color) = (24, 18, 11, 1)
        [HDR] _CloudLit ("Cloud, lit side", Color) = (1.25, 1.08, 0.90, 1)
        [HDR] _CloudShade ("Cloud, shaded side", Color) = (0.52, 0.55, 0.66, 1)
        [NoScaleOffset] _Clouds ("Cloud noise (tiles)", 2D) = "black" {}
        _Cover ("Cover", Range(0, 1)) = 0.46
        _SunDir ("Direction to the sun", Vector) = (0.4, 0.5, -0.7, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Glow, _Sun, _CloudLit, _CloudShade;
                float4 _SunDir;
                half _Cover;
            CBUFFER_END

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

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir), s = normalize(_SunDir.xyz);
                half up = saturate(d.y), toSun = saturate(dot(d, s));
                half3 c = lerp(_Horizon.rgb, _Zenith.rgb, 1 - pow(1 - up, 3.2));
                half low = 1 - up;
                c += _Glow.rgb * (pow(toSun, 5) * 0.28 * low + pow(toSun, 48) * 0.5) * saturate(d.y * 12);

                float2 uv = d.xz / (d.y + 0.16) * 0.115 + _Time.y * float2(0.0006, 0.0003);
                half n = Density(uv);
                half a = smoothstep(1 - _Cover, 1 - _Cover + 0.26, n);
                half ahead = Density(uv + s.xz * 0.018);                      // thicker towards the sun = in its own shade
                half lit = saturate(0.62 + (n - ahead) * 3.4 + pow(toSun, 8) * 0.4);
                half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, lit);
                cloud = lerp(_Horizon.rgb, cloud, smoothstep(0.02, 0.30, d.y));
                c = lerp(c, cloud, a * 0.92 * smoothstep(0.03, 0.16, d.y));

                c += _Sun.rgb * smoothstep(0.99965, 0.99985, dot(d, s)) * (1 - a * 0.9);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
