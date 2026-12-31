using System.Collections;
using GTA.City;
using GTA.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    public class ViewDistancePlayTests
    {
        [TearDown] public void Restore() => GameSettings.OverrideView(-1);

        static IEnumerator Settle(float max)
        {
            float end = Time.realtimeSinceStartup + max;
            yield return new WaitForSecondsRealtime(0.5f);
            while (!CityDetailStreamer.Settled && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(CityDetailStreamer.Settled, "the cells in view are loaded in time");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator City_LoadsOnlyWhatThePlayerSees()
        {
            GameSettings.OverrideView(0);
            yield return SceneManager.LoadSceneAsync("City_Main");
            float end = Time.realtimeSinceStartup + 60f;
            while (CityDetailStreamer.Total == 0 && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            yield return Settle(30f);
            int least = CityDetailStreamer.Loaded;

            GameSettings.OverrideView(2);
            yield return new WaitForSecondsRealtime(3f);
            yield return Settle(60f);
            int more = CityDetailStreamer.Loaded, all = CityDetailStreamer.Total;
            Debug.Log($"[ViewDistance] cells: Nul {least}, Bien {more}, known {all}");
            Assert.That(least, Is.GreaterThan(0)); Assert.That(more, Is.GreaterThan(least)); Assert.That(more, Is.LessThan(all), "never the whole city");

            GameSettings.OverrideView(0);
            yield return new WaitForSecondsRealtime(10f);
            Assert.That(CityDetailStreamer.Loaded, Is.LessThanOrEqualTo(least + 3), "far cells are freed");
        }
    }
}
