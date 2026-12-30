using System.IO;
using System.Threading.Tasks;
using GTA.City;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor.City
{
    /// <summary>
    /// GTA/Look/Bake Street Occlusion: how much sky is left between the buildings, for the whole city seen from above (1.5 m per pixel).
    /// Read by GTA/Weathered. Must be drawn again when the plan of the city changes.
    /// </summary>
    public static class CityOcclusionBaker
    {
        public const string Path = "Assets/_Project/Art/City/Textures/CityOcclusion.png";
        const int N = 2048, Dirs = 12;
        static readonly float[] Steps = { 1.5f, 3f, 5f, 8f, 13f, 21f, 34f };

        [MenuItem("GTA/Look/Bake Street Occlusion")]
        public static string Bake()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(CitySetup.ConfigPath);
            var L = CityRuntime.GetLayout(cfg.seed); var bounds = L.bounds; float m = bounds.W / N;
            var h = new float[N * N]; var dist = new float[N * N]; System.Array.Fill(dist, 5f);
            void Solid(RectF r, float top)
            {
                int x0 = Mathf.Max(0, (int)((r.x0 - 5f - bounds.x0) / m)), x1 = Mathf.Min(N - 1, (int)((r.x1 + 5f - bounds.x0) / m));
                int z0 = Mathf.Max(0, (int)((r.z0 - 5f - bounds.z0) / m)), z1 = Mathf.Min(N - 1, (int)((r.z1 + 5f - bounds.z0) / m));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    float px = bounds.x0 + (x + .5f) * m, pz = bounds.z0 + (z + .5f) * m;
                    float dx = Mathf.Max(r.x0 - px, px - r.x1), dz = Mathf.Max(r.z0 - pz, pz - r.z1);
                    float d = dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
                    int i = z * N + x; dist[i] = Mathf.Min(dist[i], d);
                    if (d <= 0f) h[i] = Mathf.Max(h[i], top);
                }
            }
            foreach (var b in L.buildings) Solid(b.rect, b.baseY + b.Height + 1f);
            foreach (var w in L.walls) Solid(w.rect, w.height);

            var px32 = new Color32[N * N];
            Parallel.For(0, N, z =>
            {
                for (int x = 0; x < N; x++)
                {
                    float own = h[z * N + x], sky = 0f, opens = 0f;
                    for (int k = 0; k < Dirs; k++)
                    {
                        float a = (k + .5f) * Mathf.PI * 2f / Dirs, cx = Mathf.Cos(a) / m, cz = Mathf.Sin(a) / m, tan = 0f, top = 0f;
                        foreach (float s in Steps)
                        {
                            int qx = (int)(x + .5f + cx * s), qz = (int)(z + .5f + cz * s);
                            if (qx < 0 || qz < 0 || qx >= N || qz >= N) break;
                            float up = h[qz * N + qx] - own; if (up <= 0f) continue;
                            if (up / s > tan) { tan = up / s; top = up; }
                        }
                        sky += 1f / (1f + tan * tan);          // cosine-weighted part of the sky above the horizon
                        opens += top;
                    }
                    px32[z * N + x] = new Color32((byte)(255f * sky / Dirs), (byte)Mathf.Min(255f, 255f * opens / Dirs / 40f), (byte)(255f * Mathf.Clamp01((dist[z * N + x] + 3f) / 8f)), 255);
                }
            });
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true); t.SetPixels32(px32);
            File.WriteAllBytes(Path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(Path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(Path);
            ti.sRGBTexture = false; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = N; ti.streamingMipmaps = false;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            cfg.skyMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            foreach (var s in Object.FindObjectsByType<CitySkyline>()) s.ShowOcclusion();
            return $"Street occlusion: {N} x {N}, {m:0.00} m per pixel";
        }
    }
}
