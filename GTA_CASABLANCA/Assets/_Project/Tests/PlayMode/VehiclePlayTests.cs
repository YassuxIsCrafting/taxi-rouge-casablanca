using System.Collections;
using GTA.Core;
using GTA.Player;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>Vehicle_Test: the player gets into the taxi, drives, brakes, steers, crashes and gets out.</summary>
    public class VehiclePlayTests
    {
        PlayerCharacterController _pc;
        PlayerVehicleInteraction _pvi;
        VehicleController _car;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.VehicleTest, LoadSceneMode.Single);
            _pc = Object.FindAnyObjectByType<PlayerCharacterController>();
            _pvi = _pc.GetComponent<PlayerVehicleInteraction>();
            _car = Object.FindAnyObjectByType<VehicleController>();
            Assert.That(_pvi, Is.Not.Null, "PlayerVehicleInteraction missing on the player");
            Assert.That(_car, Is.Not.Null, "taxi missing from Vehicle_Test");
            for (int i = 0; i < 60 && !_pc.IsGrounded; i++) yield return null;
            // walk up to the driver's door
            _pc.Teleport(_car.transform.TransformPoint(new Vector3(-1.6f, 0.1f, 0.3f)), _car.transform.rotation);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator GetIn()
        {
            var v = _pvi.FindNearestVehicle();
            Assert.That(v, Is.SameAs(_car), "the taxi should be in reach of the door");
            _pvi.EnterVehicle(v);
            yield return new WaitForFixedUpdate();
            Assert.That(_pc.IsInVehicle && _pvi.IsDriving && _car.HasDriver);
            Assert.That(_car.IsParked, Is.False, "the car must wake up when driven");
        }

        IEnumerator Drive(Vector2 input, float seconds, bool handbrake = false)
        {
            _pvi.DriveOverride = input; _pvi.HandbrakeOverride = handbrake;
            yield return new WaitForSeconds(seconds);
        }

        [UnityTest]
        public IEnumerator EnterAccelerateBrakeExit()
        {
            yield return GetIn();
            yield return Drive(new Vector2(0f, 1f), 6f);
            Assert.That(_car.ForwardSpeed, Is.GreaterThan(20f), "0 to >72 km/h in 6 s");
            Assert.That(_car.transform.up.y, Is.GreaterThan(0.95f), "stays level");
            Assert.That(_car.GroundedWheels, Is.EqualTo(4));
            yield return Drive(new Vector2(0f, -1f), 2.5f);
            Assert.That(Mathf.Abs(_car.ForwardSpeed), Is.LessThan(3f), "brakes stop the car");
            yield return Drive(Vector2.zero, 1.5f);
            _pvi.ExitVehicle();
            yield return new WaitForSeconds(0.6f);
            Assert.That(_pc.IsInVehicle, Is.False);
            Assert.That(_pc.IsGrounded, "on foot again, on the ground");
            Assert.That(Vector3.Distance(_pc.transform.position, _car.transform.position), Is.InRange(1f, 4f), "next to the car");
            yield return new WaitForSeconds(2.5f);
            Assert.That(_car.IsParked, "abandoned car goes back to sleep");
        }

        [UnityTest]
        public IEnumerator Steering_TurnsTheCar_AndReverseWorks()
        {
            yield return GetIn();
            float yaw0 = _car.transform.eulerAngles.y;
            yield return Drive(new Vector2(1f, 0.7f), 3f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw0, _car.transform.eulerAngles.y)), Is.GreaterThan(60f), "turns right");
            yield return Drive(new Vector2(0f, -1f), 4f);
            Assert.That(_car.ForwardSpeed, Is.LessThan(-2f), "reverses after stopping");
        }

        [UnityTest]
        public IEnumerator Handbrake_MakesTheRearSlide()
        {
            yield return GetIn();
            yield return Drive(new Vector2(0f, 1f), 4f);
            float yawRate(Rigidbody rb) => Mathf.Abs(rb.angularVelocity.y);
            yield return Drive(new Vector2(1f, 0f), 0.6f);
            float normal = yawRate(_car.Body);
            yield return Drive(new Vector2(0f, 0f), 2f, true);
            yield return Drive(new Vector2(0f, 1f), 4f);
            yield return Drive(new Vector2(1f, 0f), 0.6f, true);
            float sliding = yawRate(_car.Body);
            Assert.That(sliding, Is.GreaterThan(normal * 1.2f), $"handbrake turn rotates faster ({sliding:F2} vs {normal:F2} rad/s)");
            Assert.That(_car.transform.up.y, Is.GreaterThan(0.7f), "does not roll over");
        }

        [UnityTest]
        public IEnumerator Wheels_RollWithTheRoad_Steer_AndLock()
        {
            var w = _car.GetComponent<VehicleWheels>();
            Assert.That(w, Is.Not.Null); Assert.That(w.Count, Is.EqualTo(4), "the taxi has four wheels of its own");
            yield return GetIn();
            // pushed at walking pace: the angle is the distance covered divided by the radius
            _pvi.DriveOverride = Vector2.zero;
            yield return new WaitForSeconds(1f);
            float from = w.Spin(0), way = 0f; var last = _car.transform.position; float until = Time.time + 2f;
            while (Time.time < until)
            {
                _car.Body.linearVelocity = _car.transform.forward * 1f; yield return new WaitForEndOfFrame();
                way += Vector3.Dot(_car.transform.position - last, _car.transform.forward); last = _car.transform.position;
            }
            Assert.That(way, Is.GreaterThan(1f));
            Assert.That(w.Spin(0) - from, Is.EqualTo(way / w.Radius(0) * Mathf.Rad2Deg).Within(8f), "a wheel rolls without slipping");
            // the hub stays in its place, the front wheels turn towards the curve, the rear ones do not
            var hub = _car.transform.InverseTransformPoint(w.Get(0).position);
            Assert.That(hub.y, Is.EqualTo(w.Radius(0)).Within(.1f)); Assert.That(hub.x, Is.LessThan(-.6f)); Assert.That(hub.z, Is.GreaterThan(1f));
            yield return Drive(new Vector2(1f, .3f), 1f);
            Assert.That(w.SteerAngle, Is.GreaterThan(15f), "right");
            Assert.That(Axle(0), Is.EqualTo(w.SteerAngle).Within(2f)); Assert.That(Axle(2), Is.EqualTo(0f).Within(1f));
            yield return Drive(new Vector2(0f, 1f), 3f);
            _pvi.DriveOverride = Vector2.zero; _pvi.HandbrakeOverride = true;
            yield return new WaitForSeconds(.1f);
            float rear = w.Spin(2), front = w.Spin(0);
            yield return new WaitForSeconds(.3f);
            Assert.That(w.Spin(2), Is.EqualTo(rear), "the handbrake holds the rear wheels"); Assert.That(w.Spin(0), Is.GreaterThan(front + 30f));

            // yaw of a wheel's axle in the car (an axle has no side: folded to +-90)
            float Axle(int i)
            {
                var a = _car.transform.InverseTransformDirection(w.Get(i).right); float d = -Mathf.Atan2(a.z, a.x) * Mathf.Rad2Deg;
                return d > 90f ? d - 180f : d < -90f ? d + 180f : d;
            }
        }

        [UnityTest]
        public IEnumerator Camera_FollowsTheCar()
        {
            yield return GetIn();
            yield return Drive(new Vector2(0f, 1f), 3f);
            float d = Vector3.Distance(Camera.main.transform.position, _car.transform.position);
            Assert.That(d, Is.InRange(3f, 12f), "driving camera close behind the car");
            Vector3 toCar = (_car.transform.position - Camera.main.transform.position).normalized;
            Assert.That(Vector3.Dot(toCar, _car.transform.forward), Is.GreaterThan(0.3f), "camera behind the car");
        }

        [UnityTest]
        public IEnumerator Crash_IntoWall_StopsWithoutTunnelling()
        {
            yield return GetIn();
            var wall = GameObject.Find("TEST_WallA");
            Assert.That(wall, Is.Not.Null);
            var target = wall.transform.position - new Vector3(0f, wall.transform.position.y, 0f);
            // aim at the wall and floor it
            Vector3 dir = (target - _car.transform.position); dir.y = 0f;
            _car.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _car.Body.rotation = _car.transform.rotation;
            yield return Drive(new Vector2(0f, 1f), 10f);
            float wallZ = wall.transform.position.z;
            Assert.That(_car.transform.position.z, Is.LessThan(wallZ + 0.5f), "did not pass through the wall");
            Assert.That(_car.Speed, Is.LessThan(8f), "the wall stops the car");
        }
    }
}
