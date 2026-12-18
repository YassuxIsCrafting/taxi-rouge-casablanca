using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTA.Core
{
    /// <summary>
    /// Entry point (first scene of the build). Creates the persistent services and jumps to the main menu.
    /// When a gameplay scene is played directly from the Editor, <see cref="EnsureServices"/> creates the
    /// same services on demand so every scene stays independently testable.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] string firstScene = SceneNames.MainMenu;
        [SerializeField] int targetFrameRate = 60;

        static GameObject _persistentRoot;

        /// <summary>Launched with -autoplay (build check): straight into the city, report in the log, then quit.</summary>
        public static bool IsSmokeTest => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autoplay") >= 0;

        void Awake()
        {
            EnsureServices();
            Application.targetFrameRate = targetFrameRate;
            if (SceneManager.GetActiveScene().name == SceneNames.Bootstrap)
                ServiceLocator.Get<ISceneLoader>().LoadScene(IsSmokeTest ? SceneNames.CityMain : firstScene);
        }

        public static void EnsureServices()
        {
            if (_persistentRoot != null) return;
            _persistentRoot = new GameObject("[GTA Services]");
            DontDestroyOnLoad(_persistentRoot);
            ServiceLocator.Register<ISceneLoader>(_persistentRoot.AddComponent<SceneLoader>());
            // Other systems register themselves through ServiceInstaller hooks (see PROJECT_ARCHITECTURE.md).
            foreach (var installer in ServiceInstallers.All) installer(_persistentRoot);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _persistentRoot = null;

        // Runs before the first scene of every play session, whichever scene is opened first.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize() => EnsureServices();
    }

    /// <summary>
    /// Lets independent assemblies (SaveSystem, Economy...) add persistent services without Core depending on them.
    /// Register from a [RuntimeInitializeOnLoadMethod(AfterAssembliesLoaded)] method in the feature assembly.
    /// </summary>
    public static class ServiceInstallers
    {
        public delegate void Installer(GameObject persistentRoot);
        static readonly System.Collections.Generic.List<Installer> Installers = new();
        public static System.Collections.Generic.IReadOnlyList<Installer> All => Installers;
        public static void Add(Installer installer) { if (!Installers.Contains(installer)) Installers.Add(installer); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Installers.Clear();
    }
}
