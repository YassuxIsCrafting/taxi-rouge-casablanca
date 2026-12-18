using System.Collections.Generic;
using GTA.City;
using GTA.Traffic;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class TrafficNetworkTests
    {
        static TrafficNetwork _net;
        static TrafficNetwork Net => _net ??= new TrafficNetwork(CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed));

        [Test]
        public void Network_HasLanesAndIntersections()
        {
            Assert.That(Net.lanes.Count, Is.EqualTo(Net.layout.roads.Count));
            Assert.That(Net.nodes.Count, Is.GreaterThan(100));
            foreach (var n in Net.nodes)
            {
                Assert.That(Net.lanes[n.h].road.horizontal && !Net.lanes[n.v].road.horizontal);
                Assert.That(Net.layout.bounds.Contains(n.p.x, n.p.y));
            }
        }

        [Test]
        public void Lanes_StayOnTheRoad_ClearOfMedianAndParking()
        {
            foreach (var l in Net.lanes)
            {
                Assert.That(l.offset, Is.LessThan(l.road.Half - 2.4f), "lane must clear the parked cars at the kerb");
                if (l.road.HasMedian) Assert.That(l.offset, Is.GreaterThan(1.6f + 1.0f), "lane must clear the median");
            }
        }

        [Test]
        public void EveryIntersectionPath_IsOnAsphalt_NeverInsideABuilding()
        {
            var opts = new List<TrafficNetwork.Option>();
            int paths = 0, deadEnds = 0;
            var near = new List<RectF>();
            foreach (var n in Net.nodes)
            {
            near.Clear();
            foreach (var bd in Net.layout.buildings)
                if (Mathf.Abs(bd.rect.Center.x - n.p.x) < 80f && Mathf.Abs(bd.rect.Center.y - n.p.y) < 80f) near.Add(bd.rect);
            foreach (int lane in new[] { n.h, n.v })
            foreach (int dir in new[] { -1, 1 })
            {
                // a car must be able to arrive on this side
                float along = TrafficNetwork.AlongOf(Net.lanes[lane], n) - dir * Net.StopDistance(lane, n);
                var r = Net.lanes[lane].road;
                if (along < r.a0 || along > r.a1) continue;
                Net.Options(n, lane, dir, opts);
                if (opts.Count == 0) { deadEnds++; continue; }
                foreach (var o in opts)
                {
                    Net.Turn(n, lane, dir, o.road, o.dir, out var a, out var c, out var b, out _);
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = i / 10f;
                        Vector3 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
                        foreach (var rect in near)
                            if (rect.Contains(p.x, p.z)) Assert.Fail($"path through node {n.id} enters a building at {p}");
                    }
                    paths++;
                }
            }
            }
            Assert.That(paths, Is.GreaterThan(300));
            Assert.That(deadEnds, Is.LessThan(paths / 10), "few dead ends");
        }
    }
}
