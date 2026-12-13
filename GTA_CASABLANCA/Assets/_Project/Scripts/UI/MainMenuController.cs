using GTA.Core;
using UnityEngine;

namespace GTA.UI
{
    /// <summary>Main menu actions. Buttons are wired in the MainMenu scene (persistent UnityEvent listeners).</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        public void Play() => ServiceLocator.Get<ISceneLoader>().LoadScene(SceneNames.CasablancaMap);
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
