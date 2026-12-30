using System.IO;
using GTA.City;
using UnityEngine;

namespace GTA.Editor.City
{
    /// <summary>
    /// Paints the facade atlases (albedo + normal map) for the four facade styles on top of the CC0 plaster / concrete
    /// photos: windows, shutters, balconies, shops with awnings, doors, moucharabieh, roll shutters, AC units...
    /// Layout: see FacadeAtlas (4 x 2 tiles of 256 px, row 0 = ground floor, row 1 = upper floors). No text, no logos.
    /// </summary>
    public static class FacadeTextureGenerator
    {
        public const string OutDir = "Assets/_Project/Art/City/Textures/Facades";
        const string CC0 = "Assets/_Project/Art/City/Textures/CC0";

        sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color[] c;
            public readonly float[] h, g;     // height, smoothness
            public int tx, ty; // current tile
            public Canvas(int w, int hh) { W = w; H = hh; c = new Color[w * hh]; h = new float[w * hh]; g = new float[w * hh]; }

            /// <summary>Smoothness of what was painted, told by its colour: iron and aluminium, steel shutters, painted joinery, varnished wood, stone.</summary>
            static float GlossOf(Color k)
            {
                float hi = Mathf.Max(k.r, k.g, k.b), lo = Mathf.Min(k.r, k.g, k.b);
                if (hi - lo < 0.06f) return hi < 0.30f ? 0.60f : hi < 0.66f ? 0.46f : 0.34f;
                if (k.r > k.g && k.g > k.b) return hi < 0.40f ? 0.30f : 0.14f;
                return 0.42f;
            }

            int X(float u) => tx * FacadeAtlas.TilePx + Mathf.Clamp(Mathf.RoundToInt(u * FacadeAtlas.TilePx), 0, FacadeAtlas.TilePx);
            int Y(float v) => ty * FacadeAtlas.TilePx + Mathf.Clamp(Mathf.RoundToInt(v * FacadeAtlas.TilePx), 0, FacadeAtlas.TilePx);

            public void Rect(float u0, float v0, float u1, float v1, Color col, float height, float alpha = 1f)
            {
                for (int y = Y(v0); y < Y(v1); y++)
                for (int x = X(u0); x < X(u1); x++)
                {
                    int i = y * W + x;
                    c[i] = Color.Lerp(c[i], new Color(col.r, col.g, col.b, 1), alpha);
                    if (alpha >= 0.5f) { h[i] = height; g[i] = GlossOf(col); }
                }
            }

            /// <summary>Rectangle with a semicircular top (arched opening).</summary>
            public void Arch(float u0, float v0, float u1, float v1, Color col, float height)
            {
                float r = (u1 - u0) * 0.5f, cu = (u0 + u1) * 0.5f, spring = v1 - r * ((float)FacadeAtlas.TilePx / FacadeAtlas.TilePx);
                for (int y = Y(v0); y < Y(v1); y++)
                for (int x = X(u0); x < X(u1); x++)
                {
                    float u = (x - tx * FacadeAtlas.TilePx) / (float)FacadeAtlas.TilePx, v = (y - ty * FacadeAtlas.TilePx) / (float)FacadeAtlas.TilePx;
                    if (v > spring && (u - cu) * (u - cu) + (v - spring) * (v - spring) > r * r) continue;
                    int i = y * W + x; c[i] = col; h[i] = height; g[i] = GlossOf(col);
                }
            }

            public void Frame(float u0, float v0, float u1, float v1, float t, Color col, float height)
            {
                Rect(u0, v0, u1, v0 + t, col, height); Rect(u0, v1 - t, u1, v1, col, height);
                Rect(u0, v0, u0 + t, v1, col, height); Rect(u1 - t, v0, u1, v1, col, height);
            }

            public void Glass(float u0, float v0, float u1, float v1, Color top, Color bottom)
            {
                for (int y = Y(v0); y < Y(v1); y++)
                for (int x = X(u0); x < X(u1); x++)
                {
                    float t = Mathf.InverseLerp(Y(v0), Y(v1), y);
                    float streak = Mathf.Clamp01(1f - Mathf.Abs(((x - X(u0)) - (y - Y(v0)) * 0.6f) % 70 - 20) / 14f) * 0.12f;
                    var col = Color.Lerp(bottom, top, t) + new Color(streak, streak, streak);
                    int i = y * W + x; c[i] = col; h[i] = -0.6f;
                }
            }

