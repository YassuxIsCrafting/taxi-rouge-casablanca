using System.Collections;
using GTA.City;
using GTA.Core;
using GTA.Economy;
using GTA.Missions;
using GTA.Player;
using GTA.Police;
using GTA.UI;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main: buying a taxi with the starting money, stealing one, buying a home, sleeping there, starting there.</summary>
    public class EstatePlayTests
    {
        Estate _estate; PlayerVehicleInteraction _pvi; PoliceManager _police; GameHud _hud; string _owned; long _money; float _hour;

        [UnitySetUp]
        public IEnumerator New()
        {
            _owned = Ownership.Saved; _money = PlayerMoney.Wallet.Balance; _hour = DayNight.Hour;
            Ownership.Saved = ""; PlayerMoney.Forget();
            yield return Load();
        }

        [TearDown] public void Restore() { Ownership.Saved = _owned; PlayerMoney.ResetTo(_money); DayNight.Hour = _hour; }

        IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            yield return null; yield return null;
            _estate = Object.FindAnyObjectByType<Estate>(); _police = Object.FindAnyObjectByType<PoliceManager>();
            _hud = Object.FindAnyObjectByType<GameHud>(); _pvi = Object.FindAnyObjectByType<PlayerVehicleInteraction>();
            for (float t = 0; t < 30f && _estate.Taxi == null; t += 0.25f) yield return new WaitForSeconds(0.25f);
            Assert.That(_estate.Taxi, Is.Not.Null, "a taxi by the start");
        }

        void StandBy(VehicleController car) => _pvi.WarpTo(car.transform.position - car.transform.right * 1.9f + Vector3.up * 0.2f, Quaternion.identity);

        [UnityTest]
        public IEnumerator NewGame_BuysATaxi_AndDrivesItFreely()
        {
            Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(PlayerMoney.StartCapital));
            Assert.That(Vector3.Distance(_estate.Taxi.transform.position, _pvi.transform.position), Is.LessThan(40f), "for sale by the start");
            StandBy(_estate.Taxi);
            yield return new WaitForSeconds(0.5f);
            Assert.That(_hud.PromptText, Does.Contain("Acheter ce taxi"));
            _estate.Use();
            Assert.That(Ownership.HasTaxi);
            Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(PlayerMoney.StartCapital - Ownership.TaxiPrice));
            _pvi.EnterVehicle(_estate.Taxi);
            yield return new WaitForSeconds(1f);
            Assert.That(_police.Wanted.Stars, Is.Zero, "their own taxi");
        }

        IEnumerator GoIn(Home home)
        {
            _estate.Use();
            for (float t = 0; t < 10f && (_estate.Room == null || _estate.Dark > 0f); t += 0.25f) yield return new WaitForSeconds(0.25f);
            Assert.That(_estate.Inside, Is.EqualTo(home));
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Every home: the player stands on its floor and can walk from the door to the bed, and nowhere out of the walls.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator EveryHome_CanBeWalkedFromTheDoorToTheBed()
        {
            var body = _pvi.GetComponent<CharacterController>(); int solid = ~LayerMask.GetMask(GameLayers.Player, GameLayers.Trigger);
            foreach (var home in _estate.Homes)
            {
                Ownership.Saved = home.id;
                _pvi.WarpTo(home.door, Quaternion.identity);
                yield return new WaitForSeconds(1.5f);
                yield return GoIn(home);
                var floor = _estate.Room.door.position;
                Assert.That(_pvi.transform.position.y, Is.EqualTo(floor.y).Within(0.15f), home.id + " floor");
                const float step = 0.25f; float r = body.radius, h = body.height; bool bed = false;
                var seen = new System.Collections.Generic.HashSet<Vector2Int> { Vector2Int.zero }; var todo = new System.Collections.Generic.Queue<Vector2Int>(seen);
                while (todo.Count > 0 && seen.Count < 20000)
                {
                    var c = todo.Dequeue();
                    foreach (var n in new[] { c + Vector2Int.up, c + Vector2Int.down, c + Vector2Int.left, c + Vector2Int.right })
                    {
                        if (!seen.Add(n)) continue;
                        var p = floor + new Vector3(n.x * step, 0f, n.y * step);
                        if (Physics.CheckCapsule(p + Vector3.up * (r + 0.1f), p + Vector3.up * (h - r), r, solid, QueryTriggerInteraction.Ignore)) continue;
                        todo.Enqueue(n); bed |= Vector3.Distance(p, _estate.Room.bed.position) < 1.5f;
                    }
                }
                Assert.That(bed, home.id + ": the bed is out of reach"); Assert.That(seen.Count, Is.LessThan(8000), home.id + ": a hole in the walls");
                _pvi.WarpTo(floor, Quaternion.identity); yield return new WaitForSeconds(0.3f);
                _estate.Use();
                for (float t = 0; t < 10f && (_estate.Inside != null || _estate.Dark > 0f); t += 0.25f) yield return new WaitForSeconds(0.25f);
                Assert.That(_estate.Inside, Is.Null, home.id);
            }
        }

        [UnityTest]
        public IEnumerator TakingAnUnpaidTaxi_BringsThePolice()
        {
            _pvi.EnterVehicle(_estate.Taxi);
            yield return new WaitForSeconds(0.3f);
            Assert.That(_police.Wanted.Stars, Is.EqualTo(1));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Home_IsBought_SleptIn_AndStartsTheNextGame()
        {
            Assert.That(_estate.Homes.Count, Is.EqualTo(6));
            var villa = _estate.Homes.Find(h => h.id == "villa");
            _pvi.WarpTo(villa.door, Quaternion.identity);
            yield return new WaitForSeconds(3f);
            Assert.That(_hud.PromptText, Does.Contain("Villa"));
            _estate.Use();
            Assert.That(Ownership.Owns("villa"), Is.False, "too expensive at the start");
            Assert.That(_hud.ToastText, Does.Contain("manque"));
            PlayerMoney.Wallet.Add(20000); long before = PlayerMoney.Wallet.Balance;
            _estate.Use();
            Assert.That(Ownership.Owns("villa")); Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(before - villa.price));
            Assert.That(Ownership.TryBuyTaxi());
            yield return GoIn(villa);
            Assert.That(DayNight.Indoors); Assert.That(_hud.PromptText, Is.EqualTo("Sortir"), "by the door");
            _pvi.WarpTo(_estate.Room.bed.position, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            Assert.That(_hud.PromptText, Does.Contain("Dormir"));
            DayNight.Hour = 12f;
            _estate.Use();
            for (float t = 0; t < 15f && (DayNight.Hour < 19f || _estate.Dark > 0f); t += 0.25f) yield return new WaitForSeconds(0.25f);
            Assert.That(DayNight.Hour, Is.EqualTo(20f).Within(0.3f)); Assert.That(_estate.Dark, Is.Zero);
            Assert.That(Vector3.Distance(_estate.Taxi.transform.position, villa.door), Is.LessThan(40f), "the taxi is back at the kerb");
            _pvi.WarpTo(_estate.Room.door.position, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);
            _estate.Use();
            for (float t = 0; t < 10f && (_estate.Inside != null || _estate.Dark > 0f); t += 0.25f) yield return new WaitForSeconds(0.25f);
            Assert.That(_estate.Inside, Is.Null); Assert.That(DayNight.Indoors, Is.False); Assert.That(Object.FindAnyObjectByType<HomeInterior>(), Is.Null, "the room is gone");
            Assert.That(Vector3.Distance(_pvi.transform.position, villa.door), Is.LessThan(3f), "back at the door");
            yield return Load();
            villa = _estate.Homes.Find(h => h.id == "villa");
            Assert.That(Vector3.Distance(_pvi.transform.position, villa.door), Is.LessThan(5f), "the game starts at home");
            Assert.That(Vector3.Distance(_estate.Taxi.transform.position, villa.door), Is.LessThan(40f));
        }
    }
}
