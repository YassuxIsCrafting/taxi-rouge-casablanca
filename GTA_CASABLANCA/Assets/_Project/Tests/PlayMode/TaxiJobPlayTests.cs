using System.Collections;
using GTA.Core;
using GTA.Economy;
using GTA.Missions;
using GTA.Player;
using GTA.Traffic;
using GTA.UI;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main: a full taxi ride (client call, pickup, drop-off, payment) and the HUD that shows it.</summary>
    public class TaxiJobPlayTests
    {
        TaxiJob _job; GameHud _hud; PlayerVehicleInteraction _pvi;

        [UnitySetUp]
        public IEnumerator Load()
        {
            PlayerMoney.ResetTo(200);
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            yield return new WaitForSeconds(3f);
            _job = Object.FindAnyObjectByType<TaxiJob>();
            _hud = Object.FindAnyObjectByType<GameHud>();
            _pvi = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerVehicleInteraction>();
            Assert.That(_job, Is.Not.Null); Assert.That(_hud, Is.Not.Null);
        }

        static void Put(VehicleController car, Vector3 p)
        {
            p.y = Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var h, 20f, LayerMask.GetMask(GameLayers.Road)) ? h.point.y + 0.3f : 0.5f;
            car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
            car.Body.position = p; car.transform.position = p;
        }

        [UnityTest]
        public IEnumerator TaxiRide_PickUp_DropOff_Pays()
        {
            Assert.That(_hud.MoneyText, Is.EqualTo("200 DH"));
            Assert.That(_hud.ObjectiveText, Does.Contain("taxi"));
            VehicleController taxi = null; float best = float.MaxValue;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                var ai = v.GetComponent<TrafficDriver>();
                if (v.HasDriver || v.Category != VehicleCategory.Taxi || (ai != null && ai.Active)) continue;
                float d = (v.transform.position - _pvi.transform.position).sqrMagnitude;
                if (d < best) { best = d; taxi = v; }
            }
            Assert.That(taxi, Is.Not.Null, "a parked taxi");
            _pvi.EnterVehicle(taxi);
            for (float t = 0; t < 5f && _job.Current != TaxiJob.Phase.ToClient; t += 0.1f) yield return new WaitForSeconds(0.1f);
            Assert.That(_job.Current, Is.EqualTo(TaxiJob.Phase.ToClient), "a client calls");
            Assert.That(_hud.ObjectiveText, Does.Contain("client"));
            float d0 = Vector3.Distance(taxi.transform.position, _job.Pickup);
            Assert.That(d0, Is.InRange(100f, 380f));
            yield return new WaitForSeconds(0.5f);
            Assert.That(_hud.RouteLineCount, Is.GreaterThan(0), "GPS line on the minimap");
            Assert.That(_hud.RouteMetres, Is.GreaterThanOrEqualTo(d0 - 30f), "road distance is not shorter than the straight line");

            Put(taxi, _job.Pickup);
            for (float t = 0; t < 6f && _job.Current != TaxiJob.Phase.ToDestination; t += 0.1f) yield return new WaitForSeconds(0.1f);
            Assert.That(_job.Current, Is.EqualTo(TaxiJob.Phase.ToDestination), "client picked up");
            Assert.That(_job.TimeLeft, Is.GreaterThan(30f));
            yield return new WaitForSeconds(0.5f);
            float routeStart = _hud.RouteMetres;
            Assert.That(routeStart, Is.GreaterThan(190f), "GPS switched to the drop-off");
            Assert.That(Vector3.Distance(_job.Pickup, _job.Dropoff), Is.GreaterThan(190f));

            Put(taxi, _job.Dropoff);
            for (float t = 0; t < 6f && _job.RidesDone == 0; t += 0.1f) yield return new WaitForSeconds(0.1f);
            Assert.That(_job.RidesDone, Is.EqualTo(1), "client delivered");
            Assert.That(PlayerMoney.Wallet.Balance, Is.EqualTo(200 + _job.LastFare));
            Assert.That(_job.LastFare, Is.GreaterThan(15));
            yield return null;
            Assert.That(_hud.MoneyText, Is.EqualTo($"{200 + _job.LastFare} DH"));
        }

        [UnityTest]
        public IEnumerator LeavingTheTaxi_CancelsTheRide()
        {
            VehicleController taxi = null;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
                if (!v.HasDriver && v.Category == VehicleCategory.Taxi && (v.GetComponent<TrafficDriver>() == null || !v.GetComponent<TrafficDriver>().Active)) { taxi = v; break; }
            _pvi.EnterVehicle(taxi);
            for (float t = 0; t < 5f && _job.Current != TaxiJob.Phase.ToClient; t += 0.1f) yield return new WaitForSeconds(0.1f);
            Assert.That(_job.Current, Is.EqualTo(TaxiJob.Phase.ToClient));
            _pvi.ExitVehicle();
            yield return new WaitForSeconds(2f);
            Assert.That(_job.Current, Is.EqualTo(TaxiJob.Phase.ToClient), "a short stop is allowed");
            yield return new WaitForSeconds(14.5f);
            Assert.That(_job.Current, Is.EqualTo(TaxiJob.Phase.OffDuty), "ride cancelled after 15 s out of the taxi");
            Assert.That(_hud.ObjectiveText, Does.Contain("taxi"));
            yield return null;
            Assert.That(_hud.RouteLineCount, Is.Zero, "GPS line removed with the ride");
            Assert.That(_hud.RouteMetres, Is.Zero);
        }
    }
}
