using System;
using System.IO;
using GTA.City;
using GTA.Core;
using GTA.Editor.City;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GTA.Editor
{
    /// <summary>
    /// The look of the game in one place: the day-night sky and its light, colour grading, glossy windows and paintwork,
    /// and the three quality levels (Bas, Moyen, Ultra).
    /// </summary>
    public static class LookSetup
    {
        const string SkyDir = ProjectSetup.Root + "/Art/Sky";

        [MenuItem("GTA/Look/Apply To City")]
        public static string Apply()
        {
            BuildQuality(); BuildGrading(); GlossyCity(); WeatheredSetup.Apply();
            foreach (var n in new[] { SceneNames.CityMain, SceneNames.VehicleTest, SceneNames.PlayerTest })
            {
                var scene = EditorSceneManager.OpenScene($"{ProjectSetup.ScenesDir}/{n}.unity", OpenSceneMode.Single);
                if (n == SceneNames.CityMain) LightScene();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            EditorSceneManager.OpenScene($"{ProjectSetup.ScenesDir}/{SceneNames.CityMain}.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            return "Look applied: " + string.Join(", ", QualitySettings.names);
        }

        /// <summary>Day and night of the open scene: the HDR sky series, from which sun, ambient light, haze and reflections come.</summary>
        public static void LightScene()
        {
            var sun = RenderSettings.sun;
            if (sun == null) foreach (var l in Object.FindObjectsByType<Light>()) if (l.type == LightType.Directional) sun = l;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.94f;
            sun.shadowNearPlane = 200f;                                 // keeps the true distance of the towers that shade the street from afar
            RenderSettings.reflectionIntensity = 1f;
            T One<T>(string n) where T : Component { var c = Object.FindAnyObjectByType<T>(); return c != null ? c : new GameObject(n).AddComponent<T>(); }
            One<CityReflections>("Reflections");
            var day = One<DayNight>("Day And Night");
            day.sun = sun; day.sky = SkyMaterial(); day.panoramas = Panoramas(); day.data = AssetDatabase.LoadAssetAtPath<TextAsset>(SkyDir + "/SkyCycle.json");
            day.enabled = false; day.enabled = true; EditorUtility.SetDirty(day);
            var night = One<NightLights>("Night Lights");
            night.config = AssetDatabase.LoadAssetAtPath<CityConfig>(CitySetup.ConfigPath); night.enabled = false; night.enabled = true; EditorUtility.SetDirty(night);
            var fx = One<StreetParticles>("Street Particles");
            fx.config = night.config; fx.dust = ParticleMaterial("TyreDust", "GTA/Tyre Dust"); fx.leaf = ParticleMaterial("BlownLeaf", "GTA/Blown Leaf"); EditorUtility.SetDirty(fx);
        }

        static Material ParticleMaterial(string name, string shader)
        {
            string path = "Assets/_Project/Art/City/Materials/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader); m.enableInstancing = name == "BlownLeaf";
            if (m.HasProperty("_SurfaceNoise")) m.SetTexture("_SurfaceNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(WeatheredSetup.NoisePath));
            EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- sky
        /// <summary>The series drawn by Tools/Blender/build_sky_hdri.py, one slice per height of the sun, kept in 16-bit HDR (gradients band otherwise).</summary>
        static Texture2DArray Panoramas()
        {
            const string path = SkyDir + "/SkyCycle.exr";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            int keys = SkyCycle.Parse(File.ReadAllText(SkyDir + "/SkyCycle.json")).keys.Length;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.Texture2DArray; s.flipbookColumns = 1; s.flipbookRows = keys; s.sRGBTexture = false; s.mipmapEnabled = false;
            s.wrapMode = TextureWrapMode.Clamp; s.filterMode = FilterMode.Bilinear; s.npotScale = TextureImporterNPOTScale.None; s.alphaSource = TextureImporterAlphaSource.None;
            ti.SetTextureSettings(s); ti.maxTextureSize = 4096;
            var p = ti.GetDefaultPlatformTextureSettings(); p.format = TextureImporterFormat.RGBAHalf; p.maxTextureSize = 4096; ti.SetPlatformTextureSettings(p);
            ti.SaveAndReimport();
            var t = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if (t == null || t.depth != keys) throw new Exception("SkyCycle.exr: expected " + keys + " slices");
            return t;
        }

        static Material SkyMaterial()
        {
            string noise = SkyDir + "/CloudNoise.png", path = SkyDir + "/CitySky.mat";
            if (!File.Exists(noise)) { File.WriteAllBytes(noise, CloudNoise(512)); AssetDatabase.ImportAsset(noise); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(noise);
            if (ti.sRGBTexture) { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport(); }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("GTA/City Sky")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_Clouds", AssetDatabase.LoadAssetAtPath<Texture2D>(noise));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tiling fractal noise, stretched to the full 0-1 range.</summary>
        static byte[] CloudNoise(int n)
        {
            var v = new float[n * n]; var rng = new System.Random(5); float amp = 1f, min = 9f, max = -9f;
            for (int cells = 4; cells <= 128; cells *= 2, amp *= 0.52f)
            {
                var g = new float[cells * cells]; for (int i = 0; i < g.Length; i++) g[i] = (float)rng.NextDouble();
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float fx = (float)x / n * cells, fy = (float)y / n * cells; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
                    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    float G(int a, int b) => g[b % cells * cells + a % cells];
                    v[y * n + x] += amp * Mathf.Lerp(Mathf.Lerp(G(ix, iy), G(ix + 1, iy), fx), Mathf.Lerp(G(ix, iy + 1), G(ix + 1, iy + 1), fx), fy);
                }
            }
            foreach (var f in v) { min = Mathf.Min(min, f); max = Mathf.Max(max, f); }
            var t = new Texture2D(n, n, TextureFormat.RGB24, false);
            t.SetPixels(Array.ConvertAll(v, f => Color.white * ((f - min) / (max - min))));
            var png = t.EncodeToPNG(); Object.DestroyImmediate(t);
            return png;
        }

        // ---------------------------------------------------------------- colour grading
        /// <summary>A film look: blue in the shadows, gold in the lights, a soft halo around the sun, darker edges.</summary>
        public static void BuildGrading()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.CityVolumeProfile);
            T Get<T>() where T : VolumeComponent
            {
                if (p.TryGet<T>(out var c)) return c;
                c = p.Add<T>(); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c;
            }
            Get<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var col = Get<ColorAdjustments>(); col.postExposure.Override(0.35f); col.contrast.Override(6f); col.saturation.Override(9f);
            var smh = Get<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(0.78f, 0.97f, 1.28f, 0.025f)); smh.midtones.Override(new Vector4(1.0f, 1.0f, 0.99f, 0f)); smh.highlights.Override(new Vector4(1.03f, 0.925f, 0.81f, 0f));
            var bloom = Get<Bloom>(); bloom.threshold.Override(2.5f); bloom.intensity.Override(1f); bloom.scatter.Override(0.7f); bloom.tint.Override(new Color(1f, 0.84f, 0.6f));      // above the bright sky: only the sun, its glints and the lamps glow
            bloom.highQualityFiltering.Override(false); bloom.downscale.Override(BloomDownscaleMode.Half);
            var vig = Get<Vignette>(); vig.intensity.Override(0.33f); vig.smoothness.Override(0.45f);
            foreach (var c in p.components) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(p);
        }

        // ---------------------------------------------------------------- gloss
        public static void GlossyCity()
        {
            FacadeTextureGenerator.GenerateAll(); AssetDatabase.Refresh();
            foreach (FacadeStyle s in Enum.GetValues(typeof(FacadeStyle)))
            {
                var path = $"{FacadeTextureGenerator.OutDir}/{s}_Mask.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 4; ti.streamingMipmaps = true; ti.maxTextureSize = 1024; ti.SaveAndReimport();
                for (int i = 0; ; i++)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>($"{ProjectSetup.Root}/Art/City/Materials/City_Facade_{s}_{i}.mat");
                    if (m == null) break;
                    FacadeGloss(m, s);
                }
            }
            foreach (var g in AssetDatabase.FindAssets("Paint_ t:Material", new[] { CivilianVehicleSetup.MaterialDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                m.SetFloat("_Smoothness", CivilianVehicleSetup.PaintSmoothness); m.SetFloat("_Metallic", CivilianVehicleSetup.PaintMetallic); EditorUtility.SetDirty(m);
            }
        }

        public static void FacadeGloss(Material m, FacadeStyle s)
        {
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{FacadeTextureGenerator.OutDir}/{s}_Mask.png"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_BumpScale", 1.4f);
            EditorUtility.SetDirty(m);
        }

        // ---------------------------------------------------------------- quality levels
        public static void BuildQuality()
        {
            const string dir = ProjectSetup.RenderingDir;
            Copy($"{dir}/PC_Renderer.asset", $"{dir}/Ultra_Renderer.asset"); Copy($"{dir}/PC_RPAsset.asset", $"{dir}/Ultra_RPAsset.asset");
            Pipeline($"{dir}/Mobile_RPAsset.asset", scale: 0.8f, shadowMap: 1024, distance: 110f, cascades: 2, soft: false);
            Pipeline($"{dir}/PC_RPAsset.asset", scale: 1f, shadowMap: 2048, distance: 220f, cascades: 3, soft: true);
            Pipeline($"{dir}/Ultra_RPAsset.asset", scale: 1f, shadowMap: 4096, distance: 400f, cascades: 4, soft: true);
            var ultra = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{dir}/Ultra_RPAsset.asset");
            var so = new SerializedObject(ultra);
            so.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>($"{dir}/Ultra_Renderer.asset");
            so.ApplyModifiedPropertiesWithoutUndo();
            Occlusion($"{dir}/PC_Renderer.asset", true, 1.2f, 0.6f, 1); Occlusion($"{dir}/Ultra_Renderer.asset", false, 1.4f, 0.7f, 0);

            SoftShadows($"{dir}/PC_Renderer.asset"); SoftShadows($"{dir}/Ultra_Renderer.asset");
            Air($"{dir}/Mobile_Renderer.asset", 4, 10, 100f); Air($"{dir}/PC_Renderer.asset", 3, 16, 140f); Air($"{dir}/Ultra_Renderer.asset", 2, 28, 200f);
            Speed($"{dir}/Mobile_Renderer.asset", 8); Speed($"{dir}/PC_Renderer.asset", 10); Speed($"{dir}/Ultra_Renderer.asset", 16);

            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            if (levels.arraySize < 3) levels.InsertArrayElementAtIndex(levels.arraySize - 1);       // a copy of the PC level
            string[] names = { "Bas", "Moyen", "Ultra" }; string[] assets = { "Mobile_RPAsset", "PC_RPAsset", "Ultra_RPAsset" };
            for (int i = 0; i < 3; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("name").stringValue = names[i];
                l.FindPropertyRelative("customRenderPipeline").objectReferenceValue = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>($"{dir}/{assets[i]}.asset");
                l.FindPropertyRelative("realtimeReflectionProbes").boolValue = true;
                l.FindPropertyRelative("lodBias").floatValue = i == 0 ? 1f : i == 1 ? 1.5f : 2.5f;
                l.FindPropertyRelative("skinWeights").intValue = i == 0 ? 2 : 4;
                l.FindPropertyRelative("vSyncCount").intValue = 1;
                var skip = l.FindPropertyRelative("excludedTargetPlatforms");      // the template hid its low level on Windows
                for (int k = skip.arraySize - 1; k >= 0; k--) if (skip.GetArrayElementAtIndex(k).stringValue == "Standalone") skip.DeleteArrayElementAtIndex(k);
            }
            qs.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(1, true);
        }

        static void Copy(string from, string to) { if (AssetDatabase.LoadMainAssetAtPath(to) == null) AssetDatabase.CopyAsset(from, to); }

        static void Pipeline(string path, float scale, int shadowMap, float distance, int cascades, bool soft)
        {
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            a.renderScale = scale; a.shadowDistance = distance; a.shadowCascadeCount = cascades; a.supportsHDR = true;
            var so = new SerializedObject(a);
            so.FindProperty("m_MainLightShadowmapResolution").intValue = shadowMap;
            so.FindProperty("m_SoftShadowsSupported").boolValue = soft; so.FindProperty("m_SoftShadowQuality").intValue = cascades == 4 ? 3 : 2;      // Ultra: finer penumbra
            so.FindProperty("m_ReflectionProbeBlending").boolValue = true;
            so.FindProperty("m_ReflectionProbeBoxProjection").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
        }

        /// <summary>URP's Screen Space Shadows feature with our own penumbra shader (SoftSunShadows). The class is internal to URP, hence by name.</summary>
        static void SoftShadows(string renderer)
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(renderer);
            var feature = Feature(data, typeof(ScriptableRendererFeature).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceShadows", true));
            var s = new SerializedObject(feature); s.FindProperty("m_Shader").objectReferenceValue = Shader.Find("Hidden/GTA/Soft Sun Shadows"); s.ApplyModifiedPropertiesWithoutUndo();
            feature.Create(); EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data); data.SetDirty();
        }

        /// <summary>Shafts of sun and beams of headlights.</summary>
        static void Air(string renderer, int divider, int steps, float reach)
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(renderer); var air = (AirLight)Feature(data, typeof(AirLight));
            air.shader = Shader.Find("Hidden/GTA/Air Light"); air.gaps = AssetDatabase.LoadAssetAtPath<Texture2D>(WeatheredSetup.NoisePath); air.divider = divider; air.steps = steps; air.reach = reach;
            air.Create(); EditorUtility.SetDirty(air); EditorUtility.SetDirty(data); data.SetDirty();
        }

        /// <summary>Motion blur of the very high speeds.</summary>
        static void Speed(string renderer, int instants)
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(renderer); var blur = (SpeedBlur)Feature(data, typeof(SpeedBlur));
            blur.shader = Shader.Find("Hidden/GTA/Speed Blur"); blur.instants = instants;
            blur.Create(); EditorUtility.SetDirty(blur); EditorUtility.SetDirty(data); data.SetDirty();
        }

        /// <summary>The feature of this type in the renderer, added if missing.</summary>
        static ScriptableRendererFeature Feature(ScriptableRendererData data, Type type)
        {
            ScriptableRendererFeature feature = null;
            foreach (var f in data.rendererFeatures) if (f != null && f.GetType() == type) feature = f;
            if (feature == null)
            {
                feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type); feature.name = type.Name;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data); var list = so.FindProperty("m_RendererFeatures"); var map = so.FindProperty("m_RendererFeatureMap");
                int n = list.arraySize; list.arraySize = n + 1; list.GetArrayElementAtIndex(n).objectReferenceValue = feature;
                map.arraySize = n + 1; map.GetArrayElementAtIndex(n).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return feature;
        }

        static void Occlusion(string renderer, bool half, float intensity, float radius, int blur)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(renderer))
            {
                if (o == null || o.name != "ScreenSpaceAmbientOcclusion") continue;
                var so = new SerializedObject(o);
                so.FindProperty("m_Settings.Downsample").boolValue = half; so.FindProperty("m_Settings.Intensity").floatValue = intensity;
                so.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.35f;
                so.FindProperty("m_Settings.Radius").floatValue = radius; so.FindProperty("m_Settings.BlurQuality").intValue = blur;
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(o);
            }
        }
    }
}
