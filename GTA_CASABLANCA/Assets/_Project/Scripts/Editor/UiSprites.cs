using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>GTA/Look/Draw Interface Sprites: draws the interface's shapes and icons (white, smooth edges) into Resources/UI.</summary>
    public static class UiSprites
    {
        const string Dir = ProjectSetup.Root + "/Resources/UI";

        [MenuItem("GTA/Look/Draw Interface Sprites")]
        public static string DrawAll()
        {
            Directory.CreateDirectory(Dir);
            Draw("Disc", 256, (x, y) => Disc(x, y, 0, 0, 0.99f));
            Draw("Ring", 512, (x, y) => Disc(x, y, 0, 0, 0.99f) && !Disc(x, y, 0, 0, 0.965f));
            Draw("Gauge", 256, (x, y) => Disc(x, y, 0, 0, 0.98f) && !Disc(x, y, 0, 0, 0.84f));
            Draw("Round", 96, (x, y) => Box(x, y, 0, 0, 1f, 1f, 0.66f), border: 40);
            Draw("Star", 128, (x, y) => Star(x, y, 0, -0.05f, 0.98f));
            Draw("Arrow", 128, (x, y) => y > -0.75f && y < 0.9f && Mathf.Abs(x) < (0.9f - y) * 0.42f && !(y < -0.35f && Mathf.Abs(x) < (-0.35f - y) * 1.6f));
            Draw("IconCoin", 128, (x, y) => Disc(x, y, 0, 0, 0.95f) && !(Disc(x, y, 0, 0, 0.80f) && !Disc(x, y, 0, 0, 0.70f)) && !Star(x, y, 0, -0.02f, 0.52f));
            Draw("IconClock", 128, (x, y) => Disc(x, y, 0, 0, 0.92f) && !Disc(x, y, 0, 0, 0.72f) || Box(x, y, 0, 0.22f, 0.085f, 0.32f, 0.08f) || Box(x, y, 0.18f, -0.02f, 0.26f, 0.085f, 0.08f));
            Draw("IconPin", 128, (x, y) => (Disc(x, y, 0, 0.32f, 0.6f) || y < 0.12f && y > -0.95f && Mathf.Abs(x) < (y + 0.95f) * 0.535f) && !Disc(x, y, 0, 0.32f, 0.24f));
            Draw("IconTaxi", 128, (x, y) =>
                (Box(x, y, 0, -0.14f, 0.94f, 0.24f, 0.16f) || y >= 0f && y < 0.46f && Mathf.Abs(x + 0.04f) < 0.66f - y * 0.55f && !(y > 0.12f && y < 0.37f && Mathf.Abs(x + 0.04f) < 0.54f - y * 0.55f && Mathf.Abs(x + 0.04f) > 0.05f)
                 || Box(x, y, -0.04f, 0.60f, 0.20f, 0.09f, 0.04f)) && !Disc(x, y, -0.5f, -0.36f, 0.27f) && !Disc(x, y, 0.5f, -0.36f, 0.27f)
                || Disc(x, y, -0.5f, -0.36f, 0.19f) || Disc(x, y, 0.5f, -0.36f, 0.19f));
            Draw("IconPlay", 128, (x, y) => x > -0.55f && x < 0.75f && Mathf.Abs(y) < (0.75f - x) * 0.6f);
            Draw("IconBack", 128, (x, y) => x > -0.85f && x < 0f && Mathf.Abs(y) < (x + 0.85f) * 0.8f || Box(x, y, 0.35f, 0, 0.5f, 0.17f, 0.05f));
            Draw("IconExit", 128, (x, y) => Box(x, y, -0.35f, 0, 0.5f, 0.85f, 0.12f) && !(Box(x, y, -0.2f, 0, 0.5f, 0.66f, 0.05f)) || Box(x, y, 0.1f, 0, 0.42f, 0.11f, 0.03f) || x > 0.4f && x < 0.92f && Mathf.Abs(y) < (0.92f - x) * 0.75f);
            Draw("IconHome", 128, (x, y) => y > 0.05f && y < 0.85f && Mathf.Abs(x) < (0.85f - y) * 1.15f || Box(x, y, 0, -0.35f, 0.62f, 0.47f, 0.06f) && !Box(x, y, 0, -0.52f, 0.19f, 0.34f, 0.03f));
            Draw("IconInfo", 128, (x, y) => Disc(x, y, 0, 0, 0.92f) && !Disc(x, y, 0, 0.46f, 0.14f) && !Box(x, y, 0, -0.18f, 0.11f, 0.38f, 0.05f));
            Draw("IconSliders", 128, (x, y) =>
            {
                for (int i = -1; i <= 1; i++)
                {
                    float cy = i * 0.58f, cx = i == 0 ? 0.35f : -0.32f;
                    if (Disc(x, y, cx, cy, 0.21f)) return true;
                    if (Box(x, y, 0, cy, 0.88f, 0.075f, 0.07f) && !Disc(x, y, cx, cy, 0.30f)) return true;
                }
                return false;
            });
            Draw("IconKeys", 128, (x, y) => Box(x, y, 0, 0.42f, 0.28f, 0.28f, 0.08f) || Box(x, y, -0.64f, -0.24f, 0.28f, 0.28f, 0.08f) || Box(x, y, 0, -0.24f, 0.28f, 0.28f, 0.08f) || Box(x, y, 0.64f, -0.24f, 0.28f, 0.28f, 0.08f));

            var fade = new Texture2D(256, 4, TextureFormat.RGBA32, false);
            for (int x = 0; x < 256; x++) for (int y = 0; y < 4; y++) fade.SetPixel(x, y, new Color(1, 1, 1, 1f - Mathf.SmoothStep(0f, 1f, x / 255f)));
            Save("Fade", fade, 0);
            return "Interface sprites: " + Dir;
        }

        static bool Disc(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;

        static bool Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            r = Mathf.Min(r, Mathf.Min(hw, hh));
            float dx = Mathf.Abs(x - cx) - (hw - r), dy = Mathf.Abs(y - cy) - (hh - r);
            if (dx > r || dy > r) return false;
            return dx <= 0f || dy <= 0f || dx * dx + dy * dy < r * r;
        }

        static bool Star(float x, float y, float cx, float cy, float r)
        {
            x -= cx; y -= cy;
            float a = Mathf.Repeat(Mathf.Atan2(x, y), Mathf.PI * 0.4f); a = Mathf.Min(a, Mathf.PI * 0.4f - a);
            float edge = r * 0.309f / Mathf.Cos(Mathf.PI * 0.4f - a);
            return x * x + y * y < edge * edge;
        }

        static void Draw(string name, int n, Func<float, float, bool> inside, int border = 0)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            const int s = 5;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int hit = 0;
                for (int k = 0; k < s * s; k++) if (inside((x + (k % s + 0.5f) / s) / n * 2f - 1f, (y + (k / s + 0.5f) / s) / n * 2f - 1f)) hit++;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, hit / (float)(s * s)));
            }
            Save(name, t, border);
        }

        static void Save(string name, Texture2D t, int border)
        {
            string path = $"{Dir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true;
            ti.mipmapEnabled = border == 0; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp;
            ti.spriteBorder = Vector4.one * border;
            var st = new TextureImporterSettings(); ti.ReadTextureSettings(st); st.spriteMeshType = SpriteMeshType.FullRect; ti.SetTextureSettings(st);
            ti.SaveAndReimport();
        }
    }
}
