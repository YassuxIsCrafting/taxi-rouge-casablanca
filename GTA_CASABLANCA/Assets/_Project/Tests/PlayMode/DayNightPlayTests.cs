using System.Collections;
using GTA.City;
using GTA.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests.PlayMode
{
    /// <summary>City_Main: the clock runs, and sun, ambient light, haze, reflections and street lights follow the sky.</summary>
    public class DayNightPlayTests
    {
        [TearDown] public void Restore() => DayNight.Hour = DayNight.StartHour;

        [UnityTest]
        public IEnumerator Everything_FollowsTheSky()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            var day = Object.FindAnyObjectByType<DayNight>(); var look = Object.FindAnyObjectByType<CityReflections>(); var street = Object.FindAnyObjectByType<NightLights>();
            Assert.That(day != null && look != null && street != null);
            DayNight.Hour = 12f; yield return new WaitForSeconds(2f);
            float h = DayNight.Hour; Assert.That(h, Is.GreaterThan(12f), "the clock runs");
            var noonDir = day.sun.transform.forward; float noon = Up(); var fog = RenderSettings.fogColor; int sky = look.SkyVersion;
            Assert.That(DayNight.Night, Is.EqualTo(0f)); Assert.That(street.BeamsOn, Is.EqualTo(0));

            DayNight.Hour = 20f;
            for (float t = 0f; t < 15f && street.BeamsOn == 0; t += 0.5f) yield return new WaitForSeconds(0.5f);
            Assert.That(DayNight.Night, Is.EqualTo(1f)); Assert.That(street.BeamsOn, Is.GreaterThan(0), "headlights in the traffic");
            Assert.That(AirLight.BeamCount, Is.EqualTo(street.BeamsOn * 2), "a beam in the air for each lamp");
            Assert.That(Up(), Is.LessThan(noon * 0.6f), "ambient light"); Assert.That(RenderSettings.fogColor.grayscale, Is.LessThan(fog.grayscale), "haze");
            Assert.That(look.SkyVersion, Is.GreaterThan(sky), "reflections redrawn"); Assert.That(Vector3.Angle(noonDir, day.sun.transform.forward), Is.GreaterThan(30f));
            Assert.That(day.sun.transform.forward.y, Is.LessThan(0f), "moonlight comes from above");

            DayNight.Hour = 12f; yield return new WaitForSeconds(1f);
            Assert.That(Up(), Is.EqualTo(noon).Within(noon * 0.03f), "the same hour gives the same light"); Assert.That(street.BeamsOn, Is.EqualTo(0)); Assert.That(AirLight.BeamCount, Is.EqualTo(0)); Assert.That(AirLight.Sun.maxColorComponent, Is.GreaterThan(0f));
        }

        static float Up() => SkyCycle.Evaluate(RenderSettings.ambientProbe, Vector3.up).grayscale;
    }
}
