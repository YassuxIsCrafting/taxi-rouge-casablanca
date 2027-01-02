using System;
using System.IO;
using GTA.City;
using GTA.Editor.City;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GTA.Editor
{
    /// <summary>
    /// GTA/Look/Weather Every Surface: gives the materials of the city, the street furniture and the cars the GTA/Weathered shader,
    /// which varies each surface with noise at several scales (bricks one by one, stained render, worn stone, canvas, paint).
    /// </summary>
    public static class WeatheredSetup
    {
        public enum Surf { Plaster, Brick, Stone, Paving, Asphalt, Marking, Paint, Plain, Ashlar, Leather, Glass, Leaf }

        public const string ShaderName = "GTA/Weathered";
        public const string NoisePath = ProjectSetup.Root + "/Art/Shaders/SurfaceNoise.png";
        const string CityMats = ProjectSetup.Root + "/Art/City/Materials/";

        /// <summary>Smoothness of each material, from matt (0) to mirror (1): earth and render stay matt, worn stone is satin. 1 = a texture decides.</summary>
        static readonly (string name, Surf surf, float smooth)[] City =
        {
            ("City_Asphalt", Surf.Asphalt, 0.26f), ("City_DistantRoad", Surf.Asphalt, 0.15f), ("City_Marking", Surf.Marking, 0.35f), ("City_Sidewalk", Surf.Paving, 0.22f),
            ("City_Kerb", Surf.Stone, 0.18f), ("City_Concrete", Surf.Stone, 0.1f), ("City_Docks", Surf.Stone, 0.1f), ("City_Roof", Surf.Stone, 0.08f), ("City_Cobbles", Surf.Stone, 0.3f),
            ("City_Plaza", Surf.Stone, 0.42f), ("City_Sand", Surf.Stone, 0.04f), ("City_Grass", Surf.Plain, 0.05f), ("City_DistantGround", Surf.Stone, 0.05f),
            ("City_MedinaWall", Surf.Ashlar, 0.06f), ("City_Skyline", Surf.Plain, 1f), ("Vehicle_Taxi", Surf.Paint, 1f),
        };

        /// <summary>The cars' and the suitcases' own materials.</summary>
        static readonly (string name, Surf surf, float smooth, float metal)[] Parts =
        {
            ("Car_Glass", Surf.Glass, .97f, 0f), ("Car_Lamp", Surf.Glass, .94f, 0f), ("Car_RedLamp", Surf.Glass, .92f, 0f), ("Car_Amber", Surf.Glass, .92f, 0f),
            ("Police_LightOff", Surf.Glass, .92f, 0f), ("Police_LightOn", Surf.Glass, .92f, 0f), ("Car_Chrome", Surf.Glass, .92f, 1f),
            ("Car_Black", Surf.Plain, .38f, 0f), ("Car_Tyre", Surf.Plain, .12f, 0f), ("Car_Wheel", Surf.Plain, 1f, 1f), ("Car_Plate", Surf.Paint, .45f, 0f), ("Race_Accent", Surf.Paint, .70f, 0f), ("Hyper_Gloss", Surf.Glass, .93f, .1f), ("Hyper_Silver", Surf.Glass, .85f, .3f), ("Police_Stripe", Surf.Paint, .60f, 0f),
        };

        /// <summary>Gives a part of the cars its look again (the cars' builder writes plain values first).</summary>
        public static void Finish(Material m)
        {
            int k = Array.FindIndex(Parts, p => p.name == m.name); if (k < 0) return;
            Set(m, Parts[k].surf); m.SetFloat("_Smoothness", Parts[k].smooth); m.SetFloat("_Metallic", Parts[k].metal);
        }

        [MenuItem("GTA/Look/Weather Every Surface")]
        public static string Apply()
        {
            int n = 0;
            foreach (var (name, surf, smooth) in City) { var m = AssetDatabase.LoadAssetAtPath<Material>(CityMats + name + ".mat"); Set(m, surf); m.SetFloat("_Smoothness", smooth); n++; }
            var sky = AssetDatabase.LoadAssetAtPath<Material>(CityMats + "City_Skyline.mat");
            sky.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{FacadeTextureGenerator.OutDir}/Skyline_Mask.png")); sky.EnableKeyword("_METALLICSPECGLOSSMAP");
            foreach (FacadeStyle s in Enum.GetValues(typeof(FacadeStyle)))
                for (int i = 0; AssetDatabase.LoadAssetAtPath<Material>($"{CityMats}City_Facade_{s}_{i}.mat") is { } m; i++) { Set(m, FacadeSurf(s, i)); n++; }
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { CivilianVehicleSetup.MaterialDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); n++;
                int k = Array.FindIndex(Parts, p => p.name == m.name);
                if (k < 0) { Set(m, m.name is "Paint_HyperBlue" or "Paint_LynxRed" or "Paint_VortexGrey" ? Surf.Glass : Surf.Paint); continue; }      // supercars are kept clean
                Set(m, Parts[k].surf); m.SetFloat("_Smoothness", Parts[k].smooth); m.SetFloat("_Metallic", Parts[k].metal);
            }

            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(CitySetup.ConfigPath);
            for (int i = 0; i < cfg.props.Length; i++) { var p = cfg.props[i]; n += Furniture(ref p); cfg.props[i] = p; }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return $"Weathered materials: {n}";
        }

        /// <summary>Two of the housing blocks' five looks are bare brick, two of the art deco ones have a stone ground floor; the other walls are render that has fallen off in places.</summary>
        public static Surf FacadeSurf(FacadeStyle s, int tint) => s == FacadeStyle.Residential && tint >= 3 ? Surf.Brick : s == FacadeStyle.ArtDeco && tint % 2 == 1 ? Surf.Ashlar : Surf.Plaster;

        public static void Set(Material m, Surf surf)
        {
            m.shader = Shader.Find(ShaderName);
            foreach (Surf s in Enum.GetValues(typeof(Surf))) m.DisableKeyword("_SURF_" + s.ToString().ToUpperInvariant());
            m.EnableKeyword("_SURF_" + surf.ToString().ToUpperInvariant());
            m.SetFloat("_Surf", (float)surf);
            m.SetTexture("_SurfaceNoise", NoiseTexture());
            m.enableInstancing = true;
            if (m.name == "Police_LightOn") m.EnableKeyword("_EMISSION");      // on day and night
            else if (NightGlow(m.name) is { maxColorComponent: > 0f } glow) m.SetColor("_EmissionColor", glow);
            EditorUtility.SetDirty(m);
        }

        /// <summary>What lights up at night (the shader multiplies it by DayNight's lamps).</summary>
        static Color NightGlow(string material) => material switch
        {
            "Prop_Lamp_1" => new Color(1f, 0.62f, 0.30f) * 7f, "Car_Lamp" => new Color(1f, 0.92f, 0.78f) * 5f, "Car_RedLamp" => new Color(1f, 0.05f, 0.03f) * 2.2f, _ => Color.black,
        };

        /// <summary>The models' own materials cannot be edited: copies, kept next to the city's.</summary>
        static int Furniture(ref CityConfig.PropAsset p)
        {
            if (p.materials == null || p.kind == PropKind.Taxi) return 0;
            int n = 0;
            for (int i = 0; i < p.materials.Length; i++)
            {
                var src = p.materials[i]; if (src == null) continue;
                string path = $"{CityMats}Prop_{p.kind}_{i}.mat";
                if (AssetDatabase.GetAssetPath(src) != path)
                {
                    var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (copy == null) { copy = new Material(src); AssetDatabase.CreateAsset(copy, path); }
                    p.materials[i] = copy;
                }
                Set(p.materials[i], p.kind is PropKind.Fountain or PropKind.Mosque ? Surf.Stone : (p.kind is PropKind.Palm or PropKind.Ficus) && i == 1 ? Surf.Leaf : Surf.Plain); n++;
                if (p.kind == PropKind.Ficus && i == 1) p.materials[i].EnableKeyword("_FOLIAGE");      // the street trees’ leaves open up in front of the camera
            }
            return n;
        }

        // ---------------------------------------------------------------- noise
        static Texture2D NoiseTexture()
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
            if (t != null) return t;
            const int n = 512;
            var h = Fractal(n, 11, 0.60f); var g = Fractal(n, 29, 0.46f);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n], dy = h[(y + 1) % n * n + x] - h[(y + n - 1) % n * n + x];
                tex.SetPixel(x, y, new Color(h[y * n + x], g[y * n + x], Mathf.Clamp01(0.5f + dx * 4f), Mathf.Clamp01(0.5f + dy * 4f)));
            }
            File.WriteAllBytes(NoisePath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(NoisePath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
            ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.alphaIsTransparency = false;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        }

        /// <summary>Tiling fractal gradient noise, spread evenly round 0.5 (standard deviation 0.15) so thresholds mean the same everywhere.</summary>
        static float[] Fractal(int n, int seed, float gain)
        {
            var v = new float[n * n]; var rng = new System.Random(seed); float amp = 1f;
            for (int cells = 4; cells <= 128; cells *= 2, amp *= gain)
            {
                var a = new Vector2[cells * cells];
                for (int i = 0; i < a.Length; i++) { float r = (float)rng.NextDouble() * Mathf.PI * 2f; a[i] = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); }
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float fx = (float)x / n * cells, fy = (float)y / n * cells; int ix = (int)fx, iy = (int)fy; fx -= ix; fy -= iy;
                    float D(int i, int j) => Vector2.Dot(a[(iy + j) % cells * cells + (ix + i) % cells], new Vector2(fx - i, fy - j));
                    float sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10), sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
                    v[y * n + x] += amp * Mathf.Lerp(Mathf.Lerp(D(0, 0), D(1, 0), sx), Mathf.Lerp(D(0, 1), D(1, 1), sx), sy);
                }
            }
            double mean = 0, sq = 0; foreach (var f in v) { mean += f; sq += f * f; }
            mean /= v.Length; double sd = Math.Sqrt(sq / v.Length - mean * mean);
            for (int i = 0; i < v.Length; i++) v[i] = Mathf.Clamp01(0.5f + 0.15f * (float)((v[i] - mean) / sd));
            return v;
        }
    }
}
