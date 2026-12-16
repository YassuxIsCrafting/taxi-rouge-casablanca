using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.City
{
    /// <summary>Accumulates quads/boxes per material, then emits one GameObject per material (32-bit indices).</summary>
    public sealed class MeshSink
    {
        sealed class Data
        {
            public readonly List<Vector3> v = new();
            public readonly List<Vector3> n = new();
            public readonly List<Vector2> uv = new();
            public readonly List<Vector4> tg = new();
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
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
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
            var tan = new Vector4(T.x, T.y, T.z, w);
            D.tg.Add(tan); D.tg.Add(tan); D.tg.Add(tan); D.tg.Add(tan);
            D.v.Add(a); D.v.Add(b); D.v.Add(c); D.v.Add(d);
            D.n.Add(nrm); D.n.Add(nrm); D.n.Add(nrm); D.n.Add(nrm);
            D.uv.Add(ua); D.uv.Add(ub); D.uv.Add(uc); D.uv.Add(ud);
            D.t.Add(i); D.t.Add(i + 3); D.t.Add(i + 2);
            D.t.Add(i); D.t.Add(i + 2); D.t.Add(i + 1);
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
                mesh.SetVertices(d.v); mesh.SetNormals(d.n); mesh.SetUVs(0, d.uv); mesh.SetTriangles(d.t, 0);
                mesh.SetTangents(d.tg);
                mesh.RecalculateBounds();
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
