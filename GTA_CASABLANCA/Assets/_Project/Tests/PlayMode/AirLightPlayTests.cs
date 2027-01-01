using System.Collections;
using System.Collections.Generic;
using GTA.City;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>Light in the air, measured on pictures of an empty scene with and without it.</summary>
    public class AirLightPlayTests
    {
        const int W = 640, H = 360; int _level; readonly List<Object> _made = new(); Camera _cam; RenderTexture _rt;

        [UnitySetUp]
        public IEnumerator Empty()
        {
            _level = QualitySettings.GetQualityLevel();
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && !s.name.StartsWith("InitTestScene")) foreach (var o in s.GetRootGameObjects()) Object.Destroy(o);
            }
            yield return null;
            // 24 m high picture at the plane z = 0, seen from 40 m
            _cam = new GameObject("Camera").AddComponent<Camera>(); _cam.transform.position = new Vector3(0, 12, -40); _cam.fieldOfView = 2 * Mathf.Atan(12f / 40f) * Mathf.Rad2Deg;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black; _cam.farClipPlane = 300;
            _rt = new RenderTexture(W, H, 24); _cam.targetTexture = _rt; _made.Add(_cam.gameObject); _made.Add(_rt); AirLight.ClearBeams(); AirLight.Sun = Color.clear;
        }

        [TearDown] public void Restore()
        {
            AirLight.ClearBeams(); AirLight.Sun = Color.clear; QualitySettings.SetQualityLevel(_level, true); _cam.targetTexture = null;
            foreach (var o in _made) Object.DestroyImmediate(o); _made.Clear();
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = true;
#endif
        }

        GameObject Box(Vector3 at, Vector3 size) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = at; g.transform.localScale = size; _made.Add(g); return g; }

        float[,] Picture(float scale)
        {
            var asset = UniversalRenderPipeline.asset; float own = asset.renderScale; asset.renderScale = scale; _cam.Render(); _cam.Render(); asset.renderScale = own;
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); RenderTexture.active = _rt; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); RenderTexture.active = null;
            var v = new float[W, H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) v[x, y] = t.GetPixel(x, y).linear.grayscale; Object.Destroy(t); return v;
        }

        // mean light added around a place of the plane z = 0
        static float Added(float[,] on, float[,] off, float x, float y)
        {
            int px = Mathf.RoundToInt(W / 2f + x * H / 24f), py = Mathf.RoundToInt(y * H / 24f); float sum = 0;
            for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) sum += on[px + i, py + j] - off[px + i, py + j];
            return sum / 121f;
        }

        [UnityTest]
        public IEnumerator Sun_LightsTheAir_ExceptBehindAWall([Values(0, 1, 2)] int quality, [Values(1f, 0.6f)] float scale)
        {
            QualitySettings.SetQualityLevel(quality, true);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(20, 90, 0); _made.Add(sun.gameObject);
            Box(new Vector3(-20, -40, 0), new Vector3(4, 118, 500));         // top at 19 m: shade under a line falling 20 degrees from there, the eye just inside
            for (int i = 0; i < 6; i++) yield return null;
            var off = Picture(scale); AirLight.Sun = Color.white * 0.02f; var on = Picture(scale);
            float above = 0, under = 0; for (int i = 0; i < 5; i++) { above += Added(on, off, -14 + i * 7, 21) / 5; under += Added(on, off, -14 + i * 5, 3) / 5; }
            Debug.Log($"air q{quality} x{scale}: {above:F3} in the sun, {under:F3} in the shade");
            Assert.That(above, Is.GreaterThan(0.05f), "the air shines"); Assert.That(under, Is.LessThan(above * 0.35f), "the wall cuts the light");
        }

        [UnityTest]
        public IEnumerator Beam_StartsAtTheLamp_Widens_AndHidesBehindThings([Values(0, 1, 2)] int quality)
        {
            QualitySettings.SetQualityLevel(quality, true);
            Box(new Vector3(6, 12, -5), new Vector3(2, 10, 1));             // between the eye and the beam
            for (int i = 0; i < 6; i++) yield return null;
            var off = Picture(1f); AirLight.AddBeam(new Vector3(-10, 12, 0), Vector3.right, Color.white); var on = Picture(1f);
            float near = Added(on, off, -7, 12), behind = Added(on, off, -13, 12), hidden = Added(on, off, 7, 12), beside = Added(on, off, 2, 12);
            int Wide(float x) { int px = Mathf.RoundToInt(W / 2f + x * H / 24f), n = 0; float top = 0; for (int y = 0; y < H; y++) top = Mathf.Max(top, on[px, y] - off[px, y]); for (int y = 0; y < H; y++) if (on[px, y] - off[px, y] > top * 0.3f) n++; return n; }
            Debug.Log($"beam q{quality}: near {near:F3}, behind the lamp {behind:F3}, hidden {hidden:F3}, beside {beside:F3}, width {Wide(-8)} then {Wide(1)} px");
            Assert.That(near, Is.GreaterThan(0.1f)); Assert.That(behind, Is.LessThan(near * 0.1f), "nothing behind the lamp"); Assert.That(hidden, Is.LessThan(beside * 0.25f), "hidden by what stands in front");
            Assert.That(Wide(1), Is.GreaterThan(Wide(-8) * 1.5f), "a cone");
        }
    }
}
