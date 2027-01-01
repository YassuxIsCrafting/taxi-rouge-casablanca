using NUnit.Framework;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GTA.Tests.EditMode
{
    /// <summary>The film look of the city as saved in its volume profile.</summary>
    public class GradingTests
    {
        [Test]
        public void City_HasBlueShadows_GoldLights_SunHalo_DarkEdges()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Settings/Rendering/City_VolumeProfile.asset");
            Assert.That(p.TryGet<ShadowsMidtonesHighlights>(out var tone) && tone.active && tone.shadows.overrideState && tone.highlights.overrideState);
            Assert.That(tone.shadows.value.z, Is.GreaterThan(tone.shadows.value.x * 1.3f), "blue shadows");
            Assert.That(tone.highlights.value.x, Is.GreaterThan(tone.highlights.value.z * 1.1f), "golden lights");
            Assert.That(p.TryGet<Bloom>(out var halo) && halo.active && halo.intensity.value > 0f);
            Assert.That(halo.threshold.value, Is.GreaterThanOrEqualTo(2f), "the bright sky itself must not glow: it burns the whole view towards the sun");
            Assert.That(p.TryGet<Vignette>(out var edge) && edge.active && edge.intensity.overrideState && edge.intensity.value is > 0.25f and < 0.45f, "edges darker, still readable");
        }
    }
}
