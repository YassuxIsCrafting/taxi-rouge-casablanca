using System.Collections;
using System.Collections.Generic;
using GTA.Core;
using GTA.Player;
using GTA.Traffic;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main with streaming: AI traffic spawns around the player, moves, stays on the road, can be carjacked.</summary>
    public class TrafficPlayTests
    {
        TrafficManager _traffic;
        PlayerCharacterController _pc;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            _traffic = Object.FindAnyObjectByType<TrafficManager>();
            _pc = Object.FindAnyObjectByType<PlayerCharacterController>();
            Assert.That(_traffic, Is.Not.Null, "TrafficManager missing from City_Main");
            for (float t = 0; t < 40f && _traffic.ActiveCount < _traffic.MaxCars * 0.6f; t += 0.5f) yield return new WaitForSeconds(0.5f);
        }

        [UnityTest]
        public IEnumerator Traffic_Spawns_Moves_AndStaysOffBuildings()
        {
            Assert.That(_traffic.ActiveCount, Is.GreaterThanOrEqualTo(_traffic.MaxCars * 0.6f), "traffic density around the player");
            var start = new Dictionary<TrafficDriver, Vector3>();
            foreach (var d in _traffic.Cars) if (d != null && d.Active) start[d] = d.transform.position;
            yield return new WaitForSeconds(6f);
            int moved = 0, alive = 0, inside = 0;
            int building = LayerMask.GetMask(GameLayers.Building);
            foreach (var kv in start)
            {
                if (kv.Key == null || !kv.Key.Active) continue;
                alive++;
                if (Vector3.Distance(kv.Key.transform.position, kv.Value) > 10f) moved++;
                if (Physics.CheckBox(kv.Key.transform.position + Vector3.up, new Vector3(0.7f, 0.4f, 1.6f), kv.Key.transform.rotation, building)) inside++;
            }
            Assert.That(moved, Is.GreaterThan(alive / 2), $"most cars drive ({moved}/{alive} moved > 10 m in 6 s)");
            Assert.That(inside, Is.EqualTo(0), "no traffic car inside a building");
        }

        [UnityTest]
        public IEnumerator Traffic_WheelsRoll_AndParkedOnesRest()
        {
            var near = new List<(VehicleWheels w, Vector3 at, Quaternion a, bool traffic)>();
            foreach (var c in Object.FindObjectsByType<VehicleController>())
            {
                var w = c.GetComponent<VehicleWheels>(); Assert.That(w.Count, Is.EqualTo(4), c.name + ": four wheels of its own");
                near.Add((w, c.transform.position, w.Get(0).localRotation, c.InTraffic));
            }
            int rolling = 0, still = 0, wrong = 0; yield return new WaitForSeconds(2f);
            foreach (var (w, at, a, traffic) in near)
            {
                if (w == null || !w.GetComponentInChildren<MeshRenderer>().isVisible) continue;
                float d = Vector3.Distance(w.transform.position, at); bool turned = Quaternion.Angle(a, w.Get(0).localRotation) > .5f;
                if (traffic && d > 3f) { if (turned) rolling++; else wrong++; }
                else if (!traffic && d < .01f) { if (turned) wrong++; else still++; }
            }
            Assert.That(rolling, Is.GreaterThan(0), "cars that drive turn their wheels"); Assert.That(still, Is.GreaterThan(0)); Assert.That(wrong, Is.LessThanOrEqualTo(1), $"{rolling} rolling, {still} at rest");
        }

        [UnityTest]
        public IEnumerator Carjack_TakesOverATrafficCar()
        {
            TrafficDriver target = null;
            foreach (var d in _traffic.Cars) if (d != null && d.Active) { target = d; break; }
            Assert.That(target, Is.Not.Null);
            var car = target.GetComponent<VehicleController>();
            var pvi = _pc.GetComponent<PlayerVehicleInteraction>();
            pvi.EnterVehicle(car);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.That(pvi.CurrentVehicle, Is.SameAs(car));
            Assert.That(target.Active, Is.False, "the AI driver gives up the wheel");
            Assert.That(car.IsParked, Is.False, "the car is now physical and drivable");
            pvi.DriveOverride = new Vector2(0f, 1f);
            yield return new WaitForSeconds(2f);
            Assert.That(car.ForwardSpeed, Is.GreaterThan(5f), "the player drives the carjacked car");
            yield return new WaitForSeconds(1f);
            Assert.That(car != null, "the manager never despawns a car the player drives");
            pvi.DriveOverride = null;
        }
    }
}
