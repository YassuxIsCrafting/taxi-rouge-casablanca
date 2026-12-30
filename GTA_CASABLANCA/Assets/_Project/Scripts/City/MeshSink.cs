using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>Accumulates quads/boxes per material, then emits one GameObject per material (32-bit indices).</summary>
    public sealed class MeshSink
    {
        /// <summary>32 bytes instead of 48: the city holds some ten million vertices.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct Vert
        {
            public Vector3 p;
            public uint n, tg;          // four signed bytes each
            public uint shade;          // baked occlusion, grey
            public Vector2 uv;
            public Vert(Vector3 p, uint n, uint tg, Vector2 uv, float shade)
            {
                this.p = p; this.n = n; this.tg = tg; this.uv = uv;
                uint g = (uint)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f); this.shade = g | g << 8 | g << 16 | 0xFF000000u;
            }
        }

        static readonly VertexAttributeDescriptor[] Format =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        static uint Pack(Vector3 d, float w)
        {
            static uint B(float f) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1f, 1f) * 127f);
            return B(d.x) | B(d.y) << 8 | B(d.z) << 16 | B(w) << 24;
        }

        sealed class Data
        {
            public readonly List<Vert> v = new();
            public readonly List<int> t = new();
        }

        // Reference comparer: this class is filled on a worker thread, Unity's Object equality may touch native code.
        sealed class RefEq : IEqualityComparer<Material>
        {
            public bool Equals(Material a, Material b) => ReferenceEquals(a, b);
            public int GetHashCode(Material o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        readonly Dictionary<Material, Data> _data = new(new RefEq());

        Data Get(Material m)
        {
            if (!_data.TryGetValue(m, out var d)) _data[m] = d = new Data();
            return d;
        }

        /// <summary>Quad seen from its front: a = bottom-left, b = bottom-right, c = top-right, d = top-left.</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud) =>
            Quad(m, a, b, c, d, ua, ub, uc, ud, Vector4.one);

        /// <summary>shade = baked occlusion of a, b, c and d (1 = open).</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector4 shade)
        {
            if (ReferenceEquals(m, null)) return;
            var D = Get(m);
            int i = D.v.Count;
            var nrm = Vector3.Cross(d - a, b - a).normalized;
            // analytic tangent from the quad edges and their UV deltas (no RecalculateTangents needed)
            Vector3 e1 = b - a, e2 = d - a; float du1 = ub.x - ua.x, dv1 = ub.y - ua.y, du2 = ud.x - ua.x, dv2 = ud.y - ua.y;
            float det = du1 * dv2 - du2 * dv1;
            Vector3 T = Mathf.Abs(det) > 1e-8f ? (e1 * dv2 - e2 * dv1) / det : e1;
            Vector3 Bt = Mathf.Abs(det) > 1e-8f ? (e2 * du1 - e1 * du2) / det : e2;
            T = (T - nrm * Vector3.Dot(nrm, T)).normalized;
            float w = Vector3.Dot(Vector3.Cross(nrm, T), Bt) < 0f ? -1f : 1f;
            uint pn = Pack(nrm, 0f), pt = Pack(T, w);
            D.v.Add(new Vert(a, pn, pt, ua, shade.x)); D.v.Add(new Vert(b, pn, pt, ub, shade.y)); D.v.Add(new Vert(c, pn, pt, uc, shade.z)); D.v.Add(new Vert(d, pn, pt, ud, shade.w));
            D.t.Add(i); D.t.Add(i + 3); D.t.Add(i + 2);
            D.t.Add(i); D.t.Add(i + 2); D.t.Add(i + 1);
        }

        /// <summary>
        /// Wall panel (a, b, c, d and uv as in Quad) with a rectangular opening cut in it: the wall round it, four reveals and the
        /// window set back by depth metres, darker towards the bottom of the recess. top = shade under a balcony or a cornice. open is in fractions of the panel; the reveals show the reveal rectangle of the atlas.
        /// </summary>
        public void Opening(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Rect open, float depth, Rect reveal, float top = 1f)
        {
            if (ReferenceEquals(m, null)) return;
            Vector3 At(float x, float y) => Vector3.LerpUnclamped(Vector3.LerpUnclamped(a, b, x), Vector3.LerpUnclamped(d, c, x), y);
            Vector2 Uv(float x, float y) => new(uv.xMin + uv.width * x, uv.yMin + uv.height * y);
            float S(float y) => Mathf.Lerp(1f, top, Mathf.InverseLerp(0.35f, 1f, y));
            float x0 = open.xMin, x1 = open.xMax, y0 = open.yMin, y1 = open.yMax;
            Vector3 n = Vector3.Cross(d - a, b - a).normalized, back = n * -depth;
            Vector3 p0 = At(x0, y0), p1 = At(x1, y0), p2 = At(x1, y1), p3 = At(x0, y1);

            // the wall: outer and inner rectangle share one flat normal, eight vertices
            var D = Get(m); int i = D.v.Count;
            Vector3 T = (b - a).normalized; float w = Vector3.Dot(Vector3.Cross(n, T), d - a) < 0f ? -1f : 1f;
            uint pn = Pack(n, 0f), pt = Pack(T, w);
            void Add(Vector3 p, Vector2 q, float y) => D.v.Add(new Vert(p, pn, pt, q, S(y)));
            Add(a, Uv(0, 0), 0f); Add(b, Uv(1, 0), 0f); Add(c, Uv(1, 1), 1f); Add(d, Uv(0, 1), 1f);
            Add(p0, Uv(x0, y0), y0); Add(p1, Uv(x1, y0), y0); Add(p2, Uv(x1, y1), y1); Add(p3, Uv(x0, y1), y1);
            for (int k = 0; k < 4; k++)
            {
                int o0 = i + k, o1 = i + (k + 1) % 4, i0 = i + 4 + k, i1 = i + 4 + (k + 1) % 4;
                D.t.Add(o0); D.t.Add(i0); D.t.Add(i1); D.t.Add(o0); D.t.Add(i1); D.t.Add(o1);
            }

            Vector2 ra = new(reveal.xMin, reveal.yMin), rb = new(reveal.xMax, reveal.yMin), rc = new(reveal.xMax, reveal.yMax), rd = new(reveal.xMin, reveal.yMax);
            float f0 = S(y0) * 0.9f, f1 = S(y1) * 0.85f, b0 = f0 * 0.65f, b1 = f1 * 0.55f;      // front and back edges, bottom and top
            Quad(m, p0, p0 + back, p3 + back, p3, ra, rb, rc, rd, new Vector4(f0, b0, b1, f1));      // left
            Quad(m, p1 + back, p1, p2, p2 + back, ra, rb, rc, rd, new Vector4(b0, f0, f1, b1));      // right
            Quad(m, p0, p1, p1 + back, p0 + back, ra, rb, rc, rd, new Vector4(f0, f0, b0, b0));      // sill
            Quad(m, p3 + back, p2 + back, p2, p3, ra, rb, rc, rd, new Vector4(b1, b1, f1, f1));      // head
            Quad(m, p0 + back, p1 + back, p2 + back, p3 + back, Uv(x0, y0), Uv(x1, y0), Uv(x1, y1), Uv(x0, y1), new Vector4(f0, f0, b1 * 1.2f, b1 * 1.2f));
        }

        /// <summary>Quad with world-space planar UVs (tile = metres per texture repeat).</summary>
        public void QuadWorld(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tile, bool vertical = false)
        {
            Vector2 P(Vector3 p) => vertical ? new Vector2((p.x + p.z) / tile, p.y / tile) : new Vector2(p.x / tile, p.z / tile);
            Quad(m, a, b, c, d, P(a), P(b), P(c), P(d));
        }

        /// <summary>Horizontal quad facing up over a rectangle.</summary>
        public void Floor(Material m, RectF r, float y, float tile)
        {
            QuadWorld(m, new Vector3(r.x0, y, r.z0), new Vector3(r.x1, y, r.z0), new Vector3(r.x1, y, r.z1), new Vector3(r.x0, y, r.z1), tile);
        }

        /// <summary>Vertical faces of a rectangle from y0 to y1 (outward), with world UVs.</summary>
        public void Sides(Material m, RectF r, float y0, float y1, float tile, bool s = true, bool e = true, bool n = true, bool w = true)
        {
            if (y1 - y0 < 0.001f) return;
            if (s) QuadWorld(m, new Vector3(r.x0, y0, r.z0), new Vector3(r.x1, y0, r.z0), new Vector3(r.x1, y1, r.z0), new Vector3(r.x0, y1, r.z0), tile, true);
            if (e) QuadWorld(m, new Vector3(r.x1, y0, r.z0), new Vector3(r.x1, y0, r.z1), new Vector3(r.x1, y1, r.z1), new Vector3(r.x1, y1, r.z0), tile, true);
            if (n) QuadWorld(m, new Vector3(r.x1, y0, r.z1), new Vector3(r.x0, y0, r.z1), new Vector3(r.x0, y1, r.z1), new Vector3(r.x1, y1, r.z1), tile, true);
            if (w) QuadWorld(m, new Vector3(r.x0, y0, r.z1), new Vector3(r.x0, y0, r.z0), new Vector3(r.x0, y1, r.z0), new Vector3(r.x0, y1, r.z1), tile, true);
        }

        public void Box(Material m, RectF r, float y0, float y1, float tile)
        {
            Floor(m, r, y1, tile);
            Sides(m, r, y0, y1, tile);
        }

        /// <summary>Box whose every face maps to one atlas rectangle (used for facade trims and balconies).</summary>
        public void BoxTile(Material m, Vector3 min, Vector3 max, Rect uv)
        {
            Vector2 a = new(uv.xMin, uv.yMin), b = new(uv.xMax, uv.yMin), c = new(uv.xMax, uv.yMax), d = new(uv.xMin, uv.yMax);
            Vector3 p000 = min, p100 = new(max.x, min.y, min.z), p110 = new(max.x, max.y, min.z), p010 = new(min.x, max.y, min.z);
            Vector3 p001 = new(min.x, min.y, max.z), p101 = new(max.x, min.y, max.z), p111 = max, p011 = new(min.x, max.y, max.z);
            Quad(m, p000, p100, p110, p010, a, b, c, d);   // -z
            Quad(m, p100, p101, p111, p110, a, b, c, d);   // +x
            Quad(m, p101, p001, p011, p111, a, b, c, d);   // +z
            Quad(m, p001, p000, p010, p011, a, b, c, d);   // -x
            Quad(m, p010, p110, p111, p011, a, b, c, d);   // top
            Quad(m, p001, p101, p100, p000, a, b, c, d);   // bottom
        }

        public int VertexCount { get { int n = 0; foreach (var d in _data.Values) n += d.v.Count; return n; } }

        /// <summary>Creates child GameObjects (one per material) under parent.</summary>
        public void Emit(Transform parent, string prefix, int layer, bool castShadows, bool editorOnlyObjects)
        {
            foreach (var _ in EmitSteps(parent, prefix, layer, castShadows, editorOnlyObjects)) { }
        }

        /// <summary>Same as Emit, yielding after each mesh so callers can spread the work over frames.</summary>
        public IEnumerable<bool> EmitSteps(Transform parent, string prefix, int layer, bool castShadows, bool editorOnlyObjects)
        {
            foreach (var kv in new List<KeyValuePair<Material, Data>>(_data))
            {
                var d = kv.Value;
                if (d.v.Count == 0) continue;
                var mesh = new Mesh { name = $"{prefix}_{kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertexBufferParams(d.v.Count, Format);
                mesh.SetVertexBufferData(d.v, 0, 0, d.v.Count);
                mesh.SetTriangles(d.t, 0);
                mesh.RecalculateBounds();            // SetVertexBufferData does not: without it every mesh is culled
                if (Application.isPlaying) mesh.UploadMeshData(true);     // nothing reads it back: no second copy in memory
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                go.isStatic = !editorOnlyObjects && false; // runtime-built: static batching not applicable
                if (editorOnlyObjects) { go.hideFlags = HideFlags.DontSave; mesh.hideFlags = HideFlags.DontSave; }
                yield return true;
            }
            _data.Clear();
        }
    }
}
