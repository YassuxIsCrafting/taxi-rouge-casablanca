using UnityEngine;

namespace GTA.Core
{
    /// <summary>Player options, saved in PlayerPrefs: mouse sensitivity, inverted look, volume, graphics quality, definition, view distance.</summary>
    public static class GameSettings
    {
        public static float MouseSensitivity { get => PlayerPrefs.GetFloat("opt.mouse", 1f); set { PlayerPrefs.SetFloat("opt.mouse", Mathf.Clamp(value, 0.2f, 3f)); PlayerPrefs.Save(); } }
        public static bool InvertY { get => PlayerPrefs.GetInt("opt.invertY", 0) == 1; set { PlayerPrefs.SetInt("opt.invertY", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static float Volume { get => PlayerPrefs.GetFloat("opt.volume", 0.8f); set { PlayerPrefs.SetFloat("opt.volume", Mathf.Clamp01(value)); PlayerPrefs.Save(); AudioListener.volume = Volume; } }
        public static int Quality
        {
            get => PlayerPrefs.GetInt("opt.quality", QualitySettings.GetQualityLevel());
            set { int q = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1); PlayerPrefs.SetInt("opt.quality", q); PlayerPrefs.Save(); QualitySettings.SetQualityLevel(q, true); }
        }

        /// <summary>Most lines the 3D picture is drawn with (see RenderDefinition); "Écran" = all those of the window.</summary>
        public static readonly string[] DefinitionNames = { "720p", "900p", "1080p", "Écran" };
        static readonly int[] Lines = { 720, 900, 1080, 0 };
        static int _definitionOverride = -1;
        public static int Definition
        {
            get => _definitionOverride >= 0 ? _definitionOverride : Mathf.Clamp(PlayerPrefs.GetInt("opt.definition", 2), 0, Lines.Length - 1);
            set { _definitionOverride = -1; PlayerPrefs.SetInt("opt.definition", Mathf.Clamp(value, 0, Lines.Length - 1)); PlayerPrefs.Save(); RenderDefinition.Apply(); }
        }
        public static int DefinitionLines => Lines[Definition];
        /// <summary>A definition for this session only, nothing saved (tests, measurements); -1 = back to the player's choice.</summary>
        public static void OverrideDefinition(int level) { _definitionOverride = Mathf.Min(level, Lines.Length - 1); RenderDefinition.Apply(); }

        /// <summary>How far the city is drawn in detail; beyond, its light version takes over.</summary>
        public static readonly string[] ViewNames = { "Nul", "Moyen", "Bien", "Épique" };
        static readonly float[] ViewDistances = { 120f, 250f, 450f, 900f };
        static int _viewOverride = -1;
        public static int ViewLevel
        {
            get => _viewOverride >= 0 ? _viewOverride : Mathf.Clamp(PlayerPrefs.GetInt("opt.view", 1), 0, ViewNames.Length - 1);
            set { _viewOverride = -1; PlayerPrefs.SetInt("opt.view", Mathf.Clamp(value, 0, ViewNames.Length - 1)); PlayerPrefs.Save(); }
        }
        public static float ViewMeters => ViewDistances[ViewLevel];
        /// <summary>A level for this session only, nothing saved (tests, measurements); -1 = back to the player's choice.</summary>
        public static void OverrideView(int level) => _viewOverride = Mathf.Min(level, ViewNames.Length - 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            AudioListener.volume = Volume;
            _viewOverride = _definitionOverride = -1;
            var args = System.Environment.GetCommandLineArgs();             // -quality 0|1|2 : one run at that level, nothing saved
            int view = System.Array.IndexOf(args, "-view");                   // -view 0|1|2|3 : same thing for the view distance
            if (view >= 0 && view + 1 < args.Length && int.TryParse(args[view + 1], out int v)) OverrideView(v);
            int def = System.Array.IndexOf(args, "-definition");              // -definition 0|1|2|3
            if (def >= 0 && def + 1 < args.Length && int.TryParse(args[def + 1], out int d)) OverrideDefinition(d);
            int at = System.Array.IndexOf(args, "-quality");
            if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int level)) QualitySettings.SetQualityLevel(Mathf.Clamp(level, 0, QualitySettings.names.Length - 1), true);
            else if (PlayerPrefs.HasKey("opt.quality")) QualitySettings.SetQualityLevel(Mathf.Clamp(Quality, 0, QualitySettings.names.Length - 1), true);
        }
    }

    /// <summary>Whether the game is paused (pause menu open): input scripts ignore look/lock while it is.</summary>
    public static class GameState
    {
        public static bool Paused { get; private set; }
        public static void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }
    }
}
