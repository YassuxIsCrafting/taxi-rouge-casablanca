using System.Collections.Generic;
using GTA.City;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GTA.Tests
{
    /// <summary>No wall, floor, piece of street furniture or car of a single flat colour.</summary>
    public class WeatheredSurfaceTests
    {
        [Test]
        public void EveryCitySurface_IsVariedByNoise()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>("Assets/_Project/Settings/World/CityConfig.asset");
            var mats = new List<Material> { cfg.asphalt, cfg.sidewalk, cfg.concrete, cfg.kerb, cfg.grass, cfg.cobbles, cfg.sand, cfg.plaza, cfg.docks, cfg.marking, cfg.roof, cfg.wall, cfg.skyline, cfg.distantGround, cfg.distantRoad };
            foreach (var f in cfg.facades) mats.AddRange(f.tints);
            foreach (var p in cfg.props) mats.AddRange(p.materials);
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project/Art/Vehicles/Civilian/Materials" })) mats.Add(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)));
            Assert.That(mats.Count, Is.GreaterThan(50));
            foreach (var m in mats)
            {
                Assert.That(m.shader.name, Is.EqualTo("GTA/Weathered"), m.name);
                Assert.That(m.GetTexture("_SurfaceNoise"), Is.Not.Null, m.name);
                Assert.That(System.Array.FindAll(m.shaderKeywords, k => k.StartsWith("_SURF_")).Length, Is.EqualTo(1), m.name + ": one kind of surface");
            }
        }

        [Test]
        public void EachMaterial_HasItsOwnRoughness()
        {
            static float Smooth(string p) => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/" + p + ".mat").GetFloat("_Smoothness");
            float glass = Smooth("Vehicles/Civilian/Materials/Car_Glass"), paint = Smooth("Vehicles/Civilian/Materials/Paint_Red"), tyre = Smooth("Vehicles/Civilian/Materials/Car_Tyre");
            Assert.That(glass, Is.GreaterThan(0.95f)); Assert.That(paint, Is.InRange(0.8f, 0.92f)); Assert.That(tyre, Is.LessThan(0.2f));
            foreach (var look in new[] { "Brown", "Tan", "Black" })
                Assert.That(Smooth("Props/Luggage/Leather_" + look), Is.InRange(0.45f, 0.65f), "leather is satin");
            foreach (var style in new[] { "ArtDeco", "Medina", "Modern", "Residential" })
            {
                var tex = new Texture2D(2, 2);
                tex.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Project/Art/City/Textures/Facades/{style}_Mask.png"));
                int panes = 0, walls = 0;
                foreach (var c in tex.GetPixels32())
                {
                    if (c.r > 100) { panes++; Assert.That(c.a, Is.GreaterThan(235), style + ": glass shines"); }
                    else if (c.g > 200) { walls++; Assert.That(c.a, Is.LessThan(40), style + ": walls are matt"); }
                }
                Assert.That(panes, Is.GreaterThan(1000), style); Assert.That(walls, Is.GreaterThan(10000), style);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void SurfaceNoise_VariesAtEveryScale()
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(System.IO.File.ReadAllBytes("Assets/_Project/Art/Shaders/SurfaceNoise.png"));
            var px = t.GetPixels(); int n = t.width;
            foreach (int step in new[] { 2, 16, 64 })        // fine, medium, large
            {
                float sum = 0f; int k = 0;
                for (int y = 0; y < n; y += 8) for (int x = 0; x < n; x += 8, k++) sum += Mathf.Abs(px[y * n + x].r - px[y * n + (x + step) % n].r);
                Assert.That(sum / k, Is.GreaterThan(0.015f), $"over {step} pixels");
            }
            Object.DestroyImmediate(t);
        }
    }
}
