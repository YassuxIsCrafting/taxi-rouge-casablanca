using System.Collections.Generic;
using GTA.City;
using GTA.Traffic;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class RouteMapTests
    {
        static TrafficNetwork _net;
        static TrafficNetwork Net => _net ??= new TrafficNetwork(CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed));

        [Test]
        public void Routes_FollowRoads_AndEndAtTheGoal()
        {
            var rng = new System.Random(5); var pts = new List<Vector2>(); int found = 0;
            for (int i = 0; i < 60; i++)
            {
                Net.RandomPoint(rng, out int la, out int da, out float aa); Net.RandomPoint(rng, out int lb, out int db, out float ab);
                Vector3 from = Net.Point(la, da, aa), to = Net.Point(lb, db, ab);
                float len = new RouteMap(Net, to).Trace(from, pts);
                if (float.IsInfinity(len)) continue;
                found++;
                float sum = 0f;
                for (int k = 1; k < pts.Count; k++)
                {
                    sum += Vector2.Distance(pts[k - 1], pts[k]);
                    for (float t = 0f; t <= 1f; t += 0.1f)
                    {
                        var p = Vector2.Lerp(pts[k - 1], pts[k], t); bool onRoad = false;
                        foreach (var r in Net.layout.roads)
                        {
                            // road ends may stop at the edge of the crossing road: allow the half width of a wide avenue
                            var q = r.Rect.Inset(-1f);
                            if (q.Contains(p.x, p.y)) { onRoad = true; break; }
                        }
                        Assert.That(onRoad, $"route {i} leaves the roads at {p}");
                    }
                }
                Assert.That(sum, Is.EqualTo(len).Within(0.5f), "reported length = drawn length");
                Assert.That(pts[^1], Is.EqualTo(new Vector2(to.x, to.z)));
                Assert.That(len, Is.GreaterThanOrEqualTo(Vector2.Distance(pts[0], pts[^1]) - 0.5f));
            }
            Assert.That(found, Is.GreaterThanOrEqualTo(57), "almost every pair of road points is connected");
        }

        [Test]
        public void Route_GetsShorter_WhileFollowingIt()
        {
            Vector3 from = Net.Point(0, 1, Net.lanes[0].road.a0 + 40f);
            var rng = new System.Random(9); Net.RandomPoint(rng, out int l, out int d, out float a);
            var map = new RouteMap(Net, Net.Point(l, d, a)); var pts = new List<Vector2>();
            float total = map.Trace(from, pts);
            Assert.That(float.IsInfinity(total), Is.False);
            foreach (var p in pts.ToArray())
            {
                float left = map.Trace(new Vector3(p.x, 0f, p.y), null);
                Assert.That(left, Is.LessThanOrEqualTo(total + 0.5f));
                total = left;
            }
            Assert.That(total, Is.LessThan(40f), "arrived");
        }
    }
}
