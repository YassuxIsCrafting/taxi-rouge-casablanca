using System.Collections;
using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using GTA.NPC;
using GTA.Traffic;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>City_Main: several car models and pedestrians around, and every model can be driven.</summary>
    public class VarietyPlayTests
    {
        [UnityTest]
        public IEnumerator City_HasVariedCarsAndPeople_AndTaxisToWorkWith()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            var traffic = Object.FindAnyObjectByType<TrafficManager>(); var peds = Object.FindAnyObjectByType<PedestrianManager>();
            for (float t = 0; t < 40f && (traffic.ActiveCount < traffic.MaxCars * 0.8f || peds.Count < peds.MaxPeds * 0.8f); t += 0.5f) yield return new WaitForSeconds(0.5f);

            var meshes = new HashSet<Mesh>(); var looks = new HashSet<string>(); int parkedTaxis = 0, parked = 0;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                var mesh = v.GetComponentInChildren<MeshFilter>().sharedMesh;
                meshes.Add(mesh); looks.Add(mesh.name + v.GetComponentInChildren<MeshRenderer>().sharedMaterials[0].name);
                if (v.GetComponent<TrafficDriver>() != null) continue;
                parked++;
                Assert.That(v.Category, Is.Not.EqualTo(VehicleCategory.Bus), "buses do not park");
                if (v.Category == VehicleCategory.Taxi) parkedTaxis++;
            }
            Assert.That(meshes.Count, Is.GreaterThanOrEqualTo(5), "car models in the streets");
            Assert.That(looks.Count, Is.GreaterThanOrEqualTo(12), "model and colour combinations");
            Assert.That(parkedTaxis, Is.GreaterThan(parked / 5), $"enough parked taxis to work with ({parkedTaxis}/{parked})");

            var hero = GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            Assert.That(hero.GetTexture("_BaseMap"), Is.Not.Null, "the hero is textured");
            var people = new HashSet<Mesh>();
            foreach (var p in peds.Pedestrians) if (p != null) people.Add(p.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh);
            Assert.That(people.Count, Is.GreaterThanOrEqualTo(9), "different people");
        }

        [UnityTest]
        public IEnumerator EveryModel_StandsOnItsWheels_AndDrives()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            var config = Object.FindAnyObjectByType<TrafficManager>().config;
            yield return SceneManager.LoadSceneAsync(SceneNames.VehicleTest, LoadSceneMode.Single);
            var old = Object.FindAnyObjectByType<VehicleController>(); Vector3 origin = old.transform.position; Object.Destroy(old.gameObject);
            yield return null;
            // the taxi is placed at the spawn marker, which floats above the road: measure from the road itself
            Assert.That(Physics.Raycast(origin + Vector3.up, Vector3.down, out var road, 5f, ~0, QueryTriggerInteraction.Ignore), "road under the test cars");
            origin = road.point;
            Assert.That(config.cars.Length, Is.GreaterThanOrEqualTo(6));
            var rng = new System.Random(3);
            foreach (var model in config.cars)
            {
                string n = model.prefab.name;
                var car = config.SpawnCar(model, rng, origin + Vector3.up * 0.1f, Quaternion.identity, null).GetComponent<VehicleController>();
                yield return new WaitForFixedUpdate();
                car.SetDriver(true);
                yield return new WaitForSeconds(1f);
                Assert.That(car.GroundedWheels, Is.EqualTo(4), n + ": wheels on the ground");
                Assert.That(car.transform.position.y - origin.y, Is.InRange(-0.07f, 0.07f), n + ": tyres touch the road");
                car.SetInputs(1f, 0f, 0f, false);
                yield return new WaitForSeconds(2f);
                Assert.That(car.ForwardSpeed, Is.GreaterThan(6f), n + ": accelerates");
                car.SetInputs(0.4f, 0.6f, 0f, false);
                float yaw = car.transform.eulerAngles.y;
                yield return new WaitForSeconds(1f);
                Assert.That(Mathf.DeltaAngle(yaw, car.transform.eulerAngles.y), Is.GreaterThan(5f), n + ": steers right");
                Assert.That(car.transform.up.y, Is.GreaterThan(0.9f), n + ": stays upright");
                Object.Destroy(car.gameObject);
                yield return null;
            }
        }
    }
}
