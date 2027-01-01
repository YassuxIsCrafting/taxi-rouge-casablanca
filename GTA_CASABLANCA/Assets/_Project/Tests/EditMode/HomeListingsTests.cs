using GTA.City;
using GTA.Economy;
using GTA.Missions;
using NUnit.Framework;

namespace GTA.Tests
{
    public class HomeListingsTests
    {
        [Test]
        public void EveryHome_HasItsDoorOnASidewalk_AndItsKerbOnARoad()
        {
            var l = CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed);
            var homes = HomeListings.For(l);
            Assert.That(homes.Count, Is.EqualTo(6));
            foreach (var h in homes)
            {
                UnityEngine.Debug.Log($"[Homes] {h.id} {h.district} door {h.door} floors {h.building.floors} {h.building.rect}");
                Assert.That(HomeListings.OnRoad(l, h.kerb), h.id + " kerb");
                Assert.That(HomeListings.OnRoad(l, h.door), Is.False, h.id + " door on a road");
                Assert.That(l.buildings.Exists(b => b.rect.Contains(h.door.x, h.door.z)), Is.False, h.id + " door inside a building");
                Assert.That(l.walls.Exists(w => w.rect.Contains(h.door.x, h.door.z)), Is.False, h.id + " door inside a wall");
            }
            Assert.That(homes.ConvertAll(h => h.building), Is.Unique);
        }

        /// <summary>The mean ride is 911 m (150 rides drawn from the game's own stops).</summary>
        [Test]
        public void Homes_TakeAReasonableNumberOfRides()
        {
            long ride = TaxiJob.Fare(911f, 0f, 100f);                                 // without the tip
            var homes = HomeListings.For(CityLayoutGenerator.Generate(CityLayoutGenerator.DefaultSeed));
            Assert.That(homes.Find(h => h.id == "studio").price, Is.LessThanOrEqualTo(ride * 4));
            Assert.That(homes.Find(h => h.id == "villa").price, Is.LessThanOrEqualTo(ride * 30));
            Assert.That(homes.Find(h => h.id == "grande-villa").price, Is.LessThanOrEqualTo(ride * 45));
        }

        [Test]
        public void StartCapital_PaysATaxi() => Assert.That(PlayerMoney.StartCapital, Is.GreaterThanOrEqualTo(Ownership.TaxiPrice));
    }
}
