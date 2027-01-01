using GTA.City;
using UnityEngine;

namespace GTA.Missions
{
    /// <summary>
    /// The inside of a home: a furnished prefab (GTA/Setup/Home Interiors) that exists only while the player is in it, under the
    /// building and behind its real door. Its lamps are lit at night; by day the light comes in through the curtains.
    /// </summary>
    public sealed class HomeInterior : MonoBehaviour
    {
        public string id;
        public Transform door, bed;
        public Light[] lamps, windows;
        public Renderer[] curtains, shades;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb; float _night = -1f;
        float[] _lamp, _window;

        void OnEnable()
        {
            _mpb ??= new MaterialPropertyBlock(); _night = -1f;
            _lamp ??= System.Array.ConvertAll(lamps, l => l.intensity); _window ??= System.Array.ConvertAll(windows, l => l.intensity);
        }

        void Update()
        {
            float night = DayNight.Night;
            if (Mathf.Abs(night - _night) < 0.01f && _night >= 0f) return;
            _night = night;
            for (int i = 0; i < lamps.Length; i++) lamps[i].intensity = _lamp[i] * Mathf.Lerp(0.35f, 1f, night);
            for (int i = 0; i < windows.Length; i++) { windows[i].intensity = _window[i] * (1f - night); windows[i].enabled = night < 0.99f; }
            Glow(curtains, Color.Lerp(new Color(1f, 0.90f, 0.74f) * 0.6f, new Color(0.03f, 0.04f, 0.07f), night));
            Glow(shades, new Color(1f, 0.66f, 0.34f) * Mathf.Lerp(0.5f, 2.2f, night));
        }

        /// <summary>Only the materials that have an emission (curtain, lampshade) show it.</summary>
        void Glow(Renderer[] on, Color c)
        {
            foreach (var r in on)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i].IsKeywordEnabled("_EMISSION")) continue;
                    _mpb.Clear(); _mpb.SetColor(Emission, c); r.SetPropertyBlock(_mpb, i);
                }
            }
        }
    }
}
