using System.IO;
using GTA.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTA.Editor
{
    /// <summary>
    /// Multi-scene editing for streamed worlds: when a scene containing a WorldStreamer is opened in the Editor, the sector
    /// scenes near its PlayerSpawn (or all of them for small worlds) are opened additively so the world is visible.
    /// At runtime the WorldStreamer adopts them, then streams the others. Toggle with GTA/World/Auto-open Sectors.
    /// </summary>
    [InitializeOnLoad]
    public static class CasablancaMapEditorLoader
    {
        const string PrefKey = "GTA.AutoOpenSectors";
        const string MenuPath = "GTA/World/Auto-open Sectors";
        const float PreviewRadius = 700f;

        static CasablancaMapEditorLoader() => EditorSceneManager.sceneOpened += OnSceneOpened;

        static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (mode != OpenSceneMode.Single || !EditorPrefs.GetBool(PrefKey, true)) return;
            if (BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (FindStreamer(scene) == null) return;
            EditorApplication.delayCall += OpenImportedSectors;
        }

        static WorldStreamer FindStreamer(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var s = root.GetComponentInChildren<WorldStreamer>(true);
                if (s != null) return s;
            }
            return null;
        }

        [MenuItem("GTA/World/Open Nearby Sectors", priority = 20)]
        public static void OpenImportedSectors()
        {
            var main = SceneManager.GetActiveScene();
            var streamer = FindStreamer(main);
            if (streamer == null || streamer.Grid == null) return;
            Vector3 center = Vector3.zero;
            var spawn = GameObject.FindGameObjectWithTag(GTA.Core.GameTags.SpawnPoint);
            if (spawn != null) center = spawn.transform.position;
            bool small = streamer.Grid.sectors.Count <= 9;
            foreach (var s in streamer.Grid.sectors)
            {
                if (!s.imported || string.IsNullOrEmpty(s.scenePath) || !File.Exists(s.scenePath)) continue;
                if (!small && s.DistanceTo(center) > PreviewRadius) continue;
                var open = SceneManager.GetSceneByPath(s.scenePath);
                if (!open.IsValid() || !open.isLoaded) EditorSceneManager.OpenScene(s.scenePath, OpenSceneMode.Additive);
            }
            SceneManager.SetActiveScene(main);
        }

        [MenuItem("GTA/World/Close Sector Scenes", priority = 21)]
        public static void CloseSectors()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.name.StartsWith("Sector_") || s.name.StartsWith("City_X")) EditorSceneManager.CloseScene(s, true);
            }
        }

        [MenuItem(MenuPath, priority = 22)]
        static void Toggle() => EditorPrefs.SetBool(PrefKey, !EditorPrefs.GetBool(PrefKey, true));

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate() { Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, true)); return true; }
    }
}
