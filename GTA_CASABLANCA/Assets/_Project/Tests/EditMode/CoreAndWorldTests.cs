using System.IO;
using GTA.Core;
using GTA.Economy;
using GTA.SaveSystem;
using GTA.World;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class GeoReferenceTests
    {
        [Test]
        public void Origin_MapsToZero()
        {
            var p = GeoReference.Casablanca.GeoToLocal(33.5624, -7.59114);
            Assert.That(p.x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(p.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void OneHundredthDegreeNorth_IsAbout1109Metres()
        {
            var p = GeoReference.Casablanca.GeoToLocal(33.5724, -7.59114);
            Assert.That(p.z, Is.EqualTo(1109f).Within(3f));
            Assert.That(p.x, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void EastIsPositiveX_AndRoundTrips()
        {
            var geo = GeoReference.Casablanca;
            var p = geo.GeoToLocal(33.55, -7.55);
            Assert.That(p.x, Is.GreaterThan(3000f));
            Assert.That(p.z, Is.LessThan(0f));
            geo.LocalToGeo(p, out var lat, out var lon);
            Assert.That(lat, Is.EqualTo(33.55).Within(1e-7));
            Assert.That(lon, Is.EqualTo(-7.55).Within(1e-7));
        }
    }

    public class WorldSectorGridTests
    {
        WorldSectorGrid _grid;

        [SetUp]
        public void SetUp()
        {
            _grid = ScriptableObject.CreateInstance<WorldSectorGrid>();
            for (int r = 0; r < 8; r++)
            for (int c = 0; c < 8; c++)
                _grid.sectors.Add(new SectorInfo { col = c, row = r, boundsMin = new Vector2(-8000 + c * 2000, -8000 + r * 2000), boundsMax = new Vector2(-6000 + c * 2000, -6000 + r * 2000) });
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_grid);

        [Test]
        public void Origin_IsInCentralSector()
        {
            Assert.That(_grid.FindAt(new Vector3(10, 0, 10)).Id, Is.EqualTo("X4_Y4"));
            Assert.That(_grid.FindAt(new Vector3(-10, 0, -10)).Id, Is.EqualTo("X3_Y3"));
        }

        [Test]
        public void Distance_IsZeroInside_AndPlanarOutside()
        {
            var s = _grid.Find(4, 4); // 0..2000 east, 0..2000 north
            Assert.That(s.DistanceTo(new Vector3(500, 120, 500)), Is.EqualTo(0f));
            Assert.That(s.DistanceTo(new Vector3(-300, 0, 1000)), Is.EqualTo(300f).Within(0.001f));
        }

        [Test]
        public void OutsideMap_ReturnsNull() => Assert.That(_grid.FindAt(new Vector3(9000, 0, 0)), Is.Null);
    }

    public class SaveSystemTests
    {
        sealed class MemoryStorage : ISaveStorage
        {
            public readonly System.Collections.Generic.Dictionary<string, string> Files = new();
            public void Write(string n, string c) => Files[n] = c;
            public bool TryRead(string n, out string c) => Files.TryGetValue(n, out c);
            public bool Exists(string n) => Files.ContainsKey(n);
            public void Delete(string n) => Files.Remove(n);
        }

        sealed class WalletSaveable : ISaveable
        {
            public readonly Wallet Wallet = new(0);
            public string SaveKey => "economy.wallet";
            public string CaptureState() => Wallet.ToJson();
            public void RestoreState(string json) => Wallet.FromJson(json);
        }

        [Test]
        public void SaveThenLoad_RestoresWallet()
        {
            var storage = new MemoryStorage();
            var a = new WalletSaveable(); a.Wallet.Add(2500);
            var mgr = new SaveManager(storage); mgr.Register(a);
            mgr.Save(1);
            Assert.That(mgr.Exists(1));

            var b = new WalletSaveable();
            var mgr2 = new SaveManager(storage); mgr2.Register(b);
            Assert.That(mgr2.Load(1), Is.True);
            Assert.That(b.Wallet.Balance, Is.EqualTo(2500));
        }

        [Test]
        public void FileStorage_WritesAtomically()
        {
            var dir = Path.Combine(Path.GetTempPath(), "gta_save_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var fs = new FileSaveStorage(dir);
                fs.Write("slot_0.json", "{\"a\":1}");
                fs.Write("slot_0.json", "{\"a\":2}");
                Assert.That(fs.TryRead("slot_0.json", out var c), Is.True);
                Assert.That(c, Is.EqualTo("{\"a\":2}"));
                Assert.That(File.Exists(Path.Combine(dir, "slot_0.json.tmp")), Is.False);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void Load_MissingSlot_ReturnsFalse() => Assert.That(new SaveManager(new MemoryStorage()).Load(9), Is.False);
    }

    public class EconomyTests
    {
        [Test]
        public void TrySpend_RefusesOverdraft()
        {
            var w = new Wallet(100);
            Assert.That(w.TrySpend(150), Is.False);
            Assert.That(w.TrySpend(60), Is.True);
            Assert.That(w.Balance, Is.EqualTo(40));
        }
    }

    public class CoreTests
    {
        interface IFoo { }
        class Foo : IFoo { }
        struct Ping { public int Value; }

        [TearDown] public void TearDown() { ServiceLocator.Clear(); EventBus.Clear(); }

        [Test]
        public void ServiceLocator_RegisterAndGet()
        {
            var f = new Foo();
            ServiceLocator.Register<IFoo>(f);
            Assert.That(ServiceLocator.Get<IFoo>(), Is.SameAs(f));
            ServiceLocator.Unregister<IFoo>(f);
            Assert.That(ServiceLocator.TryGet<IFoo>(out _), Is.False);
        }

        [Test]
        public void EventBus_DeliversAndUnsubscribes()
        {
            int received = 0;
            void H(Ping p) => received += p.Value;
            EventBus.Subscribe<Ping>(H);
            EventBus.Publish(new Ping { Value = 3 });
            EventBus.Unsubscribe<Ping>(H);
            EventBus.Publish(new Ping { Value = 5 });
            Assert.That(received, Is.EqualTo(3));
        }
    }
}
