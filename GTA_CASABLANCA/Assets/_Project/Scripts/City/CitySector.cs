using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

namespace GTA.City
{
    /// <summary>
    /// Placed in each thin sector scene (City_Xc_Yr). Builds the sector's geometry, colliders and props from the shared
    /// deterministic layout. In Play Mode the geometry is computed on a worker thread and the Unity objects are created
    /// over a few frames (no streaming hitch); in the Editor it builds synchronously for previewing, without saving
    /// anything into the scene. Everything is destroyed when the sector is disabled/unloaded.
    /// </summary>
    [ExecuteAlways]
    public sealed class CitySector : MonoBehaviour
    {
        public CityConfig config;
        public int col, row;
        [SerializeField, HideInInspector] string lastStats;
        GameObject _built;
        bool _building;

        /// <summary>Set by editor tooling while authoring sector scenes, so they are not built for nothing.</summary>
        public static bool SuppressBuild;

        public bool IsBuilt => _built != null && !_building;
        public string LastStats => lastStats;

        void OnEnable()
        {
            if (Application.isPlaying) StartCoroutine(BuildAsync());
            else Build();
        }

        void OnDisable()
        {
            StopAllCoroutines();
            CityDetailStreamer.Remove(this);
            _building = false;
            Clear();
        }

        GameObject NewRoot(bool preview)
        {
            var go = new GameObject("_Generated");
            go.transform.SetParent(transform, false);
            if (preview) go.hideFlags = HideFlags.DontSave;
            return go;
        }

        public void Build()
        {
            if (_built != null || config == null || SuppressBuild) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var layout = CityRuntime.GetLayout(config.seed);
            var rect = CityRuntime.SectorRect(layout, config.sectorSize, col, row);
            bool preview = !Application.isPlaying;
            _built = NewRoot(preview);
            var stats = CitySectorBuilder.Build(layout, config, rect, _built.transform, preview);
            lastStats = $"{stats.buildings} buildings, {stats.blocks} blocks, {stats.roads} roads, {stats.props} props, {stats.vertices} vertices, {sw.ElapsedMilliseconds} ms (sync)";
        }

        IEnumerator BuildAsync()
        {
            if (_built != null || config == null || SuppressBuild) yield break;
            _building = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var layout = CityRuntime.GetLayout(config.seed);
            var rect = CityRuntime.SectorRect(layout, config.sectorSize, col, row);
            var cfg = config;
            var task = Task.Run(() => CitySectorBuilder.Generate(layout, cfg, rect, false));
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) { Debug.LogException(task.Exception); _building = false; yield break; }
            long worker = sw.ElapsedMilliseconds;
            var data = task.Result;
            _built = NewRoot(false);
            long maxFrame = 0; var frame = System.Diagnostics.Stopwatch.StartNew();
            CitySectorBuilder.ApplyColliders(data, _built.transform, false);   // ground first: the player may be waiting on it
            maxFrame = System.Math.Max(maxFrame, frame.ElapsedMilliseconds); yield return null; frame.Restart();
            foreach (var _ in CitySectorBuilder.ApplyGeometrySteps(data, _built.transform, false))
            { maxFrame = System.Math.Max(maxFrame, frame.ElapsedMilliseconds); yield return null; frame.Restart(); }
            foreach (var _ in CitySectorBuilder.ApplyPropsSteps(data, cfg, _built.transform, false, 120))
            { maxFrame = System.Math.Max(maxFrame, frame.ElapsedMilliseconds); yield return null; frame.Restart(); }
            maxFrame = System.Math.Max(maxFrame, frame.ElapsedMilliseconds);
            _building = false;
            CityDetailStreamer.Add(this, layout, cfg, rect);                    // the buildings: only where the player looks
            var st = data.stats;
            lastStats = $"{st.buildings} buildings, {st.blocks} blocks, {st.roads} roads, {st.props} props, {st.vertices} vertices, worker {worker} ms, worst main-thread step {maxFrame} ms";
        }

        public void Rebuild() { CityDetailStreamer.Remove(this); Clear(); if (Application.isPlaying) StartCoroutine(BuildAsync()); else Build(); }

        void Clear()
        {
            if (_built == null) return;
            foreach (var mf in _built.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m != null && (m.name.StartsWith("Ground_") || m.name.StartsWith("Buildings_"))) DestroyNow(m);
            }
            DestroyNow(_built);
            _built = null;
        }

        static void DestroyNow(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
