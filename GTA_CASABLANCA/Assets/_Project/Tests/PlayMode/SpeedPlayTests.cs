using System.Collections;
using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using GTA.Player;
using GTA.Traffic;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>The race cars, and the motion blur of the high speeds measured on pictures of a striped wall passing by.</summary>
    public class SpeedPlayTests
    {
        readonly List<Object> _made = new(); int _level; Camera _cam; RenderTexture _rt;
        const int W = 640, H = 360;

        [SetUp] public void Keep() => _level = QualitySettings.GetQualityLevel();
        [TearDown] public void Restore()
        {
            VehicleController.Player = null; QualitySettings.SetQualityLevel(_level, true); if (_cam != null) _cam.targetTexture = null;
            foreach (var o in _made) Object.DestroyImmediate(o); _made.Clear();
        }

        [UnityTest]
        public IEnumerator RaceCars_WaitByTheStart_AndNeverDriveInTheTraffic()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single); yield return new WaitForSeconds(1f);
            var player = GameObject.FindGameObjectWithTag("Player").transform; var host = GameObject.Find("Race Cars");
            Assert.That(host, Is.Not.Null); var cars = host.GetComponentsInChildren<VehicleController>(); Assert.That(cars.Length, Is.EqualTo(3));
            foreach (var c in cars)
            {
                Assert.That(Vector3.Distance(c.transform.position, player.position), Is.LessThan(30f), c.name + ": near the start");
                Assert.That(c.transform.position.y, Is.InRange(-0.1f, 0.15f), c.name + ": on the road");
            }
            Object.FindAnyObjectByType<TrafficManager>().enabled = false;
            foreach (var c in cars)                                          // the last ones first stay parked while this one leaves
            {
                var from = c.transform.position; var others = System.Array.FindAll(cars, o => o != c); var where = System.Array.ConvertAll(others, o => o.transform.position);
                c.SetDriver(true); float top = 0f;
                for (float t = 0f; t < 1.6f; t += Time.deltaTime) { c.SetInputs(1f, 0f, 0f, false); yield return null; top = Mathf.Max(top, c.Speed); }
                Assert.That(Vector3.Distance(c.transform.position, from), Is.GreaterThan(7f), c.name + ": drives straight out"); Assert.That(c.Speed, Is.GreaterThan(top * 0.8f), c.name + ": hit nothing");
                c.SetInputs(0f, 0f, 1f, true); c.gameObject.SetActive(false); yield return null;
                for (int i = 0; i < others.Length; i++) Assert.That(Vector3.Distance(others[i].transform.position, where[i]), Is.LessThan(0.2f), "the others were not touched");
            }
            var config = Object.FindAnyObjectByType<TrafficManager>().config; var rng = new System.Random(5); int parked = 0;
            for (int i = 0; i < 4000; i++)
            {
                Assert.That(config.PickCar(rng, false, 8f).traffic, "no race car in the traffic");
                if (!config.PickCar(rng, true, 8f).traffic) parked++;
            }
            Assert.That(parked, Is.InRange(40, 600), "rare among the parked cars");
        }

        [UnityTest]
        public IEnumerator RaceCar_Passes200_TurnsWithoutSpinning_AndAWallStopsIt([Values("Lynx", "Vortex", "Hyper")] string model)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            var prefab = System.Array.Find(Object.FindAnyObjectByType<TrafficManager>().config.cars, c => c.prefab.name == model).prefab;
            yield return Clear();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.localScale = new Vector3(3000, 1, 3000); ground.transform.position = Vector3.down * 0.5f; _made.Add(ground);
            var go = Object.Instantiate(prefab, new Vector3(0, 0.05f, -1400), Quaternion.identity); _made.Add(go); var car = go.GetComponent<VehicleController>();
            yield return new WaitForFixedUpdate(); car.SetDriver(true); car.SetInputs(1f, 0f, 0f, false);
            yield return new WaitForSeconds(11f);
            float top = car.ForwardSpeed * 3.6f; Assert.That(top, Is.GreaterThan(200f), "km/h after 11 s");
            float yaw = car.transform.eulerAngles.y; car.SetInputs(1f, 1f, 0f, false); yield return new WaitForSeconds(1f);
            float turned = Mathf.DeltaAngle(yaw, car.transform.eulerAngles.y), slip = Vector3.Angle(car.Body.linearVelocity, car.transform.forward);
            Debug.Log($"[speed] {model}: {top:F0} km/h, turned {turned:F0} degrees in 1 s at full lock, slip {slip:F0}, up {car.transform.up.y:F2}");
            Assert.That(turned, Is.GreaterThan(6f), "still steers"); Assert.That(slip, Is.LessThan(25f), "does not spin"); Assert.That(car.transform.up.y, Is.GreaterThan(0.95f));
            // a thin wall across the way, at full speed
            car.SetInputs(1f, 0f, 0f, false); var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); _made.Add(wall); var fwd = car.transform.forward; fwd.y = 0; fwd.Normalize();
            var at = car.transform.position + fwd * 40f; wall.transform.SetPositionAndRotation(at + Vector3.up * 3f, Quaternion.LookRotation(fwd)); wall.transform.localScale = new Vector3(80, 8, 0.4f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(Vector3.Dot(car.transform.position - at, fwd), Is.LessThan(0.5f), "did not go through the wall");
        }

        IEnumerator Clear()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && !s.name.StartsWith("InitTestScene")) foreach (var o in s.GetRootGameObjects()) Object.Destroy(o);
            }
            yield return null;
        }

        float[,] Picture()
        {
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); RenderTexture.active = _rt; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); RenderTexture.active = null;
            var v = new float[W, H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) v[x, y] = t.GetPixel(x, y).grayscale; Object.Destroy(t); return v;
        }
        static float Contrast(float[,] p, int x0, int x1, int y0, int y1) { float s = 0; int n = 0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { s += Mathf.Abs(p[x + 1, y] - p[x, y]); n++; } return s / n; }

        [UnityTest]
        public IEnumerator Blur_SmearsTheWall_KeepsTheCarSharp_AndOnlyAtHighSpeed([Values(0, 1, 2)] int quality)
        {
            yield return Clear(); QualitySettings.SetQualityLevel(quality, true);
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            var white = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.white }; var black = new Material(white) { color = Color.black }; _made.Add(white); _made.Add(black);
            for (int i = -60; i < 260; i++) { var b = GameObject.CreatePrimitive(PrimitiveType.Cube); _made.Add(b); b.transform.position = new Vector3(i * 0.5f, 5, 12); b.transform.localScale = new Vector3(0.5f, 20, 1); b.GetComponent<Renderer>().sharedMaterial = (i & 1) == 0 ? white : black; }
            // a striped "car" moving with the camera
            var car = new GameObject("Car", typeof(Rigidbody), typeof(VehicleController)); _made.Add(car); car.GetComponent<Rigidbody>().isKinematic = true; car.GetComponent<VehicleController>().enabled = false;
            for (int i = 0; i < 8; i++) { var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.transform.SetParent(car.transform, false); b.transform.localPosition = new Vector3(-0.7f + i * 0.2f, 1, 0); b.transform.localScale = new Vector3(0.2f, 1.4f, 1); b.GetComponent<Renderer>().sharedMaterial = (i & 1) == 0 ? white : black; }
            _cam = new GameObject("Camera").AddComponent<Camera>(); _made.Add(_cam.gameObject); _cam.fieldOfView = 50; _rt = new RenderTexture(W, H, 24); _made.Add(_rt); _cam.targetTexture = _rt;
            VehicleController.Player = car.GetComponent<VehicleController>();
            var wall = new float[3]; var body = new float[3]; var amount = new float[3]; float[] speeds = { 0f, 15f, 60f };
            Time.captureDeltaTime = 1f / 30f;                     // the trail depends on the images per second: always the same here
            for (int k = 0; k < 3; k++)
            {
                float x = 0;
                for (int i = 0; i < 30; i++) { yield return null; x += speeds[k] * Mathf.Min(Time.deltaTime, 0.1f); car.transform.position = new Vector3(x, 0, 0); _cam.transform.position = new Vector3(x, 1, -6); }
                yield return new WaitForEndOfFrame(); var p = Picture(); amount[k] = SpeedBlur.Amount; wall[k] = Contrast(p, 30, 180, 60, 300); body[k] = Contrast(p, W / 2 - 40, W / 2 + 40, 150, 210);
            }
            Time.captureDeltaTime = 0f;
            Debug.Log($"[speed] q{quality}: blur {amount[0]:F2} {amount[1]:F2} {amount[2]:F2}, wall {wall[0]:F3} {wall[1]:F3} {wall[2]:F3}, car {body[0]:F3} {body[1]:F3} {body[2]:F3}");
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = true;
#endif
            Assert.That(amount[0], Is.EqualTo(0f)); Assert.That(amount[1], Is.EqualTo(0f), "nothing at town speed"); Assert.That(amount[2], Is.GreaterThan(0.9f));
            Assert.That(wall[0], Is.GreaterThan(0.01f)); Assert.That(wall[1], Is.EqualTo(wall[0]).Within(wall[0] * 0.3f)); Assert.That(wall[2], Is.LessThan(wall[0] * 0.5f), "the wall runs");
            Assert.That(body[2], Is.EqualTo(body[0]).Within(body[0] * 0.1f), "the car stays sharp");
        }
    }
}
