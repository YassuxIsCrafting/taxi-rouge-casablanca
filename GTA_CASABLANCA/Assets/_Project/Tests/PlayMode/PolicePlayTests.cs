using System.Collections;
using GTA.Core;
using GTA.Economy;
using GTA.NPC;
using GTA.Player;
using GTA.Police;
using GTA.Traffic;
using GTA.UI;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main: crimes bring stars and police cars, which drive to the player, arrest them, or are shaken off.</summary>
    public class PolicePlayTests
    {
        PoliceManager _police; TrafficManager _traffic; PlayerVehicleInteraction _pvi; GameHud _hud;
        string _savedMoney;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            _savedMoney = PlayerPrefs.GetString("gta.money", null);
            PlayerMoney.ResetTo(500);
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            _police = Object.FindAnyObjectByType<PoliceManager>();
            _traffic = Object.FindAnyObjectByType<TrafficManager>();
            _hud = Object.FindAnyObjectByType<GameHud>();
            _pvi = Object.FindAnyObjectByType<PlayerVehicleInteraction>();
            Assert.That(_police, Is.Not.Null, "PoliceManager missing from City_Main");
            for (float t = 0; t < 40f && _traffic.ActiveCount < _traffic.MaxCars * 0.5f; t += 0.5f) yield return new WaitForSeconds(0.5f);
        }

        [TearDown]
        public void RestoreMoney()
        {
            if (string.IsNullOrEmpty(_savedMoney)) PlayerPrefs.DeleteKey("gta.money"); else PlayerMoney.ResetTo(long.Parse(_savedMoney));
        }

        /// <summary>Steals the nearest moving car.</summary>
        IEnumerator Steal()
        {
            TrafficDriver best = null; float bestD = float.MaxValue;
            foreach (var d in _traffic.Cars)
            {
                if (d == null || !d.Active) continue;
                var v = d.GetComponent<VehicleController>();
                float dist = Vector3.Distance(d.transform.position, _pvi.transform.position);
                if (v.Category == VehicleCategory.Car && dist < bestD) { bestD = dist; best = d; }
            }
            Assert.That(best, Is.Not.Null, "no traffic car to steal");
            _pvi.EnterVehicle(best.GetComponent<VehicleController>());
            _pvi.DriveOverride = Vector2.zero; _pvi.HandbrakeOverride = true;
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator StealingACar_BringsThePolice_WhoArrestAndFine()
        {
            yield return Steal();
            Assert.That(_police.Wanted.Stars, Is.EqualTo(1), "one star for a carjacking");
            Assert.That(_hud.StarsShown, Is.EqualTo(1));
            float first = 0f, near = float.MaxValue, t = 0f; bool siren = false;
            for (; t < 90f && _police.Wanted.Stars > 0; t += 0.25f)
            {
                yield return new WaitForSeconds(0.25f);
                foreach (var c in _police.Cars)
                {
                    if (c == null) continue;
                    float d = Vector3.Distance(c.transform.position, _police.SuspectPosition);
                    if (first == 0f) first = d;
                    near = Mathf.Min(near, d); siren |= c.SirenOn;
                }
            }
            Debug.Log($"[PoliceTest] spawned at {first:F0} m, nearest {near:F1} m, over after {t:F0} s, money {PlayerMoney.Wallet.Balance}");
            Assert.That(first, Is.GreaterThan(70f), "never appears next to the player");
            Assert.That(siren, "siren on during the chase");
            Assert.That(_police.Wanted.Stars, Is.Zero, "arrested within 90 s");
            Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(500 - WantedLevel.Fine(1)), "fined");
            Assert.That(_pvi.IsDriving, Is.False, "taken out of the car");
            foreach (var c in _police.Cars) if (c != null) Assert.That(c.Chasing, Is.False);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TakingAParkedCar_IsNoCrime_ButHittingSomeoneIs()
        {
            VehicleController parked = null; float bestD = float.MaxValue;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                if (v.GetComponent<TrafficDriver>() != null || !v.IsParked || v.Category == VehicleCategory.Taxi) continue;
                float d = Vector3.Distance(v.transform.position, _pvi.transform.position);
                if (d < bestD) { bestD = d; parked = v; }
            }
            Assert.That(parked, Is.Not.Null);
            _pvi.EnterVehicle(parked); _pvi.DriveOverride = Vector2.zero; _pvi.HandbrakeOverride = true;
            yield return new WaitForSeconds(0.5f);
            Assert.That(_police.Wanted.Stars, Is.Zero, "an ordinary parked car is free to take");

            PedestrianAgent victim = null;
            for (float t = 0; t < 20f && victim == null; t += 0.5f)
            {
                foreach (var p in Object.FindObjectsByType<PedestrianAgent>()) if (!p.IsDown) victim = p;
                yield return new WaitForSeconds(0.5f);
            }
            Assert.That(victim, Is.Not.Null, "no pedestrian");
            // the car arrives on them at 14 m/s
            var fwd = victim.transform.forward;
            var body = parked.Body;
            _pvi.HandbrakeOverride = false;
            body.position = victim.transform.position - fwd * 5f + Vector3.up * 0.3f; body.rotation = Quaternion.LookRotation(fwd);
            for (float t = 0; t < 2f && !victim.IsDown; t += Time.fixedDeltaTime)
            {
                var to = victim.transform.position - body.position; to.y = 0f;      // home in: they keep walking, or jump aside
                body.rotation = Quaternion.LookRotation(to); body.linearVelocity = to.normalized * 14f;
                yield return new WaitForFixedUpdate();
            }
            Assert.That(victim.IsDown, "the pedestrian was hit");
            Assert.That(_police.Wanted.Stars, Is.GreaterThanOrEqualTo(1), "hitting someone is a crime");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator OutOfSight_ThePoliceGivesUp()
        {
            yield return Steal();
            string said = ""; _police.Message += m => said = m;
            // nobody can see the player: cars sent back as soon as they come
            for (float t = 0; t < 40f && _police.Wanted.Stars > 0; t += 0.1f)
            {
                foreach (var c in _police.Cars) if (c != null) Object.Destroy(c.gameObject);
                yield return new WaitForSeconds(0.1f);
            }
            Assert.That(_police.Wanted.Stars, Is.Zero);
            Assert.That(said, Does.Contain("semé"));
            Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(500), "no fine");
            Assert.That(_pvi.IsDriving, "still in the car");
        }
    }
}
