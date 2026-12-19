using System;
using System.IO;
using GTA.Core;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;

namespace GTA.Editor
{
    /// <summary>
    /// GTA/Release/Build Windows Demo: Addressables + player into Builds/TaxiRouge, with the public scenes only. The
    /// project's scene list is left alone: the PlayMode tests need Player_Test and Vehicle_Test in it.
    /// Then run Tools/Release/make_zip.ps1.
    /// </summary>
    public static class ReleaseBuild
    {
        public const string ExePath = "Builds/TaxiRouge/TaxiRouge.exe";
        static readonly string[] PublicScenes = { SceneNames.Bootstrap, SceneNames.MainMenu, SceneNames.CityMain };

        [MenuItem("GTA/Release/Build Windows Demo")]
        public static string Build()
        {
            AddressableAssetSettings.CleanPlayerContent();
            AddressableAssetSettings.BuildPlayerContent(out var content);
            if (!string.IsNullOrEmpty(content.Error)) throw new Exception("Addressables: " + content.Error);

            var folder = Path.GetDirectoryName(ExePath);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);      // no stale files in the release
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(PublicScenes, s => $"{ProjectSetup.ScenesDir}/{s}.unity"),
                locationPathName = ExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception($"Player build {report.summary.result}, {report.summary.totalErrors} errors");
            return $"Build OK: {ExePath}, {report.summary.totalSize / 1048576} MB, version {PlayerSettings.bundleVersion}";
        }
    }
}