            public void HLines(float u0, float v0, float u1, float v1, float spacingPx, Color col, float height)
            {
                for (int y = Y(v0); y < Y(v1); y++)
                    if (((y - Y(v0)) % Mathf.Max(2, Mathf.RoundToInt(spacingPx))) < 2)
                        for (int x = X(u0); x < X(u1); x++) { int i = y * W + x; c[i] = col; h[i] = height; g[i] = GlossOf(col); }
            }

            public void VLines(float u0, float v0, float u1, float v1, float spacingPx, float widthPx, Color col, float height)
            {
                for (int x = X(u0); x < X(u1); x++)
                    if (((x - X(u0)) % Mathf.Max(2, Mathf.RoundToInt(spacingPx))) < widthPx)
                        for (int y = Y(v0); y < Y(v1); y++) { int i = y * W + x; c[i] = col; h[i] = height; g[i] = GlossOf(col); }
            }

            public void Lattice(float u0, float v0, float u1, float v1, float cellPx, Color wood, Color hole)
            {
                for (int y = Y(v0); y < Y(v1); y++)
                for (int x = X(u0); x < X(u1); x++)
                {
                    float a = ((x + y) % cellPx) / cellPx, b = ((x - y + 4096) % cellPx) / cellPx;
                    bool bar = a < 0.28f || b < 0.28f;
                    int i = y * W + x; c[i] = bar ? wood : hole; h[i] = bar ? 0.35f : -0.4f; g[i] = bar ? 0.30f : 0f;
                }
            }

            public void Dots(float u0, float v0, float u1, float v1, int n, Color col, float rpx, System.Random rnd, float height)
            {
                for (int k = 0; k < n; k++)
                {
                    int cx = X(Mathf.Lerp(u0, u1, (float)rnd.NextDouble())), cy = Y(Mathf.Lerp(v0, v1, (float)rnd.NextDouble()));
                    for (int y = cy - (int)rpx; y <= cy + rpx; y++)
                    for (int x = cx - (int)rpx; x <= cx + rpx; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= rpx * rpx && x >= 0 && y >= 0 && x < W && y < H)
                        { int i = y * W + x; c[i] = col; h[i] = height; g[i] = GlossOf(col); }
                }
            }

            /// <summary>Vertical gradient darkening toward the bottom of the tile (dirt / rising damp).</summary>
            public void Grime(float strength)
            {
                for (int y = Y(0); y < Y(1); y++)
                {
                    float t = 1f - Mathf.Clamp01((y - Y(0)) / (float)FacadeAtlas.TilePx / 0.35f);
                    for (int x = X(0); x < X(1); x++) { int i = y * W + x; c[i] *= 1f - strength * t * t; c[i].a = 1; }
                }
            }
        }

