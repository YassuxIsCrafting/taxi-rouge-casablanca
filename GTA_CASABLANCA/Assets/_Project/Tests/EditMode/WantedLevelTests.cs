using GTA.Core;
using GTA.Police;
using NUnit.Framework;

namespace GTA.Tests
{
    public class WantedLevelTests
    {
        [Test]
        public void CrimesRaiseStars_UpToFive()
        {
            var w = new WantedLevel(); int changes = 0; w.Changed += _ => changes++;
            w.Report(CrimeKind.Carjacking); Assert.That(w.Stars, Is.EqualTo(1));
            w.Report(CrimeKind.PedestrianHit); Assert.That(w.Stars, Is.EqualTo(2));
            Assert.That(changes, Is.EqualTo(2));
            for (int i = 0; i < 10; i++) w.Report(CrimeKind.PoliceRammed);
            Assert.That(w.Stars, Is.EqualTo(WantedLevel.MaxStars));
        }

        [Test]
        public void OneBumpIsForgiven_AndForgotten()
        {
            var w = new WantedLevel();
            w.Report(CrimeKind.CarRammed); Assert.That(w.Stars, Is.Zero, "one bump is not a chase");
            w.Tick(60f, false); Assert.That(w.Heat, Is.Zero);
            for (int i = 0; i < 3; i++) w.Report(CrimeKind.CarRammed);
            Assert.That(w.Stars, Is.EqualTo(1), "three in a row are");
        }

        [Test]
        public void StarsGoOnlyWhenOutOfSightLongEnough()
        {
            var w = new WantedLevel(); w.Report(CrimeKind.Carjacking);
            for (int i = 0; i < 100; i++) Assert.That(w.Tick(1f, true), Is.False);
            Assert.That(w.Stars, Is.EqualTo(1));
            Assert.That(w.Tick(w.TimeToLose - 1f, false), Is.False);
            w.Tick(0.1f, true);                                      // seen again: the countdown restarts
            Assert.That(w.Tick(w.TimeToLose - 1f, false), Is.False);
            Assert.That(w.Tick(1.1f, false), Is.True);
            Assert.That(w.Stars, Is.Zero);
        }

        [Test]
        public void FineGrowsWithStars() => Assert.That(WantedLevel.Fine(3), Is.GreaterThan(WantedLevel.Fine(1)));
    }
}
