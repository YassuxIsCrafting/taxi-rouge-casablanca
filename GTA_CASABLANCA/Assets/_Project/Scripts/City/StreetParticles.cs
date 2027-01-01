using System.Collections.Generic;
using GTA.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace GTA.City
{
    /// <summary>
    /// Dust raised by the tyres of every car around the camera (more on dirt than on the roadway, more when the car slides), and dead leaves
    /// around the trees, which the wind and the draught of passing cars carry away.
    /// </summary>
    public sealed class StreetParticles : MonoBehaviour
    {
        public CityConfig config;
        public Material dust, leaf;
        [SerializeField] float dustRange = 70f, leafRange = 30f;

        sealed class Car { public VehicleController vc; public Vector3 last, vel; public readonly float[] owed = new float[4]; public GroundKind? ground; public float look; public bool seen; }
        struct Leaf { public Vector3 pos, vel, axis; public Quaternion rot; public Vector2 size; public float age, life, spin, ground, look; public bool on, resting; }

        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int[] LeafCount = { 130, 260, 400 };

        CityLayout _L; ParticleSystem _dust; readonly Dictionary<VehicleController, Car> _cars = new(); readonly List<VehicleController> _gone = new();
        Leaf[] _leaves; Vector4[] _tints; Matrix4x4[] _mats; Vector4[] _shownTints; Mesh _mesh; MaterialPropertyBlock _block;
        readonly List<PropSpot> _trees = new(); float _nextCars, _nextTrees; Vector3 _treesFrom;

        public ParticleSystem Dust => _dust;
        public int LeavesOut { get { int n = 0; foreach (var l in _leaves) if (l.on) n++; return n; } }
        public int LeavesFlying { get { int n = 0; foreach (var l in _leaves) if (l.on && !l.resting) n++; return n; } }

        public float LowestLeaf { get { float y = float.MaxValue; foreach (var l in _leaves) if (l.on) y = Mathf.Min(y, l.pos.y); return y; } }
        public Vector3 LeafAt(int i) => _leaves[i].pos;
        /// <summary>A leaf lying on the ground near this point, -1 if none.</summary>
        public int RestingNear(Vector3 p, float radius, out Vector3 at)
        {
            at = p; int best = -1; float d = radius * radius;
            for (int i = 0; i < _leaves.Length; i++)
            {
                float e = (_leaves[i].pos - p).sqrMagnitude;
                if (_leaves[i].on && _leaves[i].resting && _leaves[i].life - _leaves[i].age > 6f && e < d) { d = e; best = i; at = _leaves[i].pos; }
            }
            return best;
        }

        /// <summary>Wind at this place (m/s, horizontal): a breeze, with gusts that travel along the streets.</summary>
        public static Vector3 Wind(Vector3 p, float t)
        {
            float a = 0.6f + 0.7f * Mathf.Sin(t * 0.045f); var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float gust = Mathf.PerlinNoise(p.x * 0.028f - dir.x * t * 0.22f + 50f, p.z * 0.028f - dir.z * t * 0.22f + 50f);
            return dir * (0.5f + 11f * Mathf.Max(0f, gust - 0.52f));
        }

        void Start()
        {
            if (config == null || dust == null || leaf == null) { enabled = false; return; }
            _L = CityRuntime.GetLayout(config.seed); _block = new MaterialPropertyBlock();
            MakeDust(); MakeLeafMesh();
            int most = LeafCount[^1]; _leaves = new Leaf[most]; _tints = new Vector4[most]; _mats = new Matrix4x4[most]; _shownTints = new Vector4[most];
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        // ---------------------------------------------------------------- dust
        void MakeDust()
        {
            var go = new GameObject("Tyre Dust"); go.transform.SetParent(transform, false); _dust = go.AddComponent<ParticleSystem>();
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _dust.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 600; main.loop = true; main.playOnAwake = false;
            var em = _dust.emission; em.enabled = false; var sh = _dust.shape; sh.enabled = false;
            var size = _dust.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f, 0f, 2.2f), new Keyframe(1f, 1f, 0.3f, 0f)));
            var col = _dust.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.04f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var drag = _dust.limitVelocityOverLifetime; drag.enabled = true; drag.limit = 50f; drag.drag = 1.6f; drag.multiplyDragByParticleSize = false; drag.multiplyDragByParticleVelocity = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = dust; r.renderMode = ParticleSystemRenderMode.Billboard; r.maxParticleSize = 3f;
            r.shadowCastingMode = ShadowCastingMode.Off; r.sortMode = ParticleSystemSortMode.Distance;
            _dust.Play();
        }

        static float Dusty(GroundKind? g) => g switch
        {
            null => 0.65f, GroundKind.Sand => 1.6f, GroundKind.Concrete => 1.2f, GroundKind.Grass => 0.7f, GroundKind.Docks => 0.6f, GroundKind.Cobbles => 0.5f, _ => 0.35f,
        };

        static Color DustColor(GroundKind? g) => g switch
        {
            GroundKind.Sand => new Color(0.80f, 0.70f, 0.52f), GroundKind.Concrete => new Color(0.68f, 0.58f, 0.43f), GroundKind.Grass => new Color(0.52f, 0.46f, 0.33f), _ => new Color(0.74f, 0.67f, 0.57f),
        };

        void Follow(Vector3 eye)
        {
            if (Time.time >= _nextCars)
            {
                _nextCars = Time.time + 0.3f;
                foreach (var c in _cars.Values) c.seen = false;
                foreach (var v in FindObjectsByType<VehicleController>())
                {
                    if ((v.IsParked && !v.InTraffic) || (v.transform.position - eye).sqrMagnitude > dustRange * dustRange) continue;
                    if (!_cars.TryGetValue(v, out var c)) _cars[v] = c = new Car { vc = v, last = v.transform.position };
                    c.seen = true;
                }
                _gone.Clear(); foreach (var p in _cars) if (!p.Value.seen || p.Key == null) _gone.Add(p.Key);
                foreach (var v in _gone) _cars.Remove(v);
            }
            float dt = Time.deltaTime, part = QualitySettings.GetQualityLevel() == 0 ? 0.5f : 1f;
            foreach (var c in _cars.Values)
            {
                if (c.vc == null) continue;
                var t = c.vc.transform; var step = t.position - c.last; c.last = t.position;
                c.vel = step.magnitude > 90f * dt + 0.5f ? Vector3.zero : Vector3.Lerp(c.vel, step / dt, 1f - Mathf.Exp(-12f * dt));      // traffic is moved, not simulated
                float speed = c.vel.magnitude; if (speed < 1.2f) continue;
                if (Time.time >= c.look) { c.look = Time.time + 0.12f; c.ground = CityGround.At(_L, t.position.x, t.position.z, out _); }
                for (int i = 0; i < 4; i++)
                {
                    if (!c.vc.WheelOnGround(i, out var foot)) { c.owed[i] = 0f; continue; }
                    float slide = Mathf.Clamp01((c.vc.WheelSlide(i) - 1.5f) / 5f), strength = Dusty(c.ground) * Mathf.InverseLerp(1.5f, 13f, speed) + 1.3f * slide;
                    c.owed[i] += speed * dt * (0.9f + 1.3f * strength) * Mathf.Min(1f, strength * 2f) * (i < 2 ? 0.3f : 1f) * part;
                    while (c.owed[i] >= 1f) { c.owed[i] -= 1f; Puff(c, foot, strength, slide); }
                }
            }
        }

        void Puff(Car c, Vector3 foot, float strength, float slide)
        {
            var back = -c.vel.normalized; float size = Random.Range(0.9f, 1.5f) * (0.75f + 0.45f * Mathf.Min(strength, 1.6f));
            var color = Color.Lerp(DustColor(c.ground), new Color(0.80f, 0.79f, 0.77f), c.ground == null ? slide : slide * 0.2f);
            color.a = Mathf.Clamp(0.34f + 0.20f * strength, 0f, 0.66f) * Random.Range(0.7f, 1f);
            var p = new ParticleSystem.EmitParams
            {
                position = foot + back * (0.25f + Random.value * c.vel.magnitude * Time.deltaTime) + new Vector3(Random.Range(-0.12f, 0.12f), 0.10f, Random.Range(-0.12f, 0.12f)),
                velocity = c.vel * Random.Range(0.10f, 0.22f) + Wind(foot, Time.time) * 0.5f + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.35f, 1.0f), Random.Range(-0.5f, 0.5f)),
                startSize = size, startLifetime = Random.Range(0.8f, 1.9f), startColor = color, rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-25f, 25f),
            };
            _dust.Emit(p, 1);
        }

        // ---------------------------------------------------------------- leaves
        void MakeLeafMesh()
        {
            // one leaf, 1 x 1, folded along its stem
            _mesh = new Mesh { name = "Blown Leaf", hideFlags = HideFlags.DontSave };
            _mesh.vertices = new[] { new Vector3(-0.5f, 0.12f, -0.5f), new Vector3(0, 0, -0.5f), new Vector3(0.5f, 0.12f, -0.5f), new Vector3(-0.5f, 0.16f, 0.5f), new Vector3(0, 0.06f, 0.5f), new Vector3(0.5f, 0.16f, 0.5f) };
            _mesh.uv = new[] { new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(1, 1) };
            _mesh.triangles = new[] { 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5 };
            _mesh.RecalculateNormals(); _mesh.UploadMeshData(true);
        }

        void Grow(int i, bool settled)
        {
            ref var l = ref _leaves[i]; l.on = false;
            if (_trees.Count == 0) return;
            var tree = _trees[Random.Range(0, _trees.Count)]; bool palm = tree.kind == PropKind.Palm;
            l.resting = settled || Random.value < 0.6f;
            var around = Random.insideUnitCircle * (l.resting ? 5.5f : palm ? 3f : 2.2f);
            l.pos = tree.pos + new Vector3(around.x, 0f, around.y); CityGround.At(_L, l.pos.x, l.pos.z, out l.ground);
            l.pos.y = l.resting ? l.ground + 0.02f : tree.pos.y + (palm ? Random.Range(9f, 12f) : Random.Range(3f, 5f)) * tree.scale;
            l.size = palm ? new Vector2(Random.Range(0.05f, 0.08f), Random.Range(0.35f, 0.60f)) : new Vector2(Random.Range(0.08f, 0.12f), Random.Range(0.14f, 0.22f));
            l.vel = Vector3.zero; l.axis = Random.onUnitSphere; l.spin = Random.Range(-260f, 260f);
            l.rot = l.resting ? Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f)) : Random.rotation;
            l.age = 0f; l.life = Random.Range(14f, 32f); l.look = 0f; l.on = true;
            float dry = Random.value;
            Color c = palm ? Color.Lerp(new Color(0.50f, 0.40f, 0.20f), new Color(0.36f, 0.42f, 0.16f), dry * 0.6f)
                : dry < 0.35f ? new Color(0.26f, 0.38f, 0.12f) : dry < 0.7f ? new Color(0.58f, 0.42f, 0.10f) : new Color(0.46f, 0.22f, 0.08f);
            _tints[i] = c.linear * Random.Range(0.8f, 1.2f);
        }

        void Blow(Vector3 eye, Vector3 ahead)
        {
            var focus = eye + ahead * 14f;
            bool first = _treesFrom == Vector3.zero;
            if (Time.time >= _nextTrees || (focus - _treesFrom).sqrMagnitude > 400f)
            {
                first |= (focus - _treesFrom).sqrMagnitude > 2500f; _nextTrees = Time.time + 1f; _treesFrom = focus; _trees.Clear();
                foreach (var p in _L.props)
                    if (p.kind is PropKind.Palm or PropKind.Ficus && new Vector2(p.pos.x - focus.x, p.pos.z - focus.z).sqrMagnitude < leafRange * leafRange) _trees.Add(p);
            }
            float dt = Mathf.Min(Time.deltaTime, 0.05f), now = Time.time; int count = LeafCount[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2)], shown = 0;
            for (int i = 0; i < _leaves.Length; i++)
            {
                ref var l = ref _leaves[i];
                if (i >= count) { l.on = false; continue; }
                l.age += dt;
                if (!l.on || l.age > l.life || new Vector2(l.pos.x - focus.x, l.pos.z - focus.z).sqrMagnitude > leafRange * leafRange * 1.5f)
                {
                    if (l.on || first || Random.value < dt) Grow(i, first);
                    if (!l.on) continue;
                }
                var air = Wind(l.pos, now); float lift = Mathf.Max(0f, air.magnitude - 1.6f) * 0.55f;
                foreach (var c in _cars.Values)
                {
                    if (c.vc == null || c.vel.sqrMagnitude < 9f) continue;
                    var q = Quaternion.Inverse(c.vc.transform.rotation) * (l.pos - c.vc.transform.position); float hw = c.vc.HalfWidth, hl = c.vc.HalfLength;
                    if (q.y > 2.2f || Mathf.Abs(q.x) > hw + 1.4f || q.z > hl + 0.6f || q.z < -hl - 6f) continue;
                    float near = Mathf.Clamp01((hw + 1.4f - Mathf.Abs(q.x)) / 1.2f) * (q.z > -hl ? 1f : 1f - (-hl - q.z) / 6f), v = Mathf.Min(c.vel.magnitude, 25f);
                    air += c.vel.normalized * (v * 0.55f * near) + c.vc.transform.right * (Mathf.Sign(q.x) * v * 0.16f * near); lift += v * 0.20f * near;      // carried along, thrown aside and up
                }
                if (l.resting)
                {
                    if (lift < 0.35f + 0.5f * Mathf.Repeat(l.life, 1f)) goto Draw;      // each one holds more or less well
                    l.resting = false; l.vel = air * 0.3f + Vector3.up * Random.Range(0.6f, 1.6f); l.spin = Random.Range(-500f, 500f);
                }
                if (now >= l.look) { l.look = now + 0.2f; CityGround.At(_L, l.pos.x, l.pos.z, out l.ground); }
                float flutter = Mathf.Sin(now * 5f + i * 1.7f);
                var want = air + new Vector3(flutter * 0.6f, lift - 1.15f + 0.35f * flutter, Mathf.Cos(now * 4.1f + i) * 0.6f);
                l.vel = Vector3.Lerp(l.vel, want, 1f - Mathf.Exp(-3.2f * dt)); l.pos += l.vel * dt;
                float turn = Mathf.Clamp01(l.vel.magnitude / 2.5f); l.rot = (Quaternion.AngleAxis(l.spin * turn * dt, l.axis) * l.rot).normalized;
                if (l.pos.y <= l.ground + 0.02f)
                {
                    l.pos.y = l.ground + 0.02f;
                    if (lift < 0.35f) { l.resting = true; l.vel = Vector3.zero; l.rot = Quaternion.Euler(Random.Range(-12f, 12f), l.rot.eulerAngles.y, Random.Range(-12f, 12f)); }
                    else l.vel.y = Random.Range(0.3f, 1.1f);                                // skips along the ground
                }
                Draw:
                float s = Mathf.Clamp01(Mathf.Min(l.age * 2f, l.life - l.age));
                _mats[shown] = Matrix4x4.TRS(l.pos, l.rot, new Vector3(l.size.x, l.size.x, l.size.y) * s); _shownTints[shown++] = _tints[i];
            }
            if (shown == 0) return;
            _block.SetVectorArray(Tint, _shownTints);
            var rp = new RenderParams(leaf) { worldBounds = new Bounds(focus, Vector3.one * leafRange * 3f), matProps = _block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            Graphics.RenderMeshInstanced(rp, _mesh, 0, _mats, shown);
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || Time.deltaTime <= 0f && _treesFrom == Vector3.zero) return;
            var ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (Time.deltaTime > 0f) Follow(cam.transform.position);
            Blow(cam.transform.position, ahead);
        }
    }
}
