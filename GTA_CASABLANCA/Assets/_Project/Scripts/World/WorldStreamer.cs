using System.Collections;
using System.Collections.Generic;
using GTA.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace GTA.World
{
    /// <summary>
    /// Streams 2 km sector scenes around the <see cref="StreamingTarget"/>: loads sectors closer than
    /// <see cref="loadRadius"/> additively through Addressables and unloads those beyond <see cref="unloadRadius"/>
    /// (hysteresis avoids load/unload ping-pong at borders). Sector scenes already open in the Editor
    /// (multi-scene editing) are adopted instead of loaded twice.
    /// </summary>
    public sealed class WorldStreamer : MonoBehaviour
    {
        [SerializeField] WorldSectorGrid grid;
        [SerializeField, Min(100f), Tooltip("Smallest radius (ground, collisions, traffic); grows with the view distance option.")] float loadRadius = 320f;
        [SerializeField, Min(100f)] float unloadRadius = 620f;
        [SerializeField, Min(0.05f)] float updateInterval = 0.5f;
        [SerializeField, Tooltip("Fallback when no StreamingTarget exists (e.g. the scene camera).")] Transform fallbackTarget;
        [SerializeField] bool logActivity = true;

        enum State { Loading, Loaded, Unloading }

        sealed class Entry
        {
            public SectorInfo Info;
            public State State;
            public bool Addressable;
            public AsyncOperationHandle<SceneInstance> Handle;
        }

        readonly Dictionary<string, Entry> _entries = new();
        readonly HashSet<string> _failed = new();
        bool _busy;

        public WorldSectorGrid Grid => grid;
        public int LoadedCount { get { int n = 0; foreach (var e in _entries.Values) if (e.State == State.Loaded) n++; return n; } }

        public bool IsLoaded(string sectorId) => _entries.TryGetValue(sectorId, out var e) && e.State == State.Loaded;

        void Start()
        {
            if (grid == null) { Debug.LogError("[WorldStreamer] No WorldSectorGrid assigned.", this); enabled = false; return; }
            AdoptOpenSectorScenes();
            StartCoroutine(UpdateLoop());
        }

        void AdoptOpenSectorScenes()
        {
            foreach (var s in grid.sectors)
            {
                if (!s.imported) continue;
                var scene = SceneManager.GetSceneByName(s.SceneName);
                if (scene.IsValid() && scene.isLoaded)
                    _entries[s.Id] = new Entry { Info = s, State = State.Loaded, Addressable = false };
            }
        }

        Vector3? TargetPosition()
        {
            if (StreamingTarget.Active != null) return StreamingTarget.Active.transform.position;
            if (fallbackTarget != null) return fallbackTarget.position;
            if (Camera.main != null) return Camera.main.transform.position;
            return null;
        }

        IEnumerator UpdateLoop()
        {
            var wait = new WaitForSeconds(updateInterval);
            while (true)
            {
                if (!_busy && TargetPosition() is Vector3 pos) yield return Step(pos);
                yield return wait;
            }
        }

        /// <summary>One streaming decision: nearest missing sector first, then farthest sector to drop.</summary>
        IEnumerator Step(Vector3 pos)
        {
            float further = Mathf.Max(0f, GameSettings.ViewMeters - loadRadius);
            SectorInfo toLoad = null; float best = float.MaxValue;
            foreach (var s in grid.sectors)
            {
                if (!s.imported || string.IsNullOrEmpty(s.sceneAddress) || _entries.ContainsKey(s.Id) || _failed.Contains(s.Id)) continue;
                float d = s.DistanceTo(pos);
                if (d <= loadRadius + further && d < best) { best = d; toLoad = s; }
            }
            if (toLoad != null) { yield return Load(toLoad); yield break; }

            Entry toUnload = null; float worst = unloadRadius + further;
            foreach (var e in _entries.Values)
            {
                if (e.State != State.Loaded) continue;
                float d = e.Info.DistanceTo(pos);
                if (d > worst) { worst = d; toUnload = e; }
            }
            if (toUnload != null) yield return Unload(toUnload);
        }

        IEnumerator Load(SectorInfo s)
        {
            _busy = true;
            var entry = new Entry { Info = s, State = State.Loading, Addressable = true };
            _entries[s.Id] = entry;
            if (logActivity) Debug.Log($"[WorldStreamer] Loading sector {s.Id}");
            entry.Handle = Addressables.LoadSceneAsync(s.sceneAddress, LoadSceneMode.Additive, true, 50);
            yield return entry.Handle;
            if (entry.Handle.Status == AsyncOperationStatus.Succeeded)
            {
                entry.State = State.Loaded;
                EventBus.Publish(new SectorLoadedEvent(s.Id));
            }
            else
            {
                Debug.LogError($"[WorldStreamer] Failed to load sector {s.Id} ({s.sceneAddress}). Sector disabled for this session.");
                _failed.Add(s.Id); // never mutate the grid asset at runtime (it would persist in the Editor)
                _entries.Remove(s.Id);
            }
            _busy = false;
        }

        IEnumerator Unload(Entry e)
        {
            _busy = true;
            e.State = State.Unloading;
            if (logActivity) Debug.Log($"[WorldStreamer] Unloading sector {e.Info.Id}");
            if (e.Addressable)
            {
                var op = Addressables.UnloadSceneAsync(e.Handle);
                yield return op;
            }
            else
            {
                var op = SceneManager.UnloadSceneAsync(e.Info.SceneName);
                if (op != null) yield return op;
            }
            _entries.Remove(e.Info.Id);
            EventBus.Publish(new SectorUnloadedEvent(e.Info.Id));
            _busy = false;
        }

        void OnDrawGizmosSelected()
        {
            if (grid == null) return;
            foreach (var s in grid.sectors)
            {
                Gizmos.color = s.imported ? (IsLoaded(s.Id) ? Color.green : Color.yellow) : new Color(1, 1, 1, 0.15f);
                var c = s.Center; var size = s.boundsMax - s.boundsMin;
                Gizmos.DrawWireCube(new Vector3(c.x, 0, c.y), new Vector3(size.x, 1, size.y));
            }
        }
    }
}
