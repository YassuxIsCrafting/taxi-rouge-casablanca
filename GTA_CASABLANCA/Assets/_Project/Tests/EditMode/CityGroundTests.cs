using GTA.City;
using NUnit.Framework;

namespace GTA.Tests.EditMode
{
    /// <summary>What the tyres and the fallen leaves find under them.</summary>
    public class CityGroundTests
    {
        static readonly CityLayout L = CityLayoutGenerator.Generate(7);

        [Test]
        public void Blocks_HaveTheirSidewalk_ThenTheirOwnGround()
        {
            int seen = 0;
            foreach (var b in L.blocks)
            {
                if (b.rect.W < b.sidewalk * 3 || b.rect.D < b.sidewalk * 3) continue;
                float x = b.rect.Center.x, z = b.rect.Center.y; bool patch = false;
                foreach (var g in L.grounds) patch |= g.rect.Overlaps(b.rect);
                if (patch) continue;
                Assert.That(CityGround.At(L, x, z, out float y), Is.EqualTo(b.inner)); Assert.That(y, Is.EqualTo(CityGround.SlabY));
                Assert.That(CityGround.At(L, b.rect.x0 + 0.5f, z, out _), Is.EqualTo(GroundKind.Sidewalk)); seen++;
            }
            Assert.That(seen, Is.GreaterThan(50));
        }

        [Test]
        public void Roads_AreRoadway_AndMediansAreGrass()
        {
            int roads = 0, medians = 0;
            foreach (var r in L.roads)
                for (float a = r.a0 + 20f; a < r.a1 - 20f; a += 37f)
                {
                    var side = r.At(a, r.Half * 0.5f, 0f); bool owned = false, open = true;
                    foreach (var g in L.grounds) owned |= g.rect.Contains(side.x, side.z);
                    foreach (var b in L.blocks) owned |= b.rect.Contains(side.x, side.z);
                    foreach (var o in L.roads) if (o != r && o.Rect.Contains(side.x, side.z)) owned = true;
                    if (owned) continue;
                    Assert.That(CityGround.At(L, side.x, side.z, out float y), Is.Null); Assert.That(y, Is.EqualTo(0f)); roads++;
                    if (!r.HasMedian) continue;
                    foreach (var c in r.crossings) if (UnityEngine.Mathf.Abs(a - c.x) < c.y + 5f) open = false;
                    var mid = r.At(a, 0f, 0f);
                    foreach (var g in L.grounds) if (g.rect.Contains(mid.x, mid.z)) open = false;
                    if (open) { Assert.That(CityGround.At(L, mid.x, mid.z, out _), Is.EqualTo(GroundKind.Grass)); medians++; }
                }
            Assert.That(roads, Is.GreaterThan(100)); Assert.That(medians, Is.GreaterThan(10));
        }
    }
}
