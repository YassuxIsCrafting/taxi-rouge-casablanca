using System.Collections;
using System.Collections.Generic;
using GTA.Core;
using GTA.NPC;
using GTA.Player;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main: pedestrians spawn, walk on sidewalks, run from a speeding car, fall when hit.</summary>
    public class PedestrianPlayTests
    {
        PedestrianManager _peds;
        PlayerCharacterController _pc;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            _peds = Object.FindAnyObjectByType<PedestrianManager>();
            _pc = Object.FindAnyObjectByType<PlayerCharacterController>();
            Assert.That(_peds, Is.Not.Null, "PedestrianManager missing from City_Main");
            for (float t = 0; t < 40f && _peds.Count < _peds.MaxPeds * 0.7f; t += 0.5f) yield return new WaitForSeconds(0.5f);
        }

        [UnityTest]
        public IEnumerator Pedestrians_Spawn_Walk_AndStayOutOfBuildings()
        {
            Assert.That(_peds.Count, Is.GreaterThanOrEqualTo(_peds.MaxPeds * 0.7f), "crowd around the player");
            var start = new Dictionary<PedestrianAgent, Vector3>();
            foreach (var p in _peds.Pedestrians) if (p != null && !p.IsDown) start[p] = p.transform.position;
            yield return new WaitForSeconds(8f);
            int moved = 0, alive = 0, inside = 0;
            int building = LayerMask.GetMask(GameLayers.Building);
            foreach (var kv in start)
            {
                if (kv.Key == null) continue;
                alive++;
                if (Vector3.Distance(kv.Key.transform.position, kv.Value) > 3f) moved++;
                if (Physics.CheckSphere(kv.Key.transform.position + Vector3.up, 0.15f, building)) inside++;
            }
            Assert.That(moved, Is.GreaterThan(alive / 2), $"most pedestrians walk ({moved}/{alive})");
            Assert.That(inside, Is.EqualTo(0), "no pedestrian inside a building");
        }

        [UnityTest]
        public IEnumerator SpeedingCar_MakesPedestrianFlee_AndHitKnocksDown()
        {
            // someone with 25 m of open ground on one side, for the car's run-up
            PedestrianAgent ped = null; Vector3 side = Vector3.zero;
            int solid = LayerMask.GetMask(GameLayers.Building, GameLayers.Prop, GameLayers.Vehicle);
            foreach (var p in _peds.Pedestrians)
            {
                if (ped != null || p == null || p.IsDown || p.IsCrossing) continue;
                foreach (var d in new[] { p.transform.right, -p.transform.right, p.transform.forward, -p.transform.forward })
                    if (!Physics.CheckCapsule(p.transform.position + d * 3f + Vector3.up * 1.4f, p.transform.position + d * 27f + Vector3.up * 1.4f, 1.1f, solid, QueryTriggerInteraction.Ignore)) { ped = p; side = d; break; }
            }
            Assert.That(ped, Is.Not.Null, "no pedestrian with open ground beside them");
            // a free car aimed at the pedestrian from 25 m, driving at ~15 m/s
            VehicleController template = null;
            foreach (var v in Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None)) if (!v.HasDriver) { template = v; break; }
            Assert.That(template, Is.Not.Null, "need a car in the city");
            Vector3 target = ped.transform.position;
            Vector3 from = target + side * 25f; from.y = target.y + 0.3f;
            var car = Object.Instantiate(template.gameObject, from, Quaternion.LookRotation(target - from)).GetComponent<VehicleController>();
            var traffic = car.GetComponent<GTA.Traffic.TrafficDriver>(); if (traffic != null) Object.Destroy(traffic);
            yield return new WaitForFixedUpdate();
            car.Body.isKinematic = false;
            car.Body.linearVelocity = car.transform.forward * 15f;
            bool fled = false;
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                car.Body.linearVelocity = car.transform.forward * 15f;
                if (ped.Mood == NpcMood.Fleeing || ped.IsDown) fled = true;
                yield return null;
            }
            Assert.That(fled, "the pedestrian reacts to the car coming at them");
            // a direct hit knocks a pedestrian down
            PedestrianAgent victim = null;
            foreach (var p in _peds.Pedestrians) if (p != null && !p.IsDown && !p.IsCrossing && p.Mood != NpcMood.Fleeing) { victim = p; break; }
            var v2 = victim.transform.position - victim.transform.forward * 6f + Vector3.up * 0.3f;
            car.Body.position = v2; car.transform.position = v2;
            car.transform.rotation = car.Body.rotation = Quaternion.LookRotation(victim.transform.forward);
            for (float t = 0; t < 1.5f && !victim.IsDown; t += Time.fixedDeltaTime)
            {
                var to = victim.transform.position + Vector3.up * 0.6f - car.Body.position; to.y = 0f;   // home in: the pedestrian keeps walking
                car.Body.rotation = Quaternion.LookRotation(to);
                car.Body.linearVelocity = to.normalized * 12f;
                yield return new WaitForFixedUpdate();
            }
            Assert.That(victim.IsDown, "a car hitting a pedestrian knocks them over");
        }
    }
}
