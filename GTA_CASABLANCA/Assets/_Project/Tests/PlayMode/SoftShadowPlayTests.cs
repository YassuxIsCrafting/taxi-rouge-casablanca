using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>A lone tower in a low sun, seen from above: its shadow is sharp at the foot and blurred far away, whatever the drawing size.</summary>
    public class SoftShadowPlayTests
    {
        const int W = 1280, H = 720; const float HalfHeight = 12f, MiddleX = 22f;
        int _level; readonly System.Collections.Generic.List<GameObject> _made = new();

        [SetUp] public void Keep()
        {
            _level = QualitySettings.GetQualityLevel();
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;       // no stand-in colours in the picture
#endif
        }

        [TearDown] public void Restore()
        {
            QualitySettings.SetQualityLevel(_level, true);
            foreach (var o in _made) Object.DestroyImmediate(o); _made.Clear();      // a second sun would wash out the next shadow
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = true;
#endif
        }

        // Ground brightness on a line across the shadow, x metres from the tower's axis: 0 in the shadow, 1 in the sun
        static float[] Across(Texture2D t, float x)
        {
            int px = Mathf.RoundToInt(W / 2f + (x - MiddleX) * H / (2 * HalfHeight)); var v = new float[H]; float lo = 9, hi = 0;
            for (int y = 0; y < H; y++)
            {
                for (int k = -6; k <= 6; k++) v[y] += t.GetPixel(px + k, y).grayscale / 13f;
                lo = Mathf.Min(lo, v[y]); hi = Mathf.Max(hi, v[y]);
            }
            Assert.That(hi - lo, Is.GreaterThan(0.1f), $"a shadow {x} m away");
            for (int y = 0; y < H; y++) v[y] = (v[y] - lo) / (hi - lo);
            return v;
        }

        // metres from deep shadow to full sun, mean of both sides
        static float Blur(float[] v) { int n = 0; foreach (float a in v) if (a > 0.15f && a < 0.85f) n++; return n * 0.5f * 2 * HalfHeight / H; }
        static float Width(float[] v) { int n = 0; foreach (float a in v) if (a < 0.5f) n++; return n * 2 * HalfHeight / H; }

        [UnityTest]
        public IEnumerator TowerShadow_SharpAtTheFoot_BlurredFarAway([Values(1, 2)] int quality, [Values(1f, 0.6f)] float scale)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)              // nothing left from the tests before; the runner keeps its own scene
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && !s.name.StartsWith("InitTestScene")) foreach (var o in s.GetRootGameObjects()) Object.Destroy(o);
            }
            yield return null;
            QualitySettings.SetQualityLevel(quality, true);
            Shader.SetGlobalFloat("_ShadowSoftness", 0.016f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 20; ground.GetComponent<Renderer>().material.SetFloat("_Smoothness", 0f);
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube); tower.transform.localScale = new Vector3(4, 30, 4); tower.transform.position = Vector3.up * 15;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowNearPlane = 200;
            sun.transform.rotation = Quaternion.Euler(30, 90, 0);          // from the west, 30° high
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.fieldOfView = 2 * Mathf.Atan(HalfHeight / 20f) * Mathf.Rad2Deg;
            cam.transform.SetPositionAndRotation(new Vector3(MiddleX, 20, 0), Quaternion.Euler(90, 0, 0)); cam.nearClipPlane = 1; cam.farClipPlane = 60;
            cam.clearFlags = CameraClearFlags.SolidColor;
            _made.AddRange(new[] { ground, tower, sun.gameObject, cam.gameObject });
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            yield return null;
            for (int i = 0; i < 5; i++) yield return null;                // a change of quality level rebuilds the renderer first
            var asset = UniversalRenderPipeline.asset; float own = asset.renderScale;
            asset.renderScale = scale; cam.Render(); cam.Render(); asset.renderScale = own;       // within the frame: RenderDefinition sets it back otherwise
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); RenderTexture.active = null;

            var near = Across(t, 4.5f); var far = Across(t, 38f);
            Debug.Log($"soft shadow q{quality} x{scale}: blur {Blur(near):F2} m at the foot, {Blur(far):F2} m far; width {Width(near):F2} / {Width(far):F2} m");
            cam.targetTexture = null; rt.Release(); Object.Destroy(rt); Object.Destroy(t);
            Assert.That(Width(near), Is.EqualTo(4f).Within(0.4f), "the shadow stands where the tower is");
            Assert.That(Width(far), Is.EqualTo(4f).Within(0.6f));
            Assert.That(Blur(near), Is.LessThan(0.35f), "sharp at the foot");
            Assert.That(Blur(far), Is.GreaterThan(2f * Blur(near)).And.LessThan(2f), "blurred far away");
        }
    }
}
