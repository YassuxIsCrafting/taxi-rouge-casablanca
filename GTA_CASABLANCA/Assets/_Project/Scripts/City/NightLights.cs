using GTA.Core;
using GTA.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>
    /// Lights of the street at night. The lamps are drawn once into a map of the city which GTA/Weathered reads (thousands of lamps for
    /// the price of one texture) and from which people get their light; real beams are kept for the headlights of the car being driven and of the nearest ones on the road.
    /// </summary>
    [ExecuteAlways]
    public sealed class NightLights : MonoBehaviour
    {
        public CityConfig config;
        [SerializeField] float beamRange = 90f;
        [SerializeField] float beamGlow = 0.7f;
        const int Beams = 4;                                    // the most lights the Bas renderer puts on one mesh
        const float Head = 7.6f, Reach = 26f;

        static readonly int Map = Shader.PropertyToID("_LampMap"), MapRect = Shader.PropertyToID("_LampRect");
        Texture2D _map; byte[] _px; Vector4 _rect; Light[] _beams; readonly VehicleController[] _on = new VehicleController[Beams]; float _next;

        public int BeamsOn { get { int n = 0; if (_beams != null) foreach (var b in _beams) if (b.enabled) n++; return n; } }
        public Texture2D LampMap => _map;

        void OnEnable()
        {
            if (config == null) return;
            var L = CityRuntime.GetLayout(config.seed); var r = L.bounds;
            if (_map == null) _map = Draw(L, out _px);
            Shader.SetGlobalTexture(Map, _map); _rect = new Vector4(r.x0, r.z0, 1f / r.W, 1f / r.D);
            Shader.SetGlobalVector(MapRect, _rect);
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(MapRect, Vector4.zero); AirLight.ClearBeams();
            if (_map != null) { if (Application.isPlaying) Destroy(_map); else DestroyImmediate(_map); _map = null; }
        }

        static Texture2D Draw(CityLayout L, out byte[] px)
        {
            const float cell = 2f; var r = L.bounds;
            int w = Mathf.Min(4096, Mathf.CeilToInt(r.W / cell)), h = Mathf.Min(4096, Mathf.CeilToInt(r.D / cell));
            float sx = r.W / w, sz = r.D / h; var v = new float[w * h];
            foreach (var p in L.props)
            {
                if (p.kind != PropKind.Lamp) continue;
                int x0 = Mathf.Max(0, (int)((p.pos.x - Reach - r.x0) / sx)), x1 = Mathf.Min(w - 1, (int)((p.pos.x + Reach - r.x0) / sx));
                int z0 = Mathf.Max(0, (int)((p.pos.z - Reach - r.z0) / sz)), z1 = Mathf.Min(h - 1, (int)((p.pos.z + Reach - r.z0) / sz));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    float dx = r.x0 + (x + 0.5f) * sx - p.pos.x, dz = r.z0 + (z + 0.5f) * sz - p.pos.z, d2 = dx * dx + dz * dz;
                    float cos2 = Head * Head / (Head * Head + d2), edge = Mathf.Clamp01(1f - d2 / (Reach * Reach));
                    v[z * w + x] += cos2 * Mathf.Sqrt(cos2) * edge;       // a lamp facing down, spread by its glass
                }
            }
            px = new byte[w * h]; for (int i = 0; i < px.Length; i++) px[i] = (byte)(255f * Mathf.Clamp01(v[i] / 1.5f));
            var t = new Texture2D(w, h, TextureFormat.R8, false, true) { name = "Lamp Map", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            t.SetPixelData(px, 0); t.Apply(false, true);
            return t;
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            _beams = new Light[Beams];
            for (int i = 0; i < Beams; i++)
            {
                var l = new GameObject("Headlights " + i).AddComponent<Light>(); l.transform.SetParent(transform, false);
                l.type = LightType.Spot; l.range = 38f; l.spotAngle = 62f; l.innerSpotAngle = 18f; l.color = new Color(1f, 0.90f, 0.74f);
                l.shadows = LightShadows.None; l.enabled = false; _beams[i] = l;
            }
        }

        void LateUpdate()
        {
            if (_beams == null || _beams.Length == 0) return;      // empty for a frame in the editor, after a compilation
            if (Time.time >= _nextPeople) { _nextPeople = Time.time + 0.12f; LightPeople(); }
            bool night = DayNight.Night > 0.25f;
            if (Time.time >= _next || !night) { _next = Time.time + 0.4f; Choose(night); }
            AirLight.ClearBeams();
            for (int i = 0; i < Beams; i++)
            {
                var car = _on[i]; bool on = night && car != null;
                if (_beams[i].enabled != on) _beams[i].enabled = on;
                if (!on) continue;
                var t = car.transform;
                _beams[i].intensity = 55f * DayNight.Night;
                _beams[i].transform.SetPositionAndRotation(t.position + t.up * 0.75f + t.forward * (car.HalfLength + 0.15f), t.rotation * Quaternion.Euler(5f, 0f, 0f));
                for (int side = -1; side <= 1; side += 2)               // what is seen of it in the air: one beam per lamp
                    AirLight.AddBeam(t.position + t.up * 0.68f + t.forward * (car.HalfLength - 0.05f) + t.right * (side * car.HalfWidth * 0.72f), t.rotation * Quaternion.Euler(2.5f, side * 1.5f, 0f) * Vector3.forward, new Color(1f, 0.84f, 0.62f) * (beamGlow * DayNight.Night));
            }
        }

        float _nextPeople, _nextLook; bool _peopleLit; SkinnedMeshRenderer[] _people = System.Array.Empty<SkinnedMeshRenderer>();
        MaterialPropertyBlock _block; readonly SphericalHarmonicsL2[] _sh = new SphericalHarmonicsL2[1];

        /// <summary>Light of the street lamps at this place, 0 to 1.5.</summary>
        public float LampsAt(Vector3 p)
        {
            if (_px == null || DayNight.Indoors) return 0f;
            int w = _map.width, h = _map.height; float fx = (p.x - _rect.x) * _rect.z * w - 0.5f, fz = (p.z - _rect.y) * _rect.w * h - 0.5f;
            int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
            if (x < 0 || z < 0 || x >= w - 1 || z >= h - 1) return 0f;
            float a = Mathf.Lerp(_px[z * w + x], _px[z * w + x + 1], fx - x), b = Mathf.Lerp(_px[(z + 1) * w + x], _px[(z + 1) * w + x + 1], fx - x);
            return Mathf.Lerp(a, b, fz - z) / 255f * 1.5f;
        }

        /// <summary>People have an ordinary shader: the lamps are added to the sky light each one receives.</summary>
        void LightPeople()
        {
            float night = DayNight.Night;
            if (night <= 0f && !_peopleLit) return;
            if (Time.time >= _nextLook) { _nextLook = Time.time + 1f; _people = FindObjectsByType<SkinnedMeshRenderer>(); }
            _block ??= new MaterialPropertyBlock();
            foreach (var r in _people)
            {
                if (r == null) continue;
                if (night <= 0f) { r.lightProbeUsage = LightProbeUsage.BlendProbes; continue; }
                _sh[0] = RenderSettings.ambientProbe;
                var lamp = new Color(1f, 0.60f, 0.27f) * (LampsAt(r.bounds.center) * night * 2.2f);
                _sh[0].AddAmbientLight(lamp * 0.35f); _sh[0].AddDirectionalLight(Vector3.up, lamp, 0.5f);
                r.GetPropertyBlock(_block); _block.CopySHCoefficientArraysFrom(_sh); r.SetPropertyBlock(_block);
                r.lightProbeUsage = LightProbeUsage.CustomProvided;
            }
            _peopleLit = night > 0f;
        }

        /// <summary>The car being driven first, then the nearest ones that are moving or waiting in the traffic.</summary>
        void Choose(bool night)
        {
            System.Array.Clear(_on, 0, Beams);
            if (!night || Camera.main == null) return;
            var cam = Camera.main.transform; var best = new float[Beams]; System.Array.Fill(best, beamRange * beamRange);
            foreach (var car in FindObjectsByType<VehicleController>())
            {
                if (car.IsParked && !car.InTraffic) continue;
                var to = car.transform.position - cam.position; float d = to.sqrMagnitude;
                if (car.HasDriver) d = -1f; else if (Vector3.Dot(to, cam.forward) < -12f) continue;
                for (int i = 0; i < Beams; i++)
                {
                    if (d >= best[i]) continue;
                    for (int k = Beams - 1; k > i; k--) { best[k] = best[k - 1]; _on[k] = _on[k - 1]; }
                    best[i] = d; _on[i] = car; break;
                }
            }
        }
    }
}
