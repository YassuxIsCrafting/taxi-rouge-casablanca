using System.Collections.Generic;
using UnityEngine;

namespace GTA.City
{
    /// <summary>Caches the generated layout per seed so every sector and the skyline share one instance.</summary>
    public static class CityRuntime
    {
        static readonly Dictionary<int, CityLayout> Cache = new();

        public static CityLayout GetLayout(int seed)
        {
            if (!Cache.TryGetValue(seed, out var layout))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                layout = CityLayoutGenerator.Generate(seed);
                Cache[seed] = layout;
                Debug.Log($"[City] Layout seed {seed}: {layout.roads.Count} roads, {layout.blocks.Count} blocks, {layout.buildings.Count} buildings, {layout.props.Count} props in {sw.ElapsedMilliseconds} ms");
            }
            return layout;
        }

        public static RectF SectorRect(CityLayout layout, float sectorSize, int col, int row) =>
            new(layout.bounds.x0 + col * sectorSize, layout.bounds.z0 + row * sectorSize,
                layout.bounds.x0 + (col + 1) * sectorSize, layout.bounds.z0 + (row + 1) * sectorSize);

        public static void Clear() { Cache.Clear(); TakenSpots.Clear(); }

        /// <summary>Parked-car spots whose car the player took: a sector streamed in again does not respawn them.</summary>
        static readonly HashSet<Vector3Int> TakenSpots = new();
        static Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 10f), 0, Mathf.RoundToInt(p.z * 10f));
        public static bool IsSpotTaken(Vector3 p) => TakenSpots.Contains(Key(p));
        public static void TakeSpot(Vector3 p) => TakenSpots.Add(Key(p));
    }
}
