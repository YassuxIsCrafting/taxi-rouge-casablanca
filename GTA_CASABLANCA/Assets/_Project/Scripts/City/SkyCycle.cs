using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>
    /// The numbers that go with the HDR sky panoramas (Tools/Blender/build_sky_hdri.py), one key per height of the sun: direct light of
    /// the sun and the moon, colour of the horizon, and a small copy of the panorama from which the ambient light is integrated.
    /// </summary>
    [Serializable]
    public sealed class SkyCycle
    {
        [Serializable] public sealed class Key { public float elevation; public float[] sun, moon, horizon, sky; }
        public int width, height;
        public Key[] keys;

        public static SkyCycle Parse(string json) => JsonUtility.FromJson<SkyCycle>(json);

        const float Latitude = 33.5f, Declination = -5f;

        /// <summary>Towards the sun over Casablanca: up in the east (+X), over the south (-Z) at noon, down in the west.</summary>
        public static Vector3 SunDirection(float hour)
        {
            float h = (hour - 12f) * 15f * Mathf.Deg2Rad, la = Latitude * Mathf.Deg2Rad, de = Declination * Mathf.Deg2Rad;
            float up = Mathf.Sin(la) * Mathf.Sin(de) + Mathf.Cos(la) * Mathf.Cos(de) * Mathf.Cos(h);
            float west = Mathf.Cos(de) * Mathf.Sin(h), north = Mathf.Cos(la) * Mathf.Sin(de) - Mathf.Sin(la) * Mathf.Cos(de) * Mathf.Cos(h);
            return new Vector3(-west, up, north).normalized;
        }

        public static float Elevation(Vector3 toSun) => Mathf.Asin(Mathf.Clamp(toSun.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>The panorama before this height of the sun, and how far on the way to the next one.</summary>
        public int Find(float elevation, out float t)
        {
            int i = 0; while (i < keys.Length - 2 && keys[i + 1].elevation <= elevation) i++;
            t = Mathf.InverseLerp(keys[i].elevation, keys[i + 1].elevation, elevation);
            return i;
        }

        public Color Sun(float elevation) => Mix(elevation, k => k.sun);
        public Color Moon(float elevation) => Mix(elevation, k => k.moon);
        public Color Horizon(float elevation) => Mix(elevation, k => k.horizon);

        Color Mix(float elevation, Func<Key, float[]> of)
        {
            int i = Find(elevation, out float t); var a = of(keys[i]); var b = of(keys[i + 1]);
            return new Color(Mathf.Lerp(a[0], b[0], t), Mathf.Lerp(a[1], b[1], t), Mathf.Lerp(a[2], b[2], t));
        }

        /// <summary>The light a surface receives from every part of the sky, turned to where the sun stands.</summary>
        public SphericalHarmonicsL2 Ambient(Vector3 toSun)
        {
            int i = Find(Elevation(toSun), out float t); var a = keys[i].sky; var b = keys[i + 1].sky;
            Vector3 ahead = new Vector3(toSun.x, 0f, toSun.z).normalized, side = Vector3.Cross(Vector3.up, ahead);
            var sh = new SphericalHarmonicsL2(); float total = 0f;
            for (int y = 0, n = 0; y < height; y++)
            {
                float lat = ((y + 0.5f) / height - 0.5f) * Mathf.PI, w = Mathf.Cos(lat);
                for (int x = 0; x < width; x++, n += 3)
                {
                    float az = ((x + 0.5f) / width - 0.5f) * 2f * Mathf.PI;
                    var d = (ahead * Mathf.Cos(az) + side * Mathf.Sin(az)) * w + Vector3.up * Mathf.Sin(lat);
                    sh.AddDirectionalLight(d, new Color(Mathf.Lerp(a[n], b[n], t), Mathf.Lerp(a[n + 1], b[n + 1], t), Mathf.Lerp(a[n + 2], b[n + 2], t)), w);
                    total += w;
                }
            }
            // scale: under a sky of radiance 1 everywhere, every surface receives 1
            if (_unit <= 0f || _unitFor != total) { _unit = Uniform(); _unitFor = total; }
            return sh * (1f / _unit);
        }

        float _unit, _unitFor;
        float Uniform()
        {
            var sh = new SphericalHarmonicsL2();
            for (int y = 0; y < height; y++)
            {
                float lat = ((y + 0.5f) / height - 0.5f) * Mathf.PI, w = Mathf.Cos(lat);
                for (int x = 0; x < width; x++) { float az = (x + 0.5f) / width * 2f * Mathf.PI; sh.AddDirectionalLight(new Vector3(Mathf.Cos(az) * w, Mathf.Sin(lat), Mathf.Sin(az) * w), Color.white, w); }
            }
            return Evaluate(sh, Vector3.up).r;
        }

        static readonly Vector3[] Dir = new Vector3[1]; static readonly Color[] Res = new Color[1];
        public static Color Evaluate(SphericalHarmonicsL2 sh, Vector3 normal) { Dir[0] = normal; sh.Evaluate(Dir, Res); return Res[0]; }
    }
}
