using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>
    /// Day and night from one clock. The HDR panorama for the sun's height is the only source of light: it is the sky on screen, its
    /// integral is the ambient light, its sun (or moon) disc is the directional light, its horizon is the haze, and CityReflections
    /// takes the reflections from it. The same hour always gives the same light.
    /// </summary>
    [ExecuteAlways]
    public sealed class DayNight : MonoBehaviour
    {
        public const float StartHour = 15f;
        public Light sun;
        public Material sky;
        public Texture2DArray panoramas;
        public TextAsset data;
        [Tooltip("Real minutes for 24 hours of game")] public float dayMinutes = 48f;
        [Tooltip("Half width of a shadow's edge per metre between what casts it and where it falls (true sun: 0.0047)")] public float shadowSoftness = 0.016f;
        [Tooltip("Light the air takes from the sun, per metre")] public float shafts = 0.004f;
        [Range(0f, 24f)] public float editorHour = StartHour;

        static readonly int Panos = Shader.PropertyToID("_SkyPanoramas"), Mix = Shader.PropertyToID("_SkyMix"), Sun = Shader.PropertyToID("_SkySun"),
            Disc = Shader.PropertyToID("_SkyDisc"), MoonDisc = Shader.PropertyToID("_SkyMoon"), Lit = Shader.PropertyToID("_SkyCloudLit"),
            Shade = Shader.PropertyToID("_SkyCloudShade"), Haze = Shader.PropertyToID("_SkyHaze"), NightId = Shader.PropertyToID("_NightLight"),
            Softness = Shader.PropertyToID("_ShadowSoftness");

        /// <summary>Hour of the session, 0 to 24; kept when going back to the menu.</summary>
        public static float Hour { get => _hour; set => _hour = Mathf.Repeat(value, 24f); }
        static float _hour = StartHour;
        /// <summary>0 by day, 1 once the street lamps are fully lit.</summary>
        public static float Night { get; private set; }
        /// <summary>Goes up each time the light has changed enough for the reflections to be redrawn.</summary>
        public static int Version { get; private set; }

        /// <summary>The player is inside a home: no sun, no haze, and only what daylight gets into a room.</summary>
        public static bool Indoors { get => _indoors; set { if (_indoors == value) return; _indoors = value; Version++; RoomOcclusion.Set(value, 0.2f); if (_self != null) _self.Show(_hour); } }
        static bool _indoors; static DayNight _self;

        SkyCycle _cycle; float _shown = -1f, _reflected = -100f, _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _hour = StartHour; Night = 0f; Version = 0; _indoors = false; _self = null;
            var args = System.Environment.GetCommandLineArgs();             // -hour 22 : starts the session at that hour (measurements)
            int at = System.Array.IndexOf(args, "-hour");
            if (at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float h)) Hour = h;
        }

        void OnEnable() { _self = this; _cycle = null; _shown = -1f; _reflected = -100f; Show(Application.isPlaying ? _hour : editorHour); }
        void OnDisable() { Night = 0f; AirLight.Sun = Color.clear; Shader.SetGlobalVector(NightId, Vector4.zero); }
        void OnValidate() { if (isActiveAndEnabled && !Application.isPlaying) Show(editorHour); }

        void Update()
        {
            if (!Application.isPlaying) return;
            Hour = _hour + Time.deltaTime * 24f / Mathf.Max(0.1f, dayMinutes * 60f);
            // twice a second is smooth enough for the shadows; at once when the hour was set
            if (Time.time < _next && Mathf.Abs(Mathf.DeltaAngle(_hour * 15f, _shown * 15f)) < 1f) return;
            _next = Time.time + 0.5f; Show(_hour);
        }

        /// <summary>Lights the scene as it is at this hour.</summary>
        public void Show(float hour)
        {
            if (sun == null || sky == null || panoramas == null || data == null) return;
            _cycle ??= SkyCycle.Parse(data.text);
            _shown = hour;
            Vector3 to = SkyCycle.SunDirection(hour); float e = SkyCycle.Elevation(to);
            Color day = _cycle.Sun(e), moon = _cycle.Moon(e), haze = _cycle.Horizon(e);

            // one light: the sun, then the moon opposite; they swap while both are dark
            bool isMoon = e < -2f; Color c = isMoon ? moon : day; float power = Mathf.Max(c.maxColorComponent, 0.0001f);
            sun.transform.rotation = Quaternion.LookRotation(isMoon ? to : -to);
            c /= power; c.a = 1f; sun.color = c.gamma; sun.intensity = power; sun.useColorTemperature = false;
            Shader.SetGlobalFloat(Softness, shadowSoftness);
            AirLight.Sun = isMoon ? moon * (shafts * 0.5f) : day * (shafts * Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(4f, 24f, e)));      // the low sun is the one seen in the air

            var ambient = _cycle.Ambient(to);
            RenderSettings.sun = sun; RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = ambient;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.00072f; RenderSettings.fogColor = haze.gamma;

            int i = _cycle.Find(e, out float t);
            Shader.SetGlobalTexture(Panos, panoramas);
            Shader.SetGlobalVector(Mix, new Vector4(i, t, Mathf.InverseLerp(-5f, -13f, e), 0f));
            Shader.SetGlobalVector(Sun, to);
            Shader.SetGlobalVector(Disc, day * 8f);
            Shader.SetGlobalVector(MoonDisc, new Color(1.5f, 1.45f, 1.3f) * Mathf.InverseLerp(2f, -6f, e));
            Shader.SetGlobalVector(Haze, haze);
            // the clouds are high: they keep the sun a little longer than the street
            Color up = SkyCycle.Evaluate(ambient, Vector3.up), high = _cycle.Sun(e + 2f) * 0.34f + moon * 0.5f;
            Shader.SetGlobalVector(Lit, high + up * 0.75f); Shader.SetGlobalVector(Shade, up * 0.62f + high * 0.06f);

            Night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, -3f, e));
            float late = Mathf.Repeat(hour - 12f, 24f);                                 // hours since noon: fewer lit windows after midnight
            Shader.SetGlobalVector(NightId, new Vector4(Night, Mathf.Lerp(0.42f, 0.10f, Mathf.InverseLerp(9.5f, 14f, late)), 0f, 0f));

            RenderSettings.reflectionIntensity = _indoors ? 0.35f : 1f;
            if (_indoors)
            {
                sun.intensity = 0f; AirLight.Sun = Color.clear; RenderSettings.fog = false;
                var room = new SphericalHarmonicsL2(); Color light = Color.Lerp(new Color(0.52f, 0.49f, 0.45f), new Color(0.17f, 0.125f, 0.09f), Night);
                room.AddAmbientLight(light); room.AddDirectionalLight(Vector3.up, light, 0.35f);
                RenderSettings.ambientProbe = room;
            }

            if (Mathf.Abs(e - _reflected) > (e is > -10f and < 12f ? 0.6f : 2.5f)) { _reflected = e; Version++; }
        }
    }
}
