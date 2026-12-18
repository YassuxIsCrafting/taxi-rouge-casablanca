using System.Collections.Generic;
using GTA.City;
using GTA.NPC;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class SidewalkNetworkTests
    {
        static SidewalkNetwork _net;
        static SidewalkNetwork Net => _net ??= new SidewalkNetwork(CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed));

        static List<RectF> Near(IEnumerable<RectF> all, RectF area)
        {
            var big = new RectF(area.x0 - 10, area.z0 - 10, area.x1 + 10, area.z1 + 10);
            var l = new List<RectF>(); foreach (var r in all) if (r.Overlaps(big)) l.Add(r);
            return l;
        }

        [Test]
        public void Loops_StayOnSidewalks_NeverInBuildingsOrRoads()
        {
            Assert.That(Net.loops.Count, Is.GreaterThan(400));
            var buildings = new List<RectF>(); foreach (var b in Net.layout.buildings) buildings.Add(b.rect);
            var roads = new List<RectF>(); foreach (var r in Net.layout.roads) roads.Add(r.Rect);
            foreach (var l in Net.loops)
            {
                var nb = Near(buildings, l.r); var nr = Near(roads, l.r);
                for (float s = 0; s < l.perimeter; s += 2f)
                {
                    var p = SidewalkNetwork.PointOn(l, s, 1, out _);
                    foreach (var r in nb) if (r.Contains(p.x, p.y)) Assert.Fail($"loop point {p} inside a building");
                    foreach (var r in nr) if (r.Contains(p.x, p.y)) Assert.Fail($"loop point {p} on a road");
                }
            }
        }

        [Test]
        public void Crossings_LeadToAnotherBlock_AcrossOnlyAsphalt()
        {
            var buildings = new List<RectF>(); foreach (var b in Net.layout.buildings) buildings.Add(b.rect);
            int crossings = 0;
            foreach (var l in Net.loops)
            for (int c = 0; c < 4; c++)
            foreach (var h in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                var corner = l.Corner(c);
                // only headings that leave the block from that corner
                var probe = corner + h * 3f;
                if (l.block.rect.Contains(probe.x, probe.y)) continue;
                if (!Net.CrossingFrom(corner, h, out var target, out var landing)) continue;
                Assert.That(target, Is.Not.SameAs(l));
                Assert.That(Vector2.Distance(corner, landing), Is.LessThan(50f));
                for (float t = 0; t <= 1f; t += 0.1f)
                {
                    var p = Vector2.Lerp(corner, landing, t);
                    foreach (var r in buildings) if (r.Contains(p.x, p.y)) Assert.Fail($"crossing through a building at {p}");
                }
                crossings++;
            }
            Assert.That(crossings, Is.GreaterThan(500));
        }
    }
}
