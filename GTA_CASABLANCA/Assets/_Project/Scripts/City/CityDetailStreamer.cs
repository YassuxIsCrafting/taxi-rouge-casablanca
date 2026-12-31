using System.Collections.Generic;
using System.Threading.Tasks;
using GTA.Core;
using UnityEngine;

namespace GTA.City
{
    /// <summary>
    /// Detailed buildings, loaded by 125 m cells: those around the player and those in front of the camera up to the view
    /// distance option. The rest is not in memory at all; CitySkyline shows its light version there, so nothing is ever missing.
    /// Computed on worker threads, nearest first, one mesh per frame. Created by the first sector that loads.
    /// </summary>
    public sealed class CityDetailStreamer : MonoBehaviour
    {
        const float CellSize = 125f, Near = 130f, Margin = 15f, Grace = 8f;
        const int Workers = 2;

        sealed class Cell
        {
            public CitySector sector;
            public CityConfig cfg;
            public readonly List<Building> buildings = new();
            public readonly List<Wall> walls = new();
            public Bounds bounds;
            public GameObject built;
            public Task<MeshSink> task;
            public IEnumerator<bool> emit;
            public float lastWanted, distance;
            public bool Ready => built != null && emit == null;
        }

        static CityDetailStreamer _instance;
        readonly List<Cell> _cells = new();
        Camera _cam;
        float _next;
        readonly float[] _cull = new float[32];

        public static int Loaded { get { int n = 0; if (_instance != null) foreach (var c in _instance._cells) if (c.Ready) n++; return n; } }
        public static int Total => _instance == null ? 0 : _instance._cells.Count;
        /// <summary>True once every cell the player should see is there.</summary>
        public static bool Settled
        {
            get
            {
                if (_instance == null || _instance._cam == null) return false;
                foreach (var c in _instance._cells) if (!c.Ready && _instance.Wanted(c, 1f)) return false;
                return true;
            }
        }
        public static bool IsLoadedAt(Vector3 p)
        {
            if (_instance != null) foreach (var c in _instance._cells) if (c.Ready && c.bounds.Contains(new Vector3(p.x, c.bounds.center.y, p.z))) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => _instance = null;

        public static void Add(CitySector sector, CityLayout L, CityConfig cfg, RectF rect)
        {
            if (_instance == null) _instance = new GameObject("City Detail").AddComponent<CityDetailStreamer>();
            var grid = new Dictionary<Vector2Int, Cell>();
            Cell At(RectF r, float top)
            {
                var c = r.Center; var key = new Vector2Int((int)((c.x - rect.x0) / CellSize), (int)((c.y - rect.z0) / CellSize));
                var b = new Bounds(new Vector3(c.x, top * 0.5f, c.y), new Vector3(r.W, top, r.D));
                if (!grid.TryGetValue(key, out var cell)) { grid[key] = cell = new Cell { sector = sector, cfg = cfg, bounds = b, lastWanted = float.NegativeInfinity }; _instance._cells.Add(cell); }
                else cell.bounds.Encapsulate(b);
                return cell;
            }
            foreach (var b in L.buildings) if (rect.Contains(b.rect.Center.x, b.rect.Center.y)) At(b.rect, b.baseY + b.Height + 2f).buildings.Add(b);
            foreach (var w in L.walls) if (rect.Contains(w.rect.Center.x, w.rect.Center.y)) At(w.rect, w.height).walls.Add(w);
            _instance._next = 0f;
        }

        public static void Remove(CitySector sector)
        {
            if (_instance == null) return;
            for (int i = _instance._cells.Count - 1; i >= 0; i--)
                if (_instance._cells[i].sector == sector) { Drop(_instance._cells[i]); _instance._cells.RemoveAt(i); }
        }

        /// <summary>Is a cell worth its detail? Close all around (shadows, turning back), further only in front of the camera.</summary>
        public static bool Wants(Vector3 eye, Vector3 forward, float halfFov, Bounds b, float view)
        {
            float dx = Mathf.Max(Mathf.Abs(eye.x - b.center.x) - b.extents.x, 0f), dz = Mathf.Max(Mathf.Abs(eye.z - b.center.z) - b.extents.z, 0f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= Mathf.Min(Near, view)) return true;
            if (d > view) return false;
            var f = new Vector2(forward.x, forward.z);
            if (f.sqrMagnitude < 0.05f) return true;                    // looking straight up or down
            var to = new Vector2(b.center.x - eye.x, b.center.z - eye.z);
            float size = Mathf.Asin(Mathf.Clamp01(new Vector2(b.extents.x, b.extents.z).magnitude / Mathf.Max(to.magnitude, 0.1f))) * Mathf.Rad2Deg;
            return Vector2.Angle(f, to) <= halfFov + Margin + size;
        }

        bool Wanted(Cell c, float slack)
        {
            var t = _cam.transform;
            float half = Mathf.Atan(Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * _cam.aspect) * Mathf.Rad2Deg;
            return Wants(t.position, t.forward, half, c.bounds, GameSettings.ViewMeters * slack);
        }

        // unscaled time: a change made in the pause menu shows at once
        void Update()
        {
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
            Finish();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;

            float view = GameSettings.ViewMeters;
            int prop = LayerMask.NameToLayer(GameLayers.Prop);
            if (!Mathf.Approximately(_cull[prop], view)) { _cull[prop] = view; _cam.layerCullDistances = _cull; _cam.layerCullSpherical = true; }

            int busy = 0; Cell best = null;
            foreach (var c in _cells)
            {
                if (c.task != null) { busy++; continue; }
                if (Wanted(c, c.built != null ? 1.15f : 1f)) c.lastWanted = Time.unscaledTime;
                if (c.built != null)
                {
                    bool far = c.bounds.SqrDistance(_cam.transform.position) > view * view * 1.33f;
                    if (Time.unscaledTime - c.lastWanted > (far ? 0f : Grace)) Drop(c);
                    continue;
                }
                if (c.lastWanted < Time.unscaledTime) continue;
                c.distance = c.bounds.SqrDistance(_cam.transform.position);
                if (best == null || c.distance < best.distance) best = c;
            }
            if (best != null && busy < Workers)
            {
                var c = best;
                c.task = Task.Run(() => CitySectorBuilder.GenerateCell(c.cfg, c.buildings, c.walls));
                _next = 0f;                                              // the other worker may take the following one
            }
        }

        /// <summary>One new mesh per frame at most.</summary>
        void Finish()
        {
            foreach (var c in _cells)
            {
                if (c.task == null || !c.task.IsCompleted) continue;
                if (c.task.IsFaulted) { Debug.LogException(c.task.Exception); c.task = null; c.lastWanted = float.NegativeInfinity; _next = Time.unscaledTime + 1f; return; }
                if (c.emit == null)
                {
                    c.built = new GameObject("Cell"); c.built.transform.SetParent(transform, false);
                    c.emit = c.task.Result.EmitSteps(c.built.transform, "Buildings", LayerMask.NameToLayer(GameLayers.Building), true, false).GetEnumerator();
                }
                if (!c.emit.MoveNext()) { c.emit.Dispose(); c.emit = null; c.task = null; }
                return;
            }
        }

        static void Drop(Cell c)
        {
            c.task = null; c.emit = null;                                 // a running computation simply ends unused
            if (c.built == null) return;
            foreach (var mf in c.built.GetComponentsInChildren<MeshFilter>(true)) Destroy(mf.sharedMesh);
            Destroy(c.built); c.built = null;
        }

        void OnDestroy() { foreach (var c in _cells) Drop(c); _cells.Clear(); if (_instance == this) _instance = null; }
    }
}
