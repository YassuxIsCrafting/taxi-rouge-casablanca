using System.IO;
using GTA.Core;
using GTA.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace GTA.Editor
{
    /// <summary>
    /// Multi-scene editing: when Casablanca_Map is opened in the Editor, the imported sector scenes are opened
    /// additively so the real city is visible and editable. At runtime the WorldStreamer adopts them, then
    /// streams the others. Toggle with GTA/World/Auto-open Sectors.
    /// </summary>
    [InitializeOnLoad]
    public static class CasablancaMapEditorLoader
    {
        const string PrefKey = "GTA.AutoOpenSectors";
        const string MenuPath = "GTA/World/Auto-open Sectors with Casablanca_Map";

        static CasablancaMapEditorLoader() => EditorSceneManager.sceneOpened += OnSceneOpened;

        static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (mode != OpenSceneMode.Single || scene.name != SceneNames.CasablancaMap || !EditorPrefs.GetBool(PrefKey, true)) return;
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += OpenImportedSectors;
        }

        [MenuItem("GTA/World/Open Imported Sectors", priority = 20)]
        public static void OpenImportedSectors()
        {
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath);
            if (grid == null) return;
            foreach (var s in grid.sectors)
            {
                if (!s.imported || !File.Exists(s.scenePath)) continue;
                var open = SceneManager.GetSceneByPath(s.scenePath);
                if (!open.IsValid() || !open.isLoaded) EditorSceneManager.OpenScene(s.scenePath, OpenSceneMode.Additive);
            }
            var map = SceneManager.GetSceneByName(SceneNames.CasablancaMap);
            if (map.IsValid()) SceneManager.SetActiveScene(map);
        }

        [MenuItem("GTA/World/Close Sector Scenes", priority = 21)]
        public static void CloseSectors()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.name.StartsWith("Sector_")) EditorSceneManager.CloseScene(s, true);
            }
        }

        [MenuItem(MenuPath, priority = 22)]
        static void Toggle() => EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, true));

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate() { Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, true)); return true; }
    }
}
