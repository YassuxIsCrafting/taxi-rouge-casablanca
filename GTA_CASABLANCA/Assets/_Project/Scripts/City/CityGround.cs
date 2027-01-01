using UnityEngine;

namespace GTA.City
{
    /// <summary>What lies under a point of the city, and how high: same order as CitySectorBuilder (no raycast).</summary>
    public static class CityGround
    {
        public const float SlabY = 0.15f;

        /// <summary>Null on the roadway.</summary>
        public static GroundKind? At(CityLayout L, float x, float z, out float y)
        {
            for (int i = L.grounds.Count - 1; i >= 0; i--)
            {
                var g = L.grounds[i];
                if (g.rect.Contains(x, z)) { y = g.y; return g.kind; }
            }
            foreach (var b in L.blocks)
            {
                if (!b.rect.Contains(x, z)) continue;
                y = SlabY;
                return b.rect.Inset(b.sidewalk).Contains(x, z) ? b.inner : GroundKind.Sidewalk;
            }
            y = 0f;
            foreach (var r in L.roads)
            {
                if (!r.Rect.Contains(x, z)) continue;
                float along = r.horizontal ? x : z, across = Mathf.Abs((r.horizontal ? z : x) - r.c);
                if (!r.HasMedian || across > 1.6f) return null;
                foreach (var c in r.crossings) if (Mathf.Abs(along - c.x) < c.y + 4f) return null;
                y = 0.22f; return GroundKind.Grass;
            }
            return z < L.coastZ ? GroundKind.Concrete : GroundKind.Sand;
        }
    }
}
