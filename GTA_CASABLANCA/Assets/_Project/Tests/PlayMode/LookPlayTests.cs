using System.Collections;
using GTA.City;
using GTA.Core;
using GTA.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>City_Main: sky and street reflections, and what the three quality levels change.</summary>
    public class LookPlayTests
    {
        int _level;
        [SetUp] public void Keep() => _level = QualitySettings.GetQualityLevel();
        [TearDown] public void Restore() { QualitySettings.SetQualityLevel(_level, true); GameSettings.OverrideDefinition(-1); }

        [UnityTest]
        public IEnumerator Definition_LimitsTheLinesDrawn_AtEveryQuality()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            for (int q = 0; q < 3; q++)
            {
                QualitySettings.SetQualityLevel(q, true);
                GameSettings.OverrideDefinition(3); yield return null; yield return null;
                int all = RenderDefinition.Drawn.y;
                Assert.That(all, Is.EqualTo(Screen.height * (q == 0 ? 0.8f : 1f)).Within(1.5f), "every pixel, but for Bas");
                GameSettings.OverrideDefinition(0); yield return null; yield return null;
                Assert.That(RenderDefinition.Drawn.y, Is.EqualTo(all * RenderDefinition.Scale(720, Screen.height)).Within(1.5f));
            }
        }

        [UnityTest]
        public IEnumerator Reflections_FollowTheQualityLevel()
        {
            QualitySettings.SetQualityLevel(1, true);
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            var look = Object.FindAnyObjectByType<CityReflections>();
            Assert.That(look, Is.Not.Null);
            for (float t = 0f; t < 15f && look.Redraws == 0; t += 0.25f) yield return new WaitForSeconds(0.25f);
            Assert.That(look.SkyTexture, Is.Not.Null, "sky picture");
            Assert.That(RenderSettings.customReflectionTexture, Is.EqualTo(look.SkyTexture), "the sky is what everything reflects by default");
            Assert.That(look.StreetOn && look.Redraws > 0, "Moyen: the street is reflected");
            QualitySettings.SetQualityLevel(0, true); yield return null; yield return null;
            Assert.That(look.StreetOn, Is.False, "Bas: the sky only");
            QualitySettings.SetQualityLevel(2, true); yield return null; yield return null;
            Assert.That(look.StreetOn, "Ultra: the street is reflected");
        }

        [UnityTest]
        public IEnumerator Hud_HidesUnderThePauseMenu()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            yield return new WaitForSeconds(1f);
            var hud = GameObject.Find("HUD Canvas").GetComponent<Canvas>(); var pause = Object.FindAnyObjectByType<PauseMenu>();
            Assert.That(hud.enabled);
            pause.OpenOptions(); yield return null; yield return null;
            Assert.That(hud.enabled, Is.False);
            pause.Close(); yield return null; yield return null;
            Assert.That(hud.enabled);
        }
    }
}
