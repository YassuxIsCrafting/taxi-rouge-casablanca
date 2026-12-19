using System.Collections.Generic;
using GTA.City;
using UnityEngine;

namespace GTA.Traffic
{
    /// <summary>
    /// GPS to one destination: shortest road distance from every intersection to the goal (Dijkstra, run once when the
    /// goal is set), so the route from wherever the car is now can be traced again cheaply as it moves.
    /// </summary>
    public sealed class RouteMap
    {
        readonly TrafficNetwork _net;
        readonly float[] _dist;
        readonly int[] _next;                 // next node towards the goal, -1 = the goal is on this node's road
        readonly int _goalLane;
        readonly float _goalAlong;
        public readonly Vector2 goal;

        public RouteMap(TrafficNetwork net, Vector3 destination)
        {
            _net = net; goal = new Vector2(destination.x, destination.z);
            _dist = new float[net.nodes.Count]; _next = new int[net.nodes.Count];
            for (int i = 0; i < _dist.Length; i++) { _dist[i] = float.PositiveInfinity; _next[i] = -1; }

            float best = float.MaxValue;
            for (int i = 0; i < net.lanes.Count; i++)
            {
                float d = Gap(net.lanes[i].road, goal, out float along, out float lateral) * 100f + lateral;
                if (d < best) { best = d; _goalLane = i; _goalAlong = along; }
            }

            var queue = new SortedSet<(float d, int id)>();
            var lane = net.lanes[_goalLane];
            Around(lane, _goalAlong, out int before, out int after);
            foreach (int n in new[] { before, after })
            {
                if (n < 0) continue;
                _dist[n] = Mathf.Abs(TrafficNetwork.AlongOf(lane, net.nodes[n]) - _goalAlong);
                queue.Add((_dist[n], n));
            }
            while (queue.Count > 0)
            {
                var top = queue.Min; queue.Remove(top);
                var node = net.nodes[top.id];
                foreach (int l in new[] { node.h, node.v })
                {
                    var road = net.lanes[l];
                    int k = road.nodes.IndexOf(top.id);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        if (k + s < 0 || k + s >= road.nodes.Count) continue;
                        int m = road.nodes[k + s];
                        float d = top.d + Mathf.Abs(TrafficNetwork.AlongOf(road, net.nodes[m]) - TrafficNetwork.AlongOf(road, node));
                        if (d >= _dist[m] - 0.001f) continue;
                        queue.Remove((_dist[m], m));
                        _dist[m] = d; _next[m] = top.id; queue.Add((d, m));
                    }
                }
            }
        }

        /// <summary>Fills "points" (x, z) from the given position to the goal along the roads; returns its length, or infinity.</summary>
        public float Trace(Vector3 from, List<Vector2> points)
        {
            points?.Clear();
            var p = new Vector2(from.x, from.z);
            float minGap = float.MaxValue;
            foreach (var l in _net.lanes) minGap = Mathf.Min(minGap, Gap(l.road, p, out _, out _));

            float tail = Vector2.Distance(Centre(_goalLane, _goalAlong), goal);
            float best = float.PositiveInfinity; int first = -1, startLane = -1; float startAlong = 0f;
            for (int i = 0; i < _net.lanes.Count; i++)
            {
                var l = _net.lanes[i];
                if (Gap(l.road, p, out float along, out float lateral) > minGap + 0.01f) continue;
                if (i == _goalLane) Consider(Vector2.Distance(p, goal), -1);      // same street: straight there
                Around(l, along, out int before, out int after);
                foreach (int n in new[] { before, after })
                    if (n >= 0) Consider(lateral + Mathf.Abs(TrafficNetwork.AlongOf(l, _net.nodes[n]) - along) + _dist[n] + tail, n);

                void Consider(float d, int node) { if (d < best) { best = d; first = node; startLane = i; startAlong = along; } }
            }
            if (float.IsInfinity(best)) return best;
            if (points == null) return best;
            points.Add(p);
            if (first < 0) { points.Add(goal); return best; }
            points.Add(Centre(startLane, startAlong));
            for (int n = first; n >= 0; n = _next[n]) points.Add(_net.nodes[n].p);
            points.Add(Centre(_goalLane, _goalAlong));
            points.Add(goal);
            return best;
        }

        Vector2 Centre(int lane, float along) { var v = _net.lanes[lane].road.At(along, 0f, 0f); return new Vector2(v.x, v.z); }

        /// <summary>Distance from p to the road's surface (0 on it), with its position along and off the centre line.</summary>
        static float Gap(Road r, Vector2 p, out float along, out float lateral)
        {
            float a = r.horizontal ? p.x : p.y;
            along = Mathf.Clamp(a, r.a0, r.a1);
            lateral = Mathf.Abs((r.horizontal ? p.y : p.x) - r.c);
            return new Vector2(Mathf.Max(0f, lateral - r.Half), a - along).magnitude;
        }

        void Around(TrafficNetwork.Lane l, float along, out int before, out int after)
        {
            before = after = -1;
            foreach (int id in l.nodes)
                if (TrafficNetwork.AlongOf(l, _net.nodes[id]) <= along) before = id; else { after = id; break; }
        }
    }
}
