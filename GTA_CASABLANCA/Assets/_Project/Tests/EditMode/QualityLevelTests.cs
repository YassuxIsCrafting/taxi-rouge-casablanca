using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTA.Tests
{
    /// <summary>The three levels offered in the options exist on Windows and really differ.</summary>
    public class QualityLevelTests
    {
        [Test]
        public void Windows_HasBasMoyenUltra()
        {
            CollectionAssert.AreEqual(new[] { "Bas", "Moyen", "Ultra" }, QualitySettings.names);
            var pipelines = new System.Collections.Generic.HashSet<RenderPipelineAsset>();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(QualitySettings.IsPlatformIncluded("Standalone", i), "level " + i + " is kept in the Windows build");
                pipelines.Add(QualitySettings.GetRenderPipelineAssetAt(i));
            }
            Assert.That(pipelines.Count, Is.EqualTo(3));
        }
    }
}
