using System.Collections.Generic;
using GTA.City;
using UnityEngine;

namespace GTA.Traffic
{
    /// <summary>
    /// Lane graph of the fictional city, derived from CityLayout (pure data, deterministic, built once per seed).
    /// Every road carries one lane per direction, driving on the right (as in Morocco), offset from the centre so that
    /// it clears the median and the cars parked along the kerb. Intersections are nodes where a horizontal and a
    /// vertical road meet; at a node a car goes straight or turns left/right onto any branch that continues.
    /// </summary>
    public sealed class TrafficNetwork
    {
        public sealed class Node
        {
            public int id, h, v;          // the horizontal and the vertical road
            public Vector2 p;             // centre (x, z)
        }

        public sealed class Lane
        {
            public Road road; public int index;
            public float offset, speed;   // distance from the centre line, cruising speed (m/s)
            public readonly List<int> nodes = new();   // sorted along the road
        }

        public readonly struct Option
        {
            public readonly int road, dir; public readonly bool straight;
            public Option(int road, int dir, bool straight) { this.road = road; this.dir = dir; this.straight = straight; }
        }

        public const float RoadY = 0.02f;
        public readonly CityLayout layout;
        public readonly List<Lane> lanes = new();
        public readonly List<Node> nodes = new();
        public readonly float totalLength;

        static readonly Dictionary<int, TrafficNetwork> Cache = new();
        public static TrafficNetwork For(CityLayout layout)
        {
            if (!Cache.TryGetValue(layout.seed, out var n)) Cache[layout.seed] = n = new TrafficNetwork(layout);
            return n;
        }

        public TrafficNetwork(CityLayout layout)
        {
            this.layout = layout;
            for (int i = 0; i < layout.roads.Count; i++)
            {
                var r = layout.roads[i];
                float off = r.HasMedian ? 1.6f + (r.Half - 1.6f) * 0.42f : r.Half * 0.42f;
                float speed = r.kind == RoadKind.Highway ? 22f : r.kind == RoadKind.Street ? 11f : 14f;
                lanes.Add(new Lane { road = r, index = i, offset = off, speed = speed });
                totalLength += r.a1 - r.a0;
            }
            for (int i = 0; i < lanes.Count; i++)
            {
                var h = lanes[i].road; if (!h.horizontal) continue;
                for (int j = 0; j < lanes.Count; j++)
                {
                    var v = lanes[j].road; if (v.horizontal) continue;
                    if (v.c < h.a0 - v.Half - 0.5f || v.c > h.a1 + v.Half + 0.5f) continue;
                    if (h.c < v.a0 - h.Half - 0.5f || h.c > v.a1 + h.Half + 0.5f) continue;
                    var n = new Node { id = nodes.Count, h = i, v = j, p = new Vector2(v.c, h.c) };
                    nodes.Add(n);
                    lanes[i].nodes.Add(n.id); lanes[j].nodes.Add(n.id);
                }
            }
            foreach (var l in lanes) l.nodes.Sort((a, b) => AlongOf(l, nodes[a]).CompareTo(AlongOf(l, nodes[b])));
        }

        public static float AlongOf(Lane l, Node n) => l.road.horizontal ? n.p.x : n.p.y;
        public float Across(int lane, int dir) => (lanes[lane].road.horizontal ? -dir : dir) * lanes[lane].offset;
        public Vector3 Point(int lane, int dir, float along) => lanes[lane].road.At(along, Across(lane, dir), RoadY);
        public static Vector3 Heading(Road r, int dir) => r.horizontal ? new Vector3(dir, 0, 0) : new Vector3(0, 0, dir);
        public float End(int lane, int dir) => dir > 0 ? lanes[lane].road.a1 : lanes[lane].road.a0;

        /// <summary>Distance before the node centre where cars stop (half the crossing road + a margin).</summary>
        public float StopDistance(int lane, Node n) => lanes[n.h == lane ? n.v : n.h].road.Half + 1.5f;

        /// <summary>Next node strictly ahead of "along" on that lane, or null.</summary>
        public Node NextNode(int lane, int dir, float along, float margin = 0.5f)
        {
            var l = lanes[lane];
            Node best = null; float bestD = float.MaxValue;
            foreach (int id in l.nodes)
            {
                float d = (AlongOf(l, nodes[id]) - along) * dir;
                if (d > margin && d < bestD) { bestD = d; best = nodes[id]; }
            }
            return best;
        }

        /// <summary>Branches leaving a node for a car arriving on (lane, dir); no U-turns, only roads that go on far enough.</summary>
        public void Options(Node n, int lane, int dir, List<Option> result)
        {
            result.Clear();
            int other = n.h == lane ? n.v : n.h;
            float nodeAlong = AlongOf(lanes[lane], n);
            if ((End(lane, dir) - nodeAlong) * dir > lanes[other].road.Half + 20f) result.Add(new Option(lane, dir, true));
            float otherAlong = AlongOf(lanes[other], n);
            foreach (int e in new[] { -1, 1 })
                if ((End(other, e) - otherAlong) * e > lanes[lane].road.Half + 20f) result.Add(new Option(other, e, false));
        }

        /// <summary>
        /// The path through a node: from the stop line of (lane, dir) to just past the node on (toLane, toDir).
        /// Quadratic Bezier (a, c, b); for a turn c is where the two lane lines cross.
        /// </summary>
        public void Turn(Node n, int lane, int dir, int toLane, int toDir, out Vector3 a, out Vector3 c, out Vector3 b, out float exitAlong)
        {
            float inAlong = AlongOf(lanes[lane], n) - dir * StopDistance(lane, n);
            exitAlong = AlongOf(lanes[toLane], n) + toDir * (toLane == lane ? StopDistance(lane, n) : lanes[lane].road.Half + 1.5f);
            a = Point(lane, dir, inAlong);
            b = Point(toLane, toDir, exitAlong);
            if (toLane == lane) c = (a + b) * 0.5f;
            else c = lanes[lane].road.horizontal ? new Vector3(b.x, RoadY, a.z) : new Vector3(a.x, RoadY, b.z);
        }

        /// <summary>A random point on a lane, weighted by road length (spawning).</summary>
        public void RandomPoint(System.Random rng, out int lane, out int dir, out float along)
        {
            double t = rng.NextDouble() * totalLength;
            lane = 0;
            for (int i = 0; i < lanes.Count; i++)
            {
                float len = lanes[i].road.a1 - lanes[i].road.a0;
                if (t <= len) { lane = i; break; }
                t -= len;
            }
            var r = lanes[lane].road;
            dir = rng.NextDouble() < 0.5 ? 1 : -1;
            along = Mathf.Lerp(r.a0 + 25f, r.a1 - 25f, (float)rng.NextDouble());
        }
    }
}
