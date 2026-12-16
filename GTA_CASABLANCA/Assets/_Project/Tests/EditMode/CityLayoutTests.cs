using System.Collections.Generic;
using GTA.City;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class CityLayoutTests
    {
        static CityLayout _layout;
        static CityLayout Layout => _layout ??= CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed);

        [Test]
        public void SameSeed_GivesSameCity()
        {
            var a = CityLayoutGenerator.Generate(123);
            var b = CityLayoutGenerator.Generate(123);
            Assert.That(b.buildings.Count, Is.EqualTo(a.buildings.Count));
            Assert.That(b.props.Count, Is.EqualTo(a.props.Count));
            for (int i = 0; i < a.buildings.Count; i += 97)
            {
                Assert.That(b.buildings[i].rect.x0, Is.EqualTo(a.buildings[i].rect.x0));
                Assert.That(b.buildings[i].floors, Is.EqualTo(a.buildings[i].floors));
            }
        }

        [Test]
        public void City_HasEveryDistrict()
        {
            var zones = new HashSet<Zone>();
            foreach (var b in Layout.blocks) zones.Add(b.zone);
            foreach (var z in new[] { Zone.Centre, Zone.Business, Zone.Villas, Zone.Maarif, Zone.Populaire, Zone.Industrial, Zone.Place, Zone.Park })
                Assert.That(zones, Does.Contain(z), z.ToString());
            Assert.That(Layout.buildings.Count, Is.InRange(1500, 20000));
            Assert.That(Layout.buildings.Exists(b => b.kind == BuildingKind.MedinaHouse), "medina");
            Assert.That(Layout.props.Exists(p => p.kind == PropKind.Mosque), "mosque");
        }

        [Test]
        public void RoadSurfaces_DoNotOverlap()
        {
            var rects = new List<RectF>();
            foreach (var r in Layout.roads) foreach (var p in r.Pieces()) rects.Add(r.PieceRect(p));
            for (int i = 0; i < rects.Count; i++)
            for (int j = i + 1; j < rects.Count; j++)
                Assert.That(rects[i].Overlaps(rects[j], 0.05f), Is.False, $"{rects[i]} overlaps {rects[j]}");
        }

        [Test]
        public void Buildings_StayOffRoads_AndDoNotOverlap()
        {
            var roads = new List<RectF>();
            foreach (var r in Layout.roads) roads.Add(r.Rect);
            foreach (var b in Layout.buildings)
            foreach (var rr in roads)
                Assert.That(b.rect.Overlaps(rr, 0.05f), Is.False, $"building {b.rect} on road {rr}");
            // spatial hash for pairwise overlap
            var cells = new Dictionary<(int, int), List<RectF>>();
            foreach (var b in Layout.buildings)
            {
                var key = ((int)Mathf.Floor(b.rect.Center.x / 100), (int)Mathf.Floor(b.rect.Center.y / 100));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<RectF>();
                list.Add(b.rect);
            }
            foreach (var list in cells.Values)
                for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                    Assert.That(list[i].Overlaps(list[j], 0.05f), Is.False, $"{list[i]} overlaps {list[j]}");
        }

        [Test]
        public void Spawn_IsOnLand_InsideTheCity()
        {
            Assert.That(Layout.bounds.Contains(Layout.spawn.x, Layout.spawn.z));
            Assert.That(Layout.IsLand(Layout.spawn.x, Layout.spawn.z));
            foreach (var b in Layout.buildings) Assert.That(b.rect.Contains(Layout.spawn.x, Layout.spawn.z), Is.False, "spawn inside a building");
        }

        [Test]
        public void Medina_GatesAreOpen()
        {
            var m = Layout.medina;
            var gates = new[] { new Vector2(m.Center.x, m.z0 + 1), new Vector2(m.Center.x, m.z1 - 1), new Vector2(m.x0 + 1, m.Center.y), new Vector2(m.x1 - 1, m.Center.y) };
            foreach (var g in gates)
            {
                foreach (var w in Layout.walls) Assert.That(w.rect.Contains(g.x, g.y), Is.False, $"gate {g} blocked by wall");
                foreach (var b in Layout.buildings) Assert.That(b.rect.Contains(g.x, g.y), Is.False, $"gate {g} blocked by house");
            }
        }
    }
}
