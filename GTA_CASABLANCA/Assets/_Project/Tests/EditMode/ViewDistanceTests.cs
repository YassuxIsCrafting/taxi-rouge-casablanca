using GTA.City;
using GTA.Core;
using NUnit.Framework;
using UnityEngine;

namespace GTA.Tests
{
    public class ViewDistanceTests
    {
        [TearDown] public void Restore() => GameSettings.OverrideView(-1);

        [Test]
        public void Levels_GoFurtherAndFurther()
        {
            CollectionAssert.AreEqual(new[] { "Nul", "Moyen", "Bien", "Épique" }, GameSettings.ViewNames);
            float last = 0f;
            for (int i = 0; i < 4; i++) { GameSettings.OverrideView(i); Assert.That(GameSettings.ViewMeters, Is.GreaterThan(last)); last = GameSettings.ViewMeters; }
        }

        [Test]
        public void Definition_NeverDrawsMoreThanTheWindow()
        {
            Assert.That(RenderDefinition.Scale(1080, 1080), Is.EqualTo(1f)); Assert.That(RenderDefinition.Scale(1080, 720), Is.EqualTo(1f));
            Assert.That(RenderDefinition.Scale(0, 2160), Is.EqualTo(1f)); Assert.That(RenderDefinition.Scale(1080, 2160), Is.EqualTo(0.5f));
        }

        [Test]
        public void OnlyWhatThePlayerSees_IsWanted()
        {
            static bool W(float x, float z, float view) => CityDetailStreamer.Wants(Vector3.zero, Vector3.forward, 45f, new Bounds(new Vector3(x, 10f, z), new Vector3(100f, 20f, 100f)), view);
            Assert.That(W(0f, 300f, 450f), "in front");
            Assert.That(W(0f, -300f, 450f), Is.False, "behind");
            Assert.That(W(0f, -100f, 450f), "just behind: shadows, turning back");
            Assert.That(W(0f, 300f, 120f), Is.False, "too far for this level");
            Assert.That(W(300f, 0f, 450f), Is.False, "beside");
        }
    }
}
