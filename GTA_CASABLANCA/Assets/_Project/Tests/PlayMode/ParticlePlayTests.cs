using System.Collections;
using GTA.City;
using GTA.Core;
using GTA.Player;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>City_Main: dust behind the tyres, leaves around the trees.</summary>
    public class ParticlePlayTests
    {
        StreetParticles _fx; PlayerCharacterController _pc; CityLayout _L;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            _fx = Object.FindAnyObjectByType<StreetParticles>(); _pc = Object.FindAnyObjectByType<PlayerCharacterController>();
            Assert.That(_fx, Is.Not.Null, "Street Particles missing from City_Main"); _L = CityRuntime.GetLayout(_fx.config.seed);
            for (float t = 0f; t < 12f && Nearest() == null; t += 0.25f) yield return new WaitForSeconds(0.25f);
        }

        VehicleController Nearest()
        {
            VehicleController best = null; float d = float.MaxValue;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                if (v.InTraffic || v.MaxSpeed > 60f) continue;              // an ordinary parked car
                float e = (v.transform.position - _pc.transform.position).sqrMagnitude; if (e < d) { d = e; best = v; }
            }
            return best;
        }

        [UnityTest]
        public IEnumerator Tyres_RaiseDust_BehindTheCar_OnlyWhenItMoves()
        {
            var car = Nearest(); Assert.That(car, Is.Not.Null);
            var ps = new ParticleSystem.Particle[600]; int young = 0, behind = 0, most = 0;
            // the camera stays with the player: drive within sight of it (dust further than 70 m is not made)
            _pc.Teleport(car.transform.position + car.transform.right * 4f + Vector3.up * 0.3f, car.transform.rotation); yield return new WaitForSeconds(1f);
            Assert.That((Camera.main.transform.position - car.transform.position).magnitude, Is.LessThan(25f), "the camera followed");
            car.SetDriver(true);
            for (float t = 0f; t < 3.5f; t += Time.deltaTime)
            {
                car.SetInputs(1f, 0f, 0f, false); yield return null;
                int n = _fx.Dust.GetParticles(ps);
                for (int i = 0; i < n; i++)
                {
                    var q = car.transform.InverseTransformPoint(ps[i].position);
                    if (ps[i].startLifetime - ps[i].remainingLifetime > 0.12f || Mathf.Abs(q.x) > 1.6f || Mathf.Abs(q.z) > 5f) continue;
                    young++; if (q.z < car.HalfLength - 0.3f && q.y < 1f) behind++;
                }
                most = Mathf.Max(most, n);
            }
            Assert.That(car.Speed, Is.GreaterThan(4f), "the car drove off");
            Assert.That(young, Is.GreaterThan(5), "dust at the wheels"); Assert.That(behind, Is.EqualTo(young), "never ahead of the car");
            Debug.Log($"[Test] dust: {most} puffs at most, {young} seen being born");
        }

        [UnityTest]
        public IEnumerator Leaves_LieAroundTheTrees_AndACarCarriesThemAway()
        {
            PropSpot tree = default; float d = float.MaxValue;
            foreach (var p in _L.props) if (p.kind == PropKind.Palm && (p.pos - _pc.transform.position).sqrMagnitude < d) { d = (p.pos - _pc.transform.position).sqrMagnitude; tree = p; }
            _pc.Teleport(tree.pos + new Vector3(3f, 0.3f, 3f), Quaternion.identity);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_fx.LeavesOut, Is.GreaterThan(40)); Assert.That(_fx.LeavesFlying, Is.LessThan(_fx.LeavesOut), "some lie on the ground");
            for (int i = 0; i < 30; i++) { yield return null; Assert.That(_fx.LowestLeaf, Is.GreaterThan(0f), "none under the ground"); }

            int nearest = _fx.RestingNear(tree.pos + new Vector3(3.5f, 0f, 0f), 2.3f, out var leaf);
            for (float t = 0f; t < 10f && nearest < 0; t += Time.deltaTime) { yield return null; nearest = _fx.RestingNear(tree.pos + new Vector3(3.5f, 0f, 0f), 2.3f, out leaf); }      // the wind moves them: wait for one to settle
            Assert.That(nearest, Is.GreaterThanOrEqualTo(0), "a leaf lies clear of the trunk");
            var car = Nearest(); car.SetDriver(true); car.Body.position = leaf + new Vector3(0f, 0.3f, -7f); car.Body.rotation = Quaternion.identity; car.transform.SetPositionAndRotation(car.Body.position, Quaternion.identity);
            yield return new WaitForFixedUpdate();
            float far = 0f, passed = float.MaxValue;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                car.Body.linearVelocity = new Vector3(0f, car.Body.linearVelocity.y, 12f); yield return null;
                passed = Mathf.Min(passed, (car.transform.position - leaf).magnitude); far = Mathf.Max(far, (_fx.LeafAt(nearest) - leaf).magnitude);
            }
            Assert.That(passed, Is.LessThan(1.5f), "the car drove over it");
            Assert.That(far, Is.GreaterThan(1f), "carried away by the car");
        }
    }
}
