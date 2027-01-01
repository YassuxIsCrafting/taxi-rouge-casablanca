using GTA.City;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GTA.Tests.EditMode
{
    /// <summary>The HDR sky series: the sun's course, and the light each panorama gives.</summary>
    public class SkyCycleTests
    {
        const string Dir = "Assets/_Project/Art/Sky/";
        static SkyCycle Load() => SkyCycle.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "SkyCycle.json").text);

        [Test]
        public void Panoramas_OneHdrSlicePerKey()
        {
            var c = Load(); var t = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Dir + "SkyCycle.exr");
            Assert.That(t, Is.Not.Null); Assert.That(t.depth, Is.EqualTo(c.keys.Length)); Assert.That(t.format, Is.EqualTo(TextureFormat.RGBAHalf));
            for (int i = 0; i < c.keys.Length; i++)
            {
                Assert.That(c.keys[i].sky.Length, Is.EqualTo(c.width * c.height * 3));
                if (i > 0) Assert.That(c.keys[i].elevation, Is.GreaterThan(c.keys[i - 1].elevation));
            }
        }

        [Test]
        public void Sun_RisesEast_SouthAtNoon_SetsWest()
        {
            Assert.That(SkyCycle.SunDirection(7f).x, Is.GreaterThan(0.8f)); Assert.That(SkyCycle.SunDirection(17f).x, Is.LessThan(-0.8f));
            Assert.That(SkyCycle.SunDirection(12f).z, Is.LessThan(-0.5f)); Assert.That(SkyCycle.Elevation(SkyCycle.SunDirection(12f)), Is.EqualTo(51.5f).Within(0.5f));
            Assert.That(SkyCycle.SunDirection(5f).y, Is.LessThan(0f)); Assert.That(SkyCycle.SunDirection(19f).y, Is.LessThan(0f));
        }

        [Test]
        public void Ambient_IsTheSkysOwnLight()
        {
            var c = Load();
            foreach (var k in c.keys) for (int i = 0; i < k.sky.Length; i++) k.sky[i] = 1f;
            var even = c.Ambient(SkyCycle.SunDirection(10f));
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.forward }) Assert.That(SkyCycle.Evaluate(even, n).g, Is.EqualTo(1f).Within(0.02f), n.ToString());

            c = Load(); float At(float h) => SkyCycle.Evaluate(c.Ambient(SkyCycle.SunDirection(h)), Vector3.up).grayscale;
            Assert.That(At(12f), Is.GreaterThan(At(18f))); Assert.That(At(18f), Is.GreaterThan(At(23f))); Assert.That(At(23f), Is.GreaterThan(0.02f), "never pitch dark");
            var west = c.Ambient(SkyCycle.SunDirection(17.5f));
            Assert.That(SkyCycle.Evaluate(west, Vector3.left).r, Is.GreaterThan(SkyCycle.Evaluate(west, Vector3.right).r * 1.3f), "at sunset the light comes from the west");
        }

        [Test]
        public void Light_HasNoJumpThroughTheDay()
        {
            var c = Load(); Color a = c.Sun(SkyCycle.Elevation(SkyCycle.SunDirection(0f)));
            for (float h = 0.02f; h <= 24f; h += 0.02f)
            {
                float e = SkyCycle.Elevation(SkyCycle.SunDirection(h)); Color b = c.Sun(e);
                Assert.That(Mathf.Abs(b.r - a.r), Is.LessThan(0.5f), "hour " + h); a = b;
                if (Mathf.Abs(e + 2f) < 0.3f) Assert.That(b.r + c.Moon(e).r, Is.LessThan(0.1f), "dark when sun and moon swap");
            }
        }
    }
}
