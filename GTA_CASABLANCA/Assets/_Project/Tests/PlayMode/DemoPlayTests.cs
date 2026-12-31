using System.Collections;
using GTA.Core;
using GTA.Player;
using GTA.UI;
using GTA.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GTA.Tests
{
    /// <summary>Demo polish: pause menu freezes the game, cars make noise, the main menu offers Jouer/Crédits/Quitter.</summary>
    public class DemoPlayTests
    {
        [UnityTest]
        public IEnumerator Pause_FreezesTime_AndResumes()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            yield return new WaitForSeconds(2f);
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            Assert.That(pause, Is.Not.Null, "pause menu built by the HUD");
            pause.Open();
            Assert.That(GameState.Paused && Time.timeScale == 0f && pause.IsOpen);
            pause.Close();
            Assert.That(!GameState.Paused && Time.timeScale == 1f && !pause.IsOpen);
        }

        [UnityTest]
        public IEnumerator DrivenCar_HasEngineSound_AndCityHasAmbience()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.CityMain, LoadSceneMode.Single);
            yield return new WaitForSeconds(2f);
            var pvi = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerVehicleInteraction>();
            VehicleController car = null; float best = float.MaxValue;      // the nearest: a far one is out of earshot until the camera arrives
            for (float t = 0f; t < 30f && car == null; t += 0.25f)          // parked cars come with the streamed sectors
            {
            yield return new WaitForSeconds(0.25f);
            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                var ai = v.GetComponent<GTA.Traffic.TrafficDriver>();
                float d = (v.transform.position - pvi.transform.position).sqrMagnitude;
                if (!v.HasDriver && (ai == null || !ai.Active) && d < best) { best = d; car = v; }
            }
            }
            Assert.That(car, Is.Not.Null, "a parked car");
            pvi.EnterVehicle(car);
            pvi.DriveOverride = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.5f);
            var audio = car.GetComponent<VehicleAudio>();
            Assert.That(audio, Is.Not.Null);
            // the test jumps into a car that may be far away: the engine is heard once the camera has caught up
            float Ear() => Vector3.Distance(Object.FindAnyObjectByType<AudioListener>().transform.position, car.transform.position);
            float first = Ear();
            for (float t = 0f; t < 6f && !audio.EngineAudible; t += 0.25f) yield return new WaitForSeconds(0.25f);
            Debug.Log($"[EngineTest] car {car.name}, camera at {first:F0} m after 1.5 s, {Ear():F0} m at the end, audible={audio.EngineAudible}");
            Assert.That(Ear(), Is.LessThan(20f), "the camera follows the car");
            Assert.That(audio.EngineAudible, "engine plays while driving");
            bool ambience = false;
            foreach (var s in Object.FindAnyObjectByType<GameHud>().GetComponents<AudioSource>()) if (s.isPlaying && s.loop) ambience = true;
            Assert.That(ambience, "street ambience loop");
            Assert.That(ProceduralAudio.Engine.length, Is.EqualTo(1f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator MainMenu_HasPlayCreditsQuit()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Single);
            yield return null;
            var labels = new System.Collections.Generic.List<string>();
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude))
            { var t = b.GetComponentInChildren<UnityEngine.UI.Text>(); if (t != null) labels.Add(t.text); }
            CollectionAssert.IsSupersetOf(labels, new[] { "Jouer", "Crédits", "Quitter" });
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.That(menu.creditsPanel.activeSelf, Is.False);
            menu.ToggleCredits();
            Assert.That(menu.creditsPanel.activeSelf, Is.True);
            Assert.That(menu.creditsPanel.GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("Meshy").And.Contain("CC BY 4.0").And.Contain("ambientCG"));

            var kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            // an Editor without the focus keeps the keys for itself
            var input = UnityEngine.InputSystem.InputSystem.settings;
            var (background, editor) = (input.backgroundBehavior, input.editorInputBehaviorInPlayMode);
            input.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                yield return null;
                UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
                for (int i = 0; i < 5 && menu.creditsPanel.activeSelf; i++) yield return null;
                Assert.That(menu.creditsPanel.activeSelf, Is.False, "Escape closes the credits");
            }
            finally
            {
                input.backgroundBehavior = background; input.editorInputBehaviorInPlayMode = editor;
                UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
            }
        }
    }
}
