// URP Lit plus Weathered.hlsl: no surface of a single colour. The properties and the per-material layout are those of Lit, so its
// shadow and depth passes are used as they are and the SRP Batcher keeps working.
Shader "GTA/Weathered"
{
    Properties
    {
        [KeywordEnum(Plaster, Brick, Stone, Paving, Asphalt, Marking, Paint, Plain, Ashlar, Leather, Glass)] _Surf ("Surface", Float) = 0
        [NoScaleOffset] _SurfaceNoise ("Surface noise", 2D) = "gray" {}
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic (R) wall (G) canvas (B) smoothness (A)", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        [HideInInspector] _DetailAlbedoMapScale("Scale", Float) = 1.0
        [HideInInspector] _DetailNormalMapScale("Scale", Float) = 1.0
        [HideInInspector] _DetailAlbedoMap("Detail", 2D) = "linearGrey" {}
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        [HideInInspector] _Surface("__surface", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WeatheredVertex
            #pragma fragment WeatheredFragment

            #pragma shader_feature_local_fragment _SURF_PLASTER _SURF_BRICK _SURF_STONE _SURF_PAVING _SURF_ASPHALT _SURF_MARKING _SURF_PAINT _SURF_PLAIN _SURF_ASHLAR _SURF_LEATHER _SURF_GLASS _SURF_LEAF
            #pragma shader_feature_local_fragment _FOLIAGE
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Weathered.hlsl"
            #include "Foliage.hlsl"

            // vertex colour (red) = shade built into the facades: under balconies, inside window openings; white when the mesh has none
            struct ShadedAttributes { Attributes base; half4 color : COLOR; };
            struct ShadedVaryings { Varyings base; half shade : TEXCOORD12; };

            ShadedVaryings WeatheredVertex(ShadedAttributes input)
            {
                ShadedVaryings o;
                o.base = LitPassVertex(input.base);
                o.shade = input.color.r;
                return o;
            }

            half4 WeatheredFragment(ShadedVaryings shaded) : SV_Target
            {
                Varyings input = shaded.base;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if defined(_FOLIAGE)
                OpenFoliage(input.positionWS, input.positionCS.xy);
                #endif
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                half3 slope = Weather(surface, input.positionWS, normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS), input.uv, shaded.shade);
                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                data.normalWS = normalize(data.normalWS - slope);
                InitializeBakedGIData(input, data);
                half4 color = UniversalFragmentPBR(data, surface);
                #if defined(_SURF_LEAF)
                color.rgb += SunThrough(surface.albedo, input.positionWS, normalize(input.normalWS), data.viewDirectionWS);
                #endif
                color.rgb = MixFog(color.rgb, data.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        // the two depth passes of Lit, with the same opening in the leaves: ambient occlusion would keep their outline otherwise
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment Fragment
            #pragma shader_feature_local_fragment _FOLIAGE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            #include "Foliage.hlsl"

            half Fragment(Varyings input) : SV_Target
            {
                #if defined(_FOLIAGE)
                OpenFoliage(input.positionCS);
                #endif
                return DepthOnlyFragment(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment Fragment
            #pragma shader_feature_local_fragment _FOLIAGE
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            #include "Foliage.hlsl"

            void Fragment(Varyings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
                #endif
                )
            {
                #if defined(_FOLIAGE)
                OpenFoliage(input.positionCS);
                #endif
                DepthNormalsFragment(input, normal
                #ifdef _WRITE_RENDERING_LAYERS
                    , layers
                #endif
                );
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
    Fallback "Universal Render Pipeline/Lit"
}
