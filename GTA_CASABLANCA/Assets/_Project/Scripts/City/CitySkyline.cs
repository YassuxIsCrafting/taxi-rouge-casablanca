using UnityEngine;

namespace GTA.City
{
    /// <summary>
    /// Always-loaded distant version of the whole city (like GTA's LOD skyline): ground, roads, sea, surrounding
    /// countryside and every building as a light box with a tiling window texture. Slightly inset/lower than the
    /// detailed sector geometry, so it hides itself wherever a sector is loaded.
    /// </summary>
    [ExecuteAlways]
    public sealed class CitySkyline : MonoBehaviour
    {
        public CityConfig config;
        [SerializeField] float horizon = 6000f;
        GameObject _built;

        static readonly int SkyMap = Shader.PropertyToID("_CitySky"), SkyRect = Shader.PropertyToID("_CitySkyRect");

        void OnEnable() { ShowOcclusion(); Build(); }
        void OnDisable() { Shader.SetGlobalVector(SkyRect, Vector4.zero); Clear(); }

        /// <summary>Gives every GTA/Weathered surface the map of the open sky between the buildings.</summary>
        public void ShowOcclusion()
        {
            if (config == null || config.skyMap == null) { Shader.SetGlobalVector(SkyRect, Vector4.zero); return; }
            var b = CityRuntime.GetLayout(config.seed).bounds;
            Shader.SetGlobalTexture(SkyMap, config.skyMap);
            Shader.SetGlobalVector(SkyRect, new Vector4(b.x0, b.z0, 1f / b.W, 1f / b.D));
        }

        public void Build()
        {
            if (_built != null || config == null) return;
            var L = CityRuntime.GetLayout(config.seed);
            bool preview = !Application.isPlaying;
            _built = new GameObject("_Skyline");
            _built.transform.SetParent(transform, false);
            if (preview) _built.hideFlags = HideFlags.DontSave;

            var flat = new MeshSink();
            var bld = new MeshSink();
            // ground: city land, countryside ring, sea
            var land = new RectF(L.bounds.x0, L.bounds.z0, L.bounds.x1, L.coastZ);
            flat.Floor(config.distantGround, new RectF(-horizon, -horizon, horizon, L.bounds.z0), -0.06f, 40f);
            flat.Floor(config.distantGround, new RectF(-horizon, L.bounds.z0, L.bounds.x0, L.coastZ), -0.06f, 40f);
            flat.Floor(config.distantGround, new RectF(L.bounds.x1, L.bounds.z0, horizon, L.coastZ), -0.06f, 40f);
            flat.Floor(config.concrete, land, -0.06f, 6f);
            flat.Floor(config.water, new RectF(-horizon, L.coastZ - 60f, horizon, horizon), -0.6f, 30f);
            foreach (var g in L.grounds)
                if (g.y > 0.1f || g.kind == GroundKind.Sand || g.kind == GroundKind.Docks)
                    flat.Floor(config.Ground(g.kind), g.rect, g.y - 0.05f, 6f);
            foreach (var r in L.roads)
                foreach (var p in r.Pieces())
                    flat.Floor(config.distantRoad, r.PieceRect(p), -0.04f, 10f);
            foreach (var b in L.blocks)
                flat.Floor(b.zone == Zone.Park ? config.grass : config.sidewalk, b.rect, 0.1f, 6f);

            // buildings: inset box, window texture tiling 3.3 m x 3.2 m
            foreach (var b in L.buildings)
            {
                var r = b.rect.Inset(0.45f);
                if (!r.Valid) continue;
                float par = b.kind == BuildingKind.Villa ? 0.6f : b.kind == BuildingKind.Tower ? 1.5f : 1.0f;
                float y0 = b.baseY, y1 = b.baseY + b.Height + par - 0.45f; // stays under the detailed roof
                BoxWindows(bld, config.skyline, r, y0, y1);
            }
            foreach (var w in L.walls) bld.Box(config.wall, w.rect.Inset(0.2f), 0f, w.height - 0.2f, 3f);
            flat.Emit(_built.transform, "SkylineGround", gameObject.layer, false, preview);
            bld.Emit(_built.transform, "SkylineBuildings", gameObject.layer, false, preview);
        }

        static void BoxWindows(MeshSink s, Material m, RectF r, float y0, float y1)
        {
            void Face(Vector3 a, Vector3 b, float len)
            {
                float u = Mathf.Max(1, Mathf.Round(len / 3.3f)), v = (y1 - y0) / 3.2f;
                s.Quad(m, new Vector3(a.x, y0, a.z), new Vector3(b.x, y0, b.z), new Vector3(b.x, y1, b.z), new Vector3(a.x, y1, a.z),
                    new Vector2(0, 0), new Vector2(u, 0), new Vector2(u, v), new Vector2(0, v));
            }
            Face(new Vector3(r.x0, 0, r.z0), new Vector3(r.x1, 0, r.z0), r.W);
            Face(new Vector3(r.x1, 0, r.z0), new Vector3(r.x1, 0, r.z1), r.D);
            Face(new Vector3(r.x1, 0, r.z1), new Vector3(r.x0, 0, r.z1), r.W);
            Face(new Vector3(r.x0, 0, r.z1), new Vector3(r.x0, 0, r.z0), r.D);
            s.Quad(m, new Vector3(r.x0, y1, r.z0), new Vector3(r.x1, y1, r.z0), new Vector3(r.x1, y1, r.z1), new Vector3(r.x0, y1, r.z1),
                Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        }

        void Clear()
        {
            if (_built == null) return;
            foreach (var mf in _built.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) { if (Application.isPlaying) Destroy(mf.sharedMesh); else DestroyImmediate(mf.sharedMesh); }
            if (Application.isPlaying) Destroy(_built); else DestroyImmediate(_built);
            _built = null;
        }
    }
}