        static Color[] LoadPixels(string path, out int size, out int height)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            size = tex.width; height = tex.height;
            var px = tex.GetPixels();
            Object.DestroyImmediate(tex);
            return px;
        }

        static void BasePlaster(Canvas cv, Color[] src, int size, int sh, float scale, float brightness, System.Random rnd)
        {
            int ox = rnd.Next(size), oy = rnd.Next(sh);
            for (int y = 0; y < cv.H; y++)
            for (int x = 0; x < cv.W; x++)
            {
                int sx = (int)((x * scale + ox) % size), sy = (int)((y * scale + oy) % sh);
                var p = src[sy * size + sx] * brightness; p.a = 1;
                cv.c[y * cv.W + x] = p; cv.h[y * cv.W + x] = 0f;
            }
        }

        static readonly Color Iron = new(0.07f, 0.07f, 0.075f), Frame = new(0.92f, 0.91f, 0.87f), Stone = new(0.72f, 0.69f, 0.62f);
        static readonly Color GlassTop = new(0.50f, 0.58f, 0.66f), GlassBot = new(0.10f, 0.13f, 0.17f);
        static readonly Color[] Signs = { new(0.55f, 0.10f, 0.08f), new(0.10f, 0.35f, 0.22f), new(0.12f, 0.22f, 0.45f), new(0.75f, 0.42f, 0.10f), new(0.15f, 0.15f, 0.16f) };

        public static string GenerateAll()
        {
            Directory.CreateDirectory(OutDir);
            var plaster = LoadPixels($"{CC0}/PaintedPlaster017/PaintedPlaster017_1K-JPG_Color.jpg", out int ps, out int ph);
            var concrete = LoadPixels($"{CC0}/Concrete034/Concrete034_1K-JPG_Color.jpg", out int cs, out int chh);
            var rnd = new System.Random(42);
            foreach (FacadeStyle style in System.Enum.GetValues(typeof(FacadeStyle)))
            {
                var cv = new Canvas(FacadeAtlas.Width, FacadeAtlas.Height);
                if (style == FacadeStyle.Modern) BasePlaster(cv, concrete, cs, chh, 1.5f, 1.05f, rnd);
                else BasePlaster(cv, plaster, ps, ph, 2f, style == FacadeStyle.Medina ? 0.97f : 1.0f, rnd);
                for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    cv.tx = col; cv.ty = row;
                    switch (style)
                    {
                        case FacadeStyle.ArtDeco: ArtDeco(cv, col, row, rnd); break;
                        case FacadeStyle.Medina: Medina(cv, col, row, rnd); break;
                        case FacadeStyle.Modern: Modern(cv, col, row, rnd); break;
                        default: Residential(cv, col, row, rnd); break;
                    }
                    if (style == FacadeStyle.Medina) cv.Grime(row == 0 ? 0.35f : 0.12f);
                    else if (row == 0) cv.Grime(0.18f);
                }
                Save(cv, $"{OutDir}/{style}_Albedo.png", $"{OutDir}/{style}_Normal.png");
                SaveMask(cv, style, $"{OutDir}/{style}_Mask.png");
            }
            SkylineTile(plaster, ps, ph, rnd);
            return $"Facade atlases: {System.Enum.GetValues(typeof(FacadeStyle)).Length} styles ({FacadeAtlas.Width}x{FacadeAtlas.Height}) + skyline tile";
        }

        // ---------------------------------------------------------------- styles
        static void Plinth(Canvas cv) { cv.Rect(0, 0, 1, 0.08f, Stone * 0.85f, 0.15f); cv.HLines(0, 0, 1, 0.08f, 9, Stone * 0.6f, 0.1f); }
        static void SignBand(Canvas cv, System.Random rnd, float v0, float v1) { var s = Signs[rnd.Next(Signs.Length)]; cv.Rect(0.05f, v0, 0.95f, v1, s, 0.25f); cv.Frame(0.05f, v0, 0.95f, v1, 0.012f, s * 0.6f, 0.3f); }
        static void Awning(Canvas cv, System.Random rnd, float v0, float v1)
        {
            var s = Signs[rnd.Next(Signs.Length - 1)];
            for (int i = 0; i < 12; i++)
                cv.Rect(0.04f + i * 0.0767f, v0, 0.04f + (i + 1) * 0.0767f, v1, i % 2 == 0 ? s : new Color(0.93f, 0.92f, 0.88f), 0.6f);
            cv.Rect(0.04f, v0 - 0.025f, 0.96f, v0, s * 0.7f, 0.6f);
        }
        static void ShopInterior(Canvas cv, System.Random rnd, float u0, float v0, float u1, float v1)
        {
            // dim interior, warm ceiling light, shelves with muted goods, counter, glass reflection on top
            cv.Rect(u0, v0, u1, v1, new Color(0.13f, 0.11f, 0.09f), -0.6f);
            cv.Rect(u0, v1 - (v1 - v0) * 0.18f, u1, v1, new Color(0.42f, 0.36f, 0.26f), -0.55f);
            var goods = new[] { new Color(0.45f, 0.30f, 0.20f), new Color(0.30f, 0.35f, 0.40f), new Color(0.55f, 0.48f, 0.35f), new Color(0.35f, 0.22f, 0.18f), new Color(0.28f, 0.33f, 0.25f) };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float sv = v0 + (v1 - v0) * (0.30f + shelf * 0.18f);
                cv.Rect(u0 + 0.02f, sv, u1 - 0.02f, sv + 0.012f, new Color(0.25f, 0.2f, 0.15f), -0.5f);
                for (float u = u0 + 0.03f; u < u1 - 0.05f; u += 0.035f + (float)rnd.NextDouble() * 0.02f)
                    cv.Rect(u, sv + 0.012f, u + 0.025f, sv + 0.04f + (float)rnd.NextDouble() * 0.04f, goods[rnd.Next(goods.Length)], -0.45f);
            }
            cv.Rect(u0 + 0.05f, v0, u0 + (u1 - u0) * 0.45f, v0 + (v1 - v0) * 0.22f, new Color(0.30f, 0.22f, 0.15f), -0.4f);
            cv.Rect(u0, v0 + (v1 - v0) * 0.55f, u1, v1, new Color(0.62f, 0.70f, 0.78f), -0.6f, 0.14f); // glass reflection
            cv.Frame(u0, v0, u1, v1, 0.015f, Iron, 0.2f);
        }

        static void ArtDeco(Canvas cv, int col, int row, System.Random rnd)
        {
            if (row == 1)
            {
                cv.Rect(0, 0, 0.05f, 1, Frame, 0.2f); cv.Rect(0.95f, 0, 1, 1, Frame, 0.2f);   // pilasters
                switch (col)
                {
                    case 0:
                        cv.Rect(0.27f, 0.12f, 0.73f, 0.16f, Frame, 0.4f); cv.Rect(0.27f, 0.84f, 0.73f, 0.9f, Frame, 0.3f);
                        cv.Glass(0.30f, 0.16f, 0.70f, 0.84f, GlassTop, GlassBot);
                        cv.Rect(0.495f, 0.16f, 0.505f, 0.84f, Frame, 0.2f); cv.Rect(0.30f, 0.66f, 0.70f, 0.675f, Frame, 0.2f);
                        cv.Frame(0.30f, 0.16f, 0.70f, 0.84f, 0.02f, Frame, 0.3f);
                        var sh = new Color(0.32f, 0.42f, 0.40f);
                        cv.Rect(0.16f, 0.16f, 0.29f, 0.84f, sh, 0.25f); cv.HLines(0.16f, 0.16f, 0.29f, 0.84f, 6, sh * 0.6f, 0.15f);
                        cv.Rect(0.71f, 0.16f, 0.84f, 0.84f, sh, 0.25f); cv.HLines(0.71f, 0.16f, 0.84f, 0.84f, 6, sh * 0.6f, 0.15f);
                        break;
                    case 1:
                        cv.Glass(0.30f, 0.03f, 0.70f, 0.86f, GlassTop, GlassBot);
                        cv.Frame(0.30f, 0.03f, 0.70f, 0.86f, 0.02f, Frame, 0.3f);
                        cv.Rect(0.495f, 0.03f, 0.505f, 0.86f, Frame, 0.2f);
                        cv.Rect(0.27f, 0.86f, 0.73f, 0.92f, Frame, 0.3f);
                        break;
                    case 2:
                        cv.Glass(0.30f, 0.16f, 0.70f, 0.80f, GlassTop, GlassBot);
                        cv.Frame(0.30f, 0.16f, 0.70f, 0.80f, 0.02f, Frame, 0.3f);
                        cv.Rect(0.27f, 0.12f, 0.73f, 0.16f, Frame, 0.4f);
                        for (int k = 0; k < 4; k++) cv.Rect(0.30f + k * 0.035f, 0.83f + k * 0.03f, 0.70f - k * 0.035f, 0.86f + k * 0.03f, Frame * (1f - 0.04f * k), 0.35f + 0.1f * k);
                        break;
                    default:
                        cv.Rect(0, 0.9f, 1, 0.95f, Frame, 0.3f);
                        cv.Rect(0.44f, 0.5f, 0.56f, 0.6f, Frame * 0.95f, 0.2f);
                        break;
                }
            }
            else
            {
                Plinth(cv);
                switch (col)
                {
                    case 0: SignBand(cv, rnd, 0.80f, 0.94f); Awning(cv, rnd, 0.64f, 0.80f); ShopInterior(cv, rnd, 0.08f, 0.10f, 0.92f, 0.62f); break;
                    case 1:
                        SignBand(cv, rnd, 0.80f, 0.94f);
                        cv.Rect(0.08f, 0.10f, 0.92f, 0.78f, new Color(0.55f, 0.56f, 0.57f), 0.1f); cv.HLines(0.08f, 0.10f, 0.92f, 0.78f, 6, new Color(0.38f, 0.39f, 0.4f), 0.05f);
                        cv.Frame(0.08f, 0.10f, 0.92f, 0.78f, 0.015f, Iron, 0.2f);
                        break;
                    case 2:
                        cv.Rect(0.24f, 0.08f, 0.76f, 0.90f, Stone, 0.35f);
                        cv.Rect(0.28f, 0.08f, 0.72f, 0.70f, new Color(0.16f, 0.11f, 0.07f), 0.05f);
                        cv.Glass(0.31f, 0.40f, 0.48f, 0.66f, GlassTop, GlassBot); cv.Glass(0.52f, 0.40f, 0.69f, 0.66f, GlassTop, GlassBot);
                        cv.VLines(0.31f, 0.40f, 0.69f, 0.66f, 10, 2, Iron, 0.2f);
                        cv.Arch(0.28f, 0.70f, 0.72f, 0.88f, GlassBot * 1.5f, -0.4f);
                        break;
                    default: cv.HLines(0, 0.08f, 1, 1, 22, Frame * 0.88f, 0.05f); break;
                }
            }
        }

        static void Medina(Canvas cv, int col, int row, System.Random rnd)
        {
            var blue = new Color(0.13f, 0.32f, 0.52f); var green = new Color(0.12f, 0.36f, 0.28f); var wood = new Color(0.36f, 0.22f, 0.12f);
            if (row == 1)
            {
                switch (col)
                {
                    case 0:
                        cv.Rect(0.38f, 0.38f, 0.62f, 0.64f, blue, 0.2f);
                        cv.Glass(0.40f, 0.40f, 0.60f, 0.62f, GlassTop * 0.8f, GlassBot);
                        cv.VLines(0.40f, 0.40f, 0.60f, 0.62f, 9, 2, Iron, 0.4f); cv.HLines(0.40f, 0.40f, 0.60f, 0.62f, 18, Iron, 0.4f);
                        break;
                    case 1:
                        cv.Rect(0.28f, 0.28f, 0.72f, 0.80f, wood * 0.8f, 0.3f);
                        cv.Lattice(0.31f, 0.31f, 0.69f, 0.77f, 12, wood, new Color(0.08f, 0.06f, 0.05f));
                        cv.Rect(0.26f, 0.26f, 0.74f, 0.29f, wood * 0.7f, 0.45f);
                        break;
                    case 2: cv.Arch(0.45f, 0.55f, 0.55f, 0.72f, new Color(0.1f, 0.08f, 0.07f), -0.5f); break;
                    default: break;
                }
            }
            else
            {
                cv.Rect(0, 0, 1, 0.10f, Stone * 0.8f, 0.1f);
                switch (col)
                {
                    case 0:
                        cv.Arch(0.27f, 0.04f, 0.73f, 0.86f, Frame * 0.95f, 0.4f);
                        cv.Arch(0.31f, 0.04f, 0.69f, 0.82f, rnd.NextDouble() < 0.5 ? blue : green, 0.1f);
                        cv.Dots(0.33f, 0.08f, 0.67f, 0.70f, 26, new Color(0.75f, 0.62f, 0.3f), 2, rnd, 0.3f);
                        cv.Rect(0.497f, 0.04f, 0.503f, 0.70f, Iron, 0.05f);
                        break;
                    case 1:
                        cv.Rect(0.10f, 0.06f, 0.90f, 0.70f, new Color(0.09f, 0.07f, 0.05f), -0.6f);
                        cv.Dots(0.12f, 0.08f, 0.88f, 0.55f, 60, new Color(0.8f, 0.3f, 0.1f), 5, rnd, -0.4f);
                        cv.Dots(0.12f, 0.08f, 0.88f, 0.55f, 40, new Color(0.85f, 0.7f, 0.2f), 5, rnd, -0.4f);
                        cv.Dots(0.12f, 0.30f, 0.88f, 0.66f, 30, new Color(0.25f, 0.3f, 0.6f), 6, rnd, -0.4f);
                        Awning(cv, rnd, 0.70f, 0.80f);
                        break;
                    case 2:
                        cv.Arch(0.36f, 0.06f, 0.64f, 0.72f, Frame * 0.95f, 0.35f);
                        cv.Arch(0.39f, 0.06f, 0.61f, 0.69f, wood, 0.1f);
                        cv.HLines(0.39f, 0.06f, 0.61f, 0.6f, 14, wood * 0.7f, 0.05f);
                        break;
                    default: break;
                }
            }
        }

        static void Modern(Canvas cv, int col, int row, System.Random rnd)
        {
            var alu = new Color(0.22f, 0.24f, 0.26f); var gTop = new Color(0.45f, 0.60f, 0.66f); var gBot = new Color(0.10f, 0.18f, 0.22f);
            if (row == 1)
            {
                switch (col)
                {
                    case 0:
                        cv.Glass(0, 0, 1, 1, gTop, gBot);
                        cv.Rect(0, 0, 1, 0.03f, alu, 0.3f); cv.Rect(0, 0.97f, 1, 1, alu, 0.3f); cv.Rect(0, 0, 0.02f, 1, alu, 0.3f); cv.Rect(0.98f, 0, 1, 1, alu, 0.3f);
                        cv.Rect(0.49f, 0, 0.51f, 1, alu, 0.3f); cv.Rect(0, 0.49f, 1, 0.51f, alu, 0.2f);
                        break;
                    case 1:
                        cv.Glass(0, 0.25f, 1, 1, gTop, gBot);
                        cv.Rect(0, 0, 1, 0.25f, new Color(0.17f, 0.19f, 0.21f), 0.2f);
                        cv.Rect(0.49f, 0.25f, 0.51f, 1, alu, 0.3f); cv.Rect(0, 0.24f, 1, 0.27f, alu, 0.3f); cv.Rect(0, 0.97f, 1, 1, alu, 0.3f);
                        cv.Rect(0, 0.25f, 0.02f, 1, alu, 0.3f); cv.Rect(0.98f, 0.25f, 1, 1, alu, 0.3f);
                        break;
                    case 2:
                        cv.Glass(0, 0.35f, 1, 0.75f, gTop, gBot);
                        cv.Rect(0, 0.34f, 1, 0.36f, alu, 0.3f); cv.Rect(0, 0.74f, 1, 0.76f, alu, 0.3f);
                        cv.VLines(0, 0.36f, 1, 0.74f, 64, 3, alu, 0.3f); cv.Rect(0, 0.36f, 0.02f, 0.74f, alu, 0.3f); cv.Rect(0.98f, 0.36f, 1, 0.74f, alu, 0.3f);
                        break;
                    default:
                        cv.VLines(0, 0, 1, 1, 10, 3, new Color(0.62f, 0.63f, 0.64f), 0.3f);
                        break;
                }
            }
            else
            {
                switch (col)
                {
                    case 0:
                        cv.Glass(0.04f, 0, 0.96f, 0.86f, gTop, gBot * 0.8f);
                        cv.VLines(0.04f, 0, 0.96f, 0.86f, 58, 4, alu, 0.3f); cv.Rect(0.04f, 0.84f, 0.96f, 0.88f, alu, 0.3f);
                        cv.Rect(0.4f, 0, 0.6f, 0.55f, gBot, -0.4f); cv.Frame(0.4f, 0, 0.6f, 0.55f, 0.012f, alu, 0.3f);
                        break;
                    case 1: SignBand(cv, rnd, 0.82f, 0.95f); ShopInterior(cv, rnd, 0.05f, 0.02f, 0.95f, 0.80f); break;
                    case 2:
                        cv.Rect(0.08f, 0.0f, 0.92f, 0.80f, new Color(0.6f, 0.6f, 0.58f), 0.1f);
                        cv.HLines(0.08f, 0.0f, 0.92f, 0.80f, 8, new Color(0.42f, 0.42f, 0.42f), 0.05f);
                        cv.Frame(0.08f, 0.0f, 0.92f, 0.80f, 0.02f, new Color(0.75f, 0.6f, 0.1f), 0.3f);
                        break;
                    default: cv.Rect(0, 0, 1, 0.12f, new Color(0.35f, 0.35f, 0.35f), 0.15f); break;
                }
            }
        }

        static void Residential(Canvas cv, int col, int row, System.Random rnd)
        {
            var box = new Color(0.86f, 0.84f, 0.78f); var slat = new Color(0.78f, 0.77f, 0.74f);
            if (row == 1)
            {
                switch (col)
                {
                    case 0:
                        cv.Glass(0.30f, 0.22f, 0.70f, 0.80f, GlassTop, GlassBot);
                        cv.Rect(0.30f, 0.58f, 0.70f, 0.80f, slat, 0.15f); cv.HLines(0.30f, 0.58f, 0.70f, 0.80f, 5, slat * 0.8f, 0.1f);
                        cv.Rect(0.28f, 0.80f, 0.72f, 0.88f, box, 0.4f); cv.Frame(0.30f, 0.22f, 0.70f, 0.80f, 0.015f, new Color(0.7f, 0.7f, 0.7f), 0.3f);
                        cv.Rect(0.28f, 0.18f, 0.72f, 0.22f, Frame, 0.35f);
                        break;
                    case 1:
                        cv.Glass(0.30f, 0.05f, 0.70f, 0.82f, GlassTop, GlassBot);
                        cv.Frame(0.30f, 0.05f, 0.70f, 0.82f, 0.015f, new Color(0.7f, 0.7f, 0.7f), 0.3f);
                        cv.Rect(0.30f, 0.05f, 0.70f, 0.08f, Iron, 0.5f); cv.Rect(0.30f, 0.33f, 0.70f, 0.36f, Iron, 0.5f);
                        cv.VLines(0.30f, 0.05f, 0.70f, 0.36f, 9, 2, Iron, 0.5f);
                        cv.Rect(0.72f, 0.40f, 0.92f, 0.56f, new Color(0.88f, 0.88f, 0.86f), 0.6f);
                        cv.Dots(0.80f, 0.46f, 0.84f, 0.50f, 1, new Color(0.3f, 0.3f, 0.3f), 9, rnd, 0.4f);
                        break;
                    case 2:
                        cv.Rect(0.30f, 0.22f, 0.70f, 0.80f, slat, 0.15f); cv.HLines(0.30f, 0.22f, 0.70f, 0.80f, 5, slat * 0.8f, 0.1f);
                        cv.Rect(0.28f, 0.80f, 0.72f, 0.88f, box, 0.4f); cv.Rect(0.28f, 0.18f, 0.72f, 0.22f, Frame, 0.35f);
                        break;
                    default:
                        cv.Glass(0.44f, 0.60f, 0.56f, 0.72f, GlassTop, GlassBot);
                        cv.Frame(0.44f, 0.60f, 0.56f, 0.72f, 0.01f, new Color(0.7f, 0.7f, 0.7f), 0.3f);
                        break;
                }
            }
            else
            {
                Plinth(cv);
                switch (col)
                {
                    case 0:
                        SignBand(cv, rnd, 0.82f, 0.95f);
                        ShopInterior(cv, rnd, 0.08f, 0.10f, 0.92f, 0.78f);
                        cv.Rect(0.08f, 0.50f, 0.92f, 0.78f, new Color(0.55f, 0.56f, 0.57f), 0.1f); cv.HLines(0.08f, 0.50f, 0.92f, 0.78f, 6, new Color(0.38f, 0.39f, 0.4f), 0.05f);
                        break;
                    case 1: SignBand(cv, rnd, 0.82f, 0.95f); Awning(cv, rnd, 0.66f, 0.82f); ShopInterior(cv, rnd, 0.08f, 0.10f, 0.92f, 0.64f); break;
                    case 2:
                        var door = rnd.NextDouble() < 0.5 ? new Color(0.14f, 0.26f, 0.2f) : new Color(0.3f, 0.2f, 0.12f);
                        cv.Rect(0.34f, 0.08f, 0.66f, 0.72f, door, 0.1f); cv.Frame(0.34f, 0.08f, 0.66f, 0.72f, 0.02f, Frame, 0.35f);
                        cv.Glass(0.40f, 0.48f, 0.60f, 0.66f, GlassTop, GlassBot); cv.VLines(0.40f, 0.48f, 0.60f, 0.66f, 8, 2, Iron, 0.3f);
                        break;
                    default: break;
                }
            }
        }

        // ---------------------------------------------------------------- output
        static void SkylineTile(Color[] plaster, int ps, int ph, System.Random rnd)
        {
            const int S = 128;
            var c = new Color[S * S]; var gloss = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var p = plaster[(y * 3 % ph) * ps + (x * 3 % ps)]; p.a = 1;
                bool win = x > S * 0.32f && x < S * 0.68f && y > S * 0.22f && y < S * 0.80f;
                c[y * S + x] = win ? Color.Lerp(GlassBot, GlassTop, (y - S * 0.22f) / (S * 0.58f)) : p;
                gloss[y * S + x] = win ? new Color(0.55f, 0f, 0f, 0.90f) : new Color(0f, 0f, 0f, 0.07f);
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true); t.SetPixels(c); t.Apply();
            File.WriteAllBytes($"{OutDir}/Skyline_Albedo.png", t.EncodeToPNG());
            t.SetPixels(gloss); File.WriteAllBytes($"{OutDir}/Skyline_Mask.png", t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        /// <summary>Metallic (R), bare wall (G), awning canvas (B) and smoothness (A), read by GTA/Weathered: the panes, set back at -0.6 to -0.45, shine; the walls stay matt.</summary>
        static void SaveMask(Canvas cv, FacadeStyle style, string path)
        {
            var px = new Color[cv.W * cv.H];
            for (int i = 0; i < px.Length; i++)
            {
                bool stall = style == FacadeStyle.Medina && i / cv.W < FacadeAtlas.TilePx;      // open souk stalls: no pane
                bool pane = !stall && cv.h[i] > -0.61f && cv.h[i] < -0.44f;
                bool wall = cv.h[i] == 0f, canvas = i / cv.W < FacadeAtlas.TilePx && cv.h[i] == 0.6f;
                px[i] = pane ? new Color(0.55f, 0f, 0f, 0.96f) : new Color(0f, wall ? 1f : 0f, canvas ? 1f : 0f, wall ? (style == FacadeStyle.Modern ? 0.12f : 0.07f) : cv.g[i]);
            }
            var t = new Texture2D(cv.W, cv.H, TextureFormat.RGBA32, false); t.SetPixels(px);
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        }

        static void Save(Canvas cv, string albedoPath, string normalPath)
        {
            var a = new Texture2D(cv.W, cv.H, TextureFormat.RGBA32, true);
            a.SetPixels(cv.c); a.Apply();
            File.WriteAllBytes(albedoPath, a.EncodeToPNG());
            Object.DestroyImmediate(a);
            var n = new Color[cv.W * cv.H];
            const float strength = 3.5f;
            // relief of the photo itself (trowel marks, pores): brightness against its surroundings, on every painted surface but glass
            var h = (float[])cv.h.Clone(); const int R = 6;
            for (int y = 0; y < cv.H; y++)
            for (int x = 0; x < cv.W; x++)
            {
                int i = y * cv.W + x; if (cv.h[i] < -0.3f) continue;
                float around = 0f; int k = 0;
                for (int d = -R; d <= R; d += 3) { around += cv.c[y * cv.W + Mathf.Clamp(x + d, 0, cv.W - 1)].grayscale + cv.c[Mathf.Clamp(y + d, 0, cv.H - 1) * cv.W + x].grayscale; k += 2; }
                h[i] += Mathf.Clamp(cv.c[i].grayscale - around / k, -0.12f, 0.12f) * 0.9f;
            }
            for (int y = 0; y < cv.H; y++)
            for (int x = 0; x < cv.W; x++)
            {
                float l = h[y * cv.W + Mathf.Max(0, x - 1)], r = h[y * cv.W + Mathf.Min(cv.W - 1, x + 1)];
                float d = h[Mathf.Max(0, y - 1) * cv.W + x], u = h[Mathf.Min(cv.H - 1, y + 1) * cv.W + x];
                var v = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                n[y * cv.W + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
            }
            var nt = new Texture2D(cv.W, cv.H, TextureFormat.RGBA32, true);
            nt.SetPixels(n); nt.Apply();
            File.WriteAllBytes(normalPath, nt.EncodeToPNG());
            Object.DestroyImmediate(nt);
        }
    }
}
