using GTA.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GTA.UI
{
    /// <summary>Main menu actions. Buttons are wired in the MainMenu scene (persistent UnityEvent listeners).</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        public GameObject creditsPanel;

        void Start() { if (GameState.Paused) GameState.SetPaused(false); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && creditsPanel != null && creditsPanel.activeSelf) ToggleCredits();
        }

        public void ToggleCredits() { if (creditsPanel != null) creditsPanel.SetActive(!creditsPanel.activeSelf); }

        public void Play() => ServiceLocator.Get<ISceneLoader>().LoadScene(SceneNames.CityMain);
        public void OpenPlayerTest() => ServiceLocator.Get<ISceneLoader>().LoadScene(SceneNames.PlayerTest);
        public void OpenVehicleTest() => ServiceLocator.Get<ISceneLoader>().LoadScene(SceneNames.VehicleTest);

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
