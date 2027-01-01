using GTA.City;
using GTA.Missions;
using NUnit.Framework;

namespace GTA.Tests
{
    public class TaxiJobTests
    {
        [Test]
        public void Fare_GrowsWithDistance_AndTipsFastDrivers()
        {
            Assert.That(TaxiJob.Fare(0f, 0f, 0f), Is.EqualTo(30));
            Assert.That(TaxiJob.Fare(1000f, 0f, 100f), Is.EqualTo(230));         // 30 + 200, late: no tip
            Assert.That(TaxiJob.Fare(1000f, 60f, 100f), Is.EqualTo(288));         // +25 % tip
            Assert.That(TaxiJob.Fare(2000f, 0f, 100f), Is.GreaterThan(TaxiJob.Fare(1000f, 0f, 100f)));
        }

        [Test]
        public void EveryBlock_HasADistrictName()
        {
            var l = CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed);
            foreach (var b in l.blocks)
            {
                Assert.That(CityZones.TryZoneAt(l, b.rect.Center.x, b.rect.Center.y, out var z), Is.True);
                Assert.That(z, Is.EqualTo(b.zone));
                Assert.That(CityZones.Name(z), Is.Not.Empty);
            }
        }
    }
}
