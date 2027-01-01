using GTA.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>
    /// What paintwork, windows and wet-looking ground reflect: the sky everywhere, and around the player the street itself,
    /// from a small cube map redrawn face by face as they move (Moyen and Ultra; the sky alone in Bas).
    /// </summary>
    public sealed class CityReflections : MonoBehaviour
    {
        [SerializeField] float step = 18f, range = 110f;
        ReflectionProbe _sky, _street;
        Transform _cam;
        Vector3 _at = new(1e6f, 0f, 0f);
        int _level = -1, _pending = -1;

        public Texture SkyTexture => _sky != null ? _sky.realtimeTexture : null;
        public bool StreetOn => _street != null && _street.enabled;
        public int Redraws { get; private set; }

        ReflectionProbe Probe(string n, int mask, float far)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime; p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.hdr = true; p.shadowDistance = 0f; p.cullingMask = mask; p.nearClipPlane = 0.5f; p.farClipPlane = far;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            return p;
        }

        void Start()
        {
            _sky = Probe("Sky Reflection", 0, 10f);
            _sky.resolution = 128; _sky.size = Vector3.one * 0.1f; _sky.transform.position = Vector3.down * 500f;   // only its picture is used
            _sky.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _pending = _sky.RenderProbe();
            _street = Probe("Street Reflection", ~LayerMask.GetMask(GameLayers.Vehicle, GameLayers.NPC, GameLayers.Player, GameLayers.Trigger, "UI"), 260f);
            _street.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _street.size = new Vector3(range * 2f, 90f, range * 2f); _street.blendDistance = 20f;
            _street.enabled = false;
        }

        void Update()
        {
            if (_sky != null && _lit != DayNight.Version && _pending < 0)
            {
                _lit = DayNight.Version; _pending = _sky.RenderProbe();      // the sky has changed: so has everything that mirrors it
                _at = new Vector3(1e6f, 0f, 0f);
            }
            if (_pending >= 0 && _sky.IsFinishedRendering(_pending))
            {
                _pending = -1;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = _sky.realtimeTexture;
            }
            int q = QualitySettings.GetQualityLevel();
            if (q != _level)
            {
                _level = q; _at = new Vector3(1e6f, 0f, 0f);
                _street.enabled = q > 0; _street.resolution = q > 1 ? 256 : 128;
            }
            if (!_street.enabled) return;
            if (_cam == null) { if (Camera.main == null) return; _cam = Camera.main.transform; }
            Vector3 p = _cam.position; p.y = Mathf.Max(2.2f, p.y);
            if ((p - _at).sqrMagnitude < step * step || Redraws > 0 && !_street.IsFinishedRendering(_last)) return;
            _at = p; _street.transform.position = p;
            _last = _street.RenderProbe(); Redraws++;
        }

        int _last, _lit;
        /// <summary>The state of the sky (DayNight.Version) being reflected.</summary>
        public int SkyVersion => _lit;
    }
}
