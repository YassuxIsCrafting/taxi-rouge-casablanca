using System;
using GTA.City;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GTA.Tests
{
    /// <summary>Windows are cut into the walls: set back, closed on every side, facing the right way, in front of the distant city.</summary>
    public class FacadeReliefTests
    {
        [Test]
        public void EveryStyle_HasOpeningsInsideItsPanels()
        {
            foreach (FacadeStyle s in Enum.GetValues(typeof(FacadeStyle)))
            {
                int n = 0;
                for (int row = 0; row < 2; row++) for (int col = 0; col < 4; col++)
                {
                    var o = FacadeAtlas.Opening(s, col, row, out float depth);
                    if (depth == 0f) continue;
                    n++;
                    Assert.That(depth, Is.InRange(0.1f, FacadeAtlas.MaxDepth), $"{s} {row} {col}");
                    Assert.That(o.xMin > 0f && o.yMin > 0f && o.xMax < 1f && o.yMax < 1f && o.width > 0f && o.height > 0f, $"{s} {row} {col}: {o}");
                }
                Assert.That(n, Is.GreaterThanOrEqualTo(4), s.ToString());
            }
        }

        [Test]
        public void StreetOcclusion_DarkensAlleys_NotTheSquare()
        {
            var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/_Project/Settings/World/CityConfig.asset");
            Assert.That(cfg.skyMap, Is.Not.Null);
            var L = CityRuntime.GetLayout(cfg.seed);
            var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes(UnityEditor.AssetDatabase.GetAssetPath(cfg.skyMap)));
            Color At(float x, float z) => t.GetPixelBilinear((x - L.bounds.x0) / L.bounds.W, (z - L.bounds.z0) / L.bounds.D);
            Assert.That(At(L.placeCenter.x, L.placeCenter.z).r, Is.GreaterThan(0.85f), "the great square sees the sky");
            float sum = 0f; int n = 0;
            foreach (var b in L.buildings)
            {
                if (b.floors < 5 || (b.streetSides & 1) == 0) continue;
                var c = At(b.rect.Center.x, b.rect.z0 - 1.5f); sum += c.r; n++;
                if (n == 200) break;
            }
            Assert.That(n, Is.GreaterThan(50)); Assert.That(sum / n, Is.LessThan(0.75f), "the foot of tall buildings does not");
            Object.DestroyImmediate(t);
        }

        [Test]
        public void Opening_IsClosedAndFacesTheStreet()
        {
            var mat = new Material(Shader.Find("GTA/Weathered")); var root = new GameObject("root");
            var sink = new MeshSink();
            var open = Rect.MinMaxRect(.3f, .2f, .7f, .8f);
            sink.Opening(mat, new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(3, 3, 0), new Vector3(0, 3, 0), new Rect(0, 0, 1, 1), open, .25f, new Rect(0, 0, 1, 1));
            sink.Emit(root.transform, "t", 0, false, false);
            var mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
            var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
            Assert.That(mesh.bounds.size.magnitude, Is.GreaterThan(1f), "a mesh without bounds is never drawn");
            float darkest = 1f, lightest = 0f; foreach (var k in mesh.colors) { darkest = Mathf.Min(darkest, k.r); lightest = Mathf.Max(lightest, k.r); }
            Assert.That(lightest, Is.EqualTo(1f).Within(0.01f), "the wall is open"); Assert.That(darkest, Is.LessThan(0.6f), "the recess is dark");
            float front = 0f; var centre = new Vector3(1.5f, 1.5f, 0f);
            for (int i = 0; i < t.Length; i += 3)
            {
                var c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.That(Vector3.Dot(c.normalized, n[t[i]]), Is.GreaterThan(0.99f), "winding follows the normal");
                if (n[t[i]].z < -0.9f) front += c.magnitude * 0.5f;
                else Assert.That(Vector3.Dot(centre - v[t[i]], n[t[i]]), Is.GreaterThan(0f), "reveals face into the opening");
            }
            Assert.That(front, Is.EqualTo(9f).Within(0.001f), "wall and window together cover the panel, no hole");
            Assert.That(mesh.bounds.max.z, Is.EqualTo(.25f).Within(0.001f)); Assert.That(mesh.bounds.min.z, Is.EqualTo(0f).Within(0.001f));
            Object.DestroyImmediate(mesh); Object.DestroyImmediate(root); Object.DestroyImmediate(mat);
        }
    }
}
