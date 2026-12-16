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

        public static void Clear() => Cache.Clear();
    }
}
