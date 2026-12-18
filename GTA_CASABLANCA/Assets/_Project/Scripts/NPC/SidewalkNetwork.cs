using System.Collections.Generic;
using GTA.City;
using UnityEngine;

namespace GTA.NPC
{
    /// <summary>
    /// Where pedestrians walk: around every block, on the middle of its sidewalk (a rectangular loop, clear of the
    /// lamps and trees at the kerb and of the facades), and across the street at block corners, straight over to the
    /// facing block (near the zebra crossings). Pure data built from CityLayout, once per seed.
    /// </summary>
    public sealed class SidewalkNetwork
    {
        public sealed class Loop
        {
            public Block block; public RectF r; public float perimeter;
            public Vector2 Corner(int i) => i switch { 0 => new(r.x0, r.z0), 1 => new(r.x1, r.z0), 2 => new(r.x1, r.z1), _ => new(r.x0, r.z1) };
        }

        public readonly List<Loop> loops = new();
        public readonly float totalPerimeter;
        public readonly CityLayout layout;

        static readonly Dictionary<int, SidewalkNetwork> Cache = new();
        public static SidewalkNetwork For(CityLayout l) { if (!Cache.TryGetValue(l.seed, out var n)) Cache[l.seed] = n = new SidewalkNetwork(l); return n; }

        public SidewalkNetwork(CityLayout layout)
        {
            this.layout = layout;
            foreach (var b in layout.blocks)
            {
                float inset = b.zone == Zone.Place || b.zone == Zone.Park ? 3f : b.sidewalk * 0.5f;
                var r = b.rect.Inset(inset);
                if (!r.Valid || r.W < 8f || r.D < 8f) continue;
                var loop = new Loop { block = b, r = r, perimeter = 2f * (r.W + r.D) };
                loops.Add(loop); totalPerimeter += loop.perimeter;
            }
        }

        /// <summary>Point at distance s (wraps) along a loop, counter-clockwise from corner 0; also the walking direction.</summary>
        public static Vector2 PointOn(Loop l, float s, int dir, out Vector2 heading)
        {
            float p = Mathf.Repeat(s, l.perimeter);
            float w = l.r.W, d = l.r.D;
            Vector2 pos, fwd;
            if (p < w) { pos = new Vector2(l.r.x0 + p, l.r.z0); fwd = Vector2.right; }
            else if ((p -= w) < d) { pos = new Vector2(l.r.x1, l.r.z0 + p); fwd = Vector2.up; }
            else if ((p -= d) < w) { pos = new Vector2(l.r.x1 - p, l.r.z1); fwd = Vector2.left; }
            else { p -= w; pos = new Vector2(l.r.x0, l.r.z1 - p); fwd = Vector2.down; }
            heading = fwd * dir;
            return pos;
        }

        /// <summary>Distance along the loop of a corner (0..3).</summary>
        public static float CornerS(Loop l, int i) => i switch { 0 => 0f, 1 => l.r.W, 2 => l.r.W + l.r.D, _ => 2f * l.r.W + l.r.D };

        /// <summary>
        /// At a corner, the facing block straight ahead across the street (heading = the direction the pedestrian
        /// was walking). Returns the landing point on that block's loop, or false when there is no block there.
        /// </summary>
        public bool CrossingFrom(Vector2 corner, Vector2 heading, out Loop target, out Vector2 landing)
        {
            target = null; landing = default;
            for (float k = 6f; k <= 45f; k += 1f)
            {
                var q = corner + heading * k;
                foreach (var l in loops)
                {
                    if (!l.block.rect.Contains(q.x, q.y)) continue;
                    // land on the near edge of that loop, on the same line
                    landing = new Vector2(Mathf.Clamp(q.x, l.r.x0, l.r.x1), Mathf.Clamp(q.y, l.r.z0, l.r.z1));
                    if (Mathf.Abs(heading.x) > 0.5f) landing.x = heading.x > 0 ? l.r.x0 : l.r.x1;
                    else landing.y = heading.y > 0 ? l.r.z0 : l.r.z1;
                    target = l;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Distance along the loop of a point on its edge.</summary>
        public static float SOf(Loop l, Vector2 p)
        {
            float w = l.r.W, d = l.r.D;
            if (Mathf.Abs(p.y - l.r.z0) < 0.01f) return p.x - l.r.x0;
            if (Mathf.Abs(p.x - l.r.x1) < 0.01f) return w + (p.y - l.r.z0);
            if (Mathf.Abs(p.y - l.r.z1) < 0.01f) return w + d + (l.r.x1 - p.x);
            return 2f * w + d + (l.r.z1 - p.y);
        }

        public Loop RandomLoop(System.Random rng, out float s)
        {
            double t = rng.NextDouble() * totalPerimeter;
            foreach (var l in loops)
            {
                if (t <= l.perimeter) { s = (float)t; return l; }
                t -= l.perimeter;
            }
            s = 0f; return loops[0];
        }
    }
}
