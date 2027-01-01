using System.Collections.Generic;
using System.IO;
using GTA.Core;
using GTA.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GTA.Editor
{
    /// <summary>
    /// One-click, idempotent project configuration (GTA/Setup menu). Every step can be re-run safely.
    /// Scripted rather than hand-edited so the configuration is reviewable and reproducible.
    /// </summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/_Project";
        public const string ScenesDir = Root + "/Scenes";
        public const string WorldGridPath = Root + "/Settings/World/Casablanca_World.asset";
        public const string RenderingDir = Root + "/Settings/Rendering";
        public const string CityVolumeProfile = RenderingDir + "/City_VolumeProfile.asset";

        [MenuItem("GTA/Setup/Run Full Setup", priority = 0)]
        public static string RunAll()
        {
            var log = new List<string>();
            log.Add(OrganizeTemplateAssets());
            log.Add(ConfigureTagsAndLayers());
            log.Add(ConfigurePhysics());
            log.Add(ConfigurePlayer());
            log.Add(ConfigureQuality());
            log.Add(MapSectorImporter.CreateOrUpdateWorldGrid());
            log.Add(CreateScenes());
            log.Add(ConfigureBuildScenes());
            AssetDatabase.SaveAssets();
            var result = string.Join("\n", log);
            Debug.Log("[GTA Setup]\n" + result);
            return result;
        }

        [MenuItem("GTA/Setup/Organize Template Assets")]
        public static string OrganizeTemplateAssets()
        {
            var notes = new List<string>();
            EnsureFolder(Root + "/Settings");
            if (AssetDatabase.IsValidFolder("Assets/Settings") && !AssetDatabase.IsValidFolder(RenderingDir))
                notes.Add("Move Settings: " + Ok(AssetDatabase.MoveAsset("Assets/Settings", RenderingDir)));
            if (AssetDatabase.LoadAssetAtPath<Object>(RenderingDir + "/SampleSceneProfile.asset") != null)
                notes.Add("Rename volume profile: " + Ok(AssetDatabase.RenameAsset(RenderingDir + "/SampleSceneProfile.asset", "City_VolumeProfile")));
            EnsureFolder(Root + "/Settings/Input");
            if (File.Exists("Assets/InputSystem_Actions.inputactions"))
                notes.Add("Move input actions: " + Ok(AssetDatabase.MoveAsset("Assets/InputSystem_Actions.inputactions", Root + "/Settings/Input/InputSystem_Actions.inputactions")));
            foreach (var junk in new[] { "Assets/TutorialInfo", "Assets/Readme.asset", "Assets/Scenes/SampleScene.unity" })
                if (AssetDatabase.LoadAssetAtPath<Object>(junk) != null) notes.Add($"Delete template file {junk}: " + AssetDatabase.DeleteAsset(junk));
            if (AssetDatabase.IsValidFolder("Assets/Scenes") && AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Length == 0)
                AssetDatabase.DeleteAsset("Assets/Scenes");
            return "Template assets: " + (notes.Count == 0 ? "already organized" : string.Join("; ", notes));
        }

        static string Ok(string moveError) => string.IsNullOrEmpty(moveError) ? "ok" : moveError;

        [MenuItem("GTA/Setup/Tags and Layers")]
        public static string ConfigureTagsAndLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset"));
            var tags = tagManager.FindProperty("tags");
            foreach (var tag in GameTags.All)
            {
                bool exists = false;
                for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) exists = true;
                if (!exists) { tags.InsertArrayElementAtIndex(tags.arraySize); tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag; }
            }
            var layers = tagManager.FindProperty("layers");
            int slot = 6; // 0-5 are Unity built-ins (3 is free but reserved by convention)
            foreach (var layer in GameLayers.All)
            {
                bool exists = false;
                for (int i = 0; i < 32; i++) if (layers.GetArrayElementAtIndex(i).stringValue == layer) exists = true;
                if (exists) continue;
                while (slot < 32 && !string.IsNullOrEmpty(layers.GetArrayElementAtIndex(slot).stringValue)) slot++;
                if (slot >= 32) return "Layers: no free slot!";
                layers.GetArrayElementAtIndex(slot).stringValue = layer;
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            return "Tags/Layers: " + string.Join(",", GameTags.All) + " | " + string.Join(",", GameLayers.All);
        }

        [MenuItem("GTA/Setup/Physics")]
        public static string ConfigurePhysics()
        {
            int trigger = LayerMask.NameToLayer(GameLayers.Trigger);
            if (trigger < 0) return "Physics: run Tags and Layers first";
            // Trigger volumes only react to actors; static world layers never test against each other.
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(trigger, i, true);
            foreach (var actor in new[] { GameLayers.Player, GameLayers.Vehicle, GameLayers.NPC })
                Physics.IgnoreLayerCollision(trigger, LayerMask.NameToLayer(actor), false);
            int terrain = LayerMask.NameToLayer(GameLayers.Terrain), road = LayerMask.NameToLayer(GameLayers.Road), building = LayerMask.NameToLayer(GameLayers.Building);
            Physics.IgnoreLayerCollision(terrain, road, true);
            Physics.IgnoreLayerCollision(terrain, building, true);
            Physics.IgnoreLayerCollision(road, building, true);
            Physics.defaultSolverIterations = 8;          // stable vehicle wheels/joints
            Physics.defaultSolverVelocityIterations = 2;
            Time.fixedDeltaTime = 1f / 60f;                // vehicle physics needs 60 Hz
            return "Physics: trigger matrix, static-vs-static disabled, solver 8/2, fixed step 1/60";
        }

        public const string GameTitle = "Taxi Rouge : Casablanca";
        public const string Version = "0.4.0";
        public const string CreditsLong =
            "<b>Taxi Rouge : Casablanca</b> — démo " + Version + "\n\n" +
            "Ville fictive inspirée de Casablanca, générée par code.\n\n" +
            "Modèles 3D du protagoniste, du taxi et de certains passants : générés avec Meshy (meshy.ai), licence CC BY 4.0, modifiés\n" +
            "Textures des façades, sols et matériaux : ambientCG (ambientcg.com), licence CC0\n" +
            "Autres passants et voitures, mobilier urbain et sons : créés par code pour le projet\n" +
            "Moteur : Unity · Modélisation : Blender · Police de caractères : Inter (licence SIL OFL 1.1)\n\n" +
            "Ce jeu n'est affilié à aucun éditeur de jeux existant.\n\n(clique pour fermer)";
        public const string Credits = "Ville fictive · Protagoniste, taxi et certains passants : Meshy (CC BY 4.0) · Textures : ambientCG (CC0)";

        [MenuItem("GTA/Setup/Player Settings")]
        public static string ConfigurePlayer()
        {
            PlayerSettings.companyName = "Taxi Rouge";
            PlayerSettings.productName = GameTitle;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.taxirouge.casablanca");
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.bakeCollisionMeshes = true; // MeshColliders of the city are cooked at build time
            PlayerSettings.gpuSkinning = true;
            return "Player: " + GameTitle + " " + Version + ", 1920x1080 fullscreen window, Linear, prebaked collision meshes";
        }

        [MenuItem("GTA/Setup/Quality and URP")]
        public static string ConfigureQuality()
        {
            var notes = new List<string>();
            var names = QualitySettings.names;
            int pc = System.Array.IndexOf(names, "Moyen");
            if (pc >= 0) QualitySettings.SetQualityLevel(pc, true);
            QualitySettings.lodBias = 1.5f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.streamingMipmapsActive = true;          // texture streaming for a large city
            QualitySettings.streamingMipmapsMemoryBudget = 1024f;
            QualitySettings.asyncUploadTimeSlice = 4;
            QualitySettings.asyncUploadBufferSize = 32;
            QualitySettings.vSyncCount = 1;
            notes.Add($"Quality level '{QualitySettings.names[QualitySettings.GetQualityLevel()]}', LOD bias 1.5, mip streaming 1 GB");

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RenderingDir + "/PC_RPAsset.asset");
            if (urp != null)
            {
                urp.shadowDistance = 220f;
                urp.shadowCascadeCount = 3;
                urp.supportsCameraDepthTexture = true;
                urp.supportsHDR = true;
                urp.useSRPBatcher = true;
                EditorUtility.SetDirty(urp);
                notes.Add("PC URP asset: shadows 220 m / 3 cascades, HDR, depth texture, SRP Batcher");
            }
            else notes.Add("PC URP asset not found (organize template first)");
            return string.Join(" | ", notes);
        }

        [MenuItem("GTA/Setup/Build Scene List")]
        public static string ConfigureBuildScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var n in new[] { SceneNames.Bootstrap, SceneNames.MainMenu, SceneNames.CityMain, SceneNames.PlayerTest, SceneNames.VehicleTest })
                list.Add(new EditorBuildSettingsScene($"{ScenesDir}/{n}.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
            return "Build scenes: Bootstrap(0), MainMenu, City_Main, Player_Test, Vehicle_Test (sector scenes stream via Addressables)";
        }

        // ---------------------------------------------------------------- scenes

        [MenuItem("GTA/Setup/Create Scenes (missing only)")]
        public static string CreateScenes()
        {
            EnsureFolder(ScenesDir);
            var created = new List<string>();
            if (!SceneExists(SceneNames.Bootstrap)) { BuildBootstrap(); created.Add(SceneNames.Bootstrap); }
            if (!SceneExists(SceneNames.MainMenu)) { BuildMainMenu(); created.Add(SceneNames.MainMenu); }
            if (!SceneExists(SceneNames.CasablancaMap)) { BuildCasablancaMap(); created.Add(SceneNames.CasablancaMap); }
            if (!SceneExists(SceneNames.PlayerTest)) { BuildTestScene(SceneNames.PlayerTest, 50f); created.Add(SceneNames.PlayerTest); }
            if (!SceneExists(SceneNames.VehicleTest)) { BuildTestScene(SceneNames.VehicleTest, 200f); created.Add(SceneNames.VehicleTest); }
            return "Scenes created: " + (created.Count == 0 ? "none (all exist)" : string.Join(", ", created));
        }

        static bool SceneExists(string name) => File.Exists($"{ScenesDir}/{name}.unity");

        static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        static void Save(Scene s, string name) => EditorSceneManager.SaveScene(s, $"{ScenesDir}/{name}.unity");

        static void BuildBootstrap()
        {
            var s = NewScene();
            var cam = CreateCamera("Bootstrap Camera", Vector3.zero, Quaternion.identity, 10f);
            var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black;
            new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            Save(s, SceneNames.Bootstrap);
        }

        [MenuItem("GTA/Look/Rebuild Main Menu")]
        public static void BuildMainMenu()
        {
            var s = NewScene();
            var cam = CreateCamera("Main Camera", Vector3.zero, Quaternion.identity, 10f);
            var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var controller = new GameObject("MainMenu").AddComponent<GTA.UI.MainMenuController>();
            var root = GTA.UI.UiKit.Canvas(null, "Canvas", 0, true);

            // the city itself, as rendered by the game
            var photo = new GameObject("Photo", typeof(RectTransform), typeof(RawImage), typeof(GTA.UI.SlowZoom), typeof(AspectRatioFitter));
            photo.transform.SetParent(root, false); GTA.UI.UiKit.Fill((RectTransform)photo.transform);
            var raw = photo.GetComponent<RawImage>(); raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MenuPhoto); raw.raycastTarget = false;
            var fit = photo.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            var side = GTA.UI.UiKit.Picture(root, "Side", "Fade", new Color(0.02f, 0.025f, 0.04f, 0.96f), 0).rectTransform;
            side.anchorMin = Vector2.zero; side.anchorMax = new Vector2(0.75f, 1f); side.offsetMin = side.offsetMax = Vector2.zero;

            var cream = GTA.UI.UiKit.Cream; var topLeft = new Vector2(0, 1);
            var bar = GTA.UI.UiKit.Picture(root, "Accent", "Round", GTA.UI.UiKit.Red, 0);
            GTA.UI.UiKit.Place(bar.rectTransform, topLeft, new Vector2(120, -170), new Vector2(12, 212));
            var title = GTA.UI.UiKit.Label(root, "Title", "Taxi Rouge", 132, cream, TextAnchor.MiddleLeft, true);
            GTA.UI.UiKit.Place(title.rectTransform, topLeft, new Vector2(158, -160), new Vector2(1200, 150));
            var subtitle = GTA.UI.UiKit.Label(root, "Subtitle", "Casablanca", 58, GTA.UI.UiKit.Gold, TextAnchor.MiddleLeft);
            GTA.UI.UiKit.Place(subtitle.rectTransform, topLeft, new Vector2(164, -306), new Vector2(1200, 80));

            var column = GTA.UI.UiKit.Column(root, "Buttons", new Vector2(120, -470), 480, 380);
            void Entry(string label, string icon, UnityEngine.Events.UnityAction action)
            { GTA.UI.UiKit.Button(column, label, icon, out var b); UnityEventTools.AddPersistentListener(b.onClick, action); }
            Entry("Jouer", "IconPlay", controller.Play);
            Entry("Crédits", "IconInfo", controller.ToggleCredits);
            Entry("Quitter", "IconExit", controller.Quit);

            var credit = GTA.UI.UiKit.Label(root, "Attribution", "Démo " + Version + "  ·  " + Credits, 20, GTA.UI.UiKit.Dim, TextAnchor.LowerLeft);
            GTA.UI.UiKit.Place(credit.rectTransform, Vector2.zero, new Vector2(120, 44), new Vector2(1680, 30));

            var panel = GTA.UI.UiKit.Picture(root, "CreditsPanel", null, new Color(0.03f, 0.035f, 0.05f, 0.97f), 0);
            panel.raycastTarget = true; GTA.UI.UiKit.Fill(panel.rectTransform);
            var close = panel.gameObject.AddComponent<Button>(); close.transition = Selectable.Transition.None;
            UnityEventTools.AddPersistentListener(close.onClick, controller.ToggleCredits);
            var text = GTA.UI.UiKit.Label(panel.transform, "CreditsText", CreditsLong, 28, cream, TextAnchor.MiddleCenter);
            GTA.UI.UiKit.Place(text.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900));
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.lineSpacing = 1.15f;
            controller.creditsPanel = panel.gameObject; panel.gameObject.SetActive(false);
            Save(s, SceneNames.MainMenu);
        }

        public const string MenuPhoto = Root + "/Art/UI/MenuPhoto.jpg";

        static void BuildCasablancaMap()
        {
            var s = NewScene();
            CreateSun(new Vector3(48f, 35f, 0f), 2.2f);
            CreateGlobalVolume();
            ConfigureAtmosphere(true);

            var world = new GameObject("World");
            var streamer = world.AddComponent<WorldStreamer>();
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(WorldGridPath);
            var so = new SerializedObject(streamer);
            so.FindProperty("grid").objectReferenceValue = grid;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Development camera until the player character exists (roadmap phase 1).
            var cam = CreateCamera("Main Camera", new Vector3(-600f, 420f, -1900f), Quaternion.Euler(16f, 20f, 0f), 6000f);
            cam.AddComponent<GTA.Player.DevFlyCamera>();
            cam.AddComponent<StreamingTarget>();

            var spawn = new GameObject("PlayerSpawn") { tag = GameTags.SpawnPoint };
            spawn.transform.position = new Vector3(0f, 80f, 0f); // snapped to the ground by MapSectorImporter
            new GameObject("Systems").transform.position = Vector3.zero; // traffic, peds, police managers go here
            Save(s, SceneNames.CasablancaMap);
        }

        static void BuildTestScene(string name, float groundScale)
        {
            var s = NewScene();
            CreateSun(new Vector3(50f, -30f, 0f), 2f);
            CreateGlobalVolume();
            ConfigureAtmosphere(false);
            // TEST ONLY: a primitive plane is acceptable here (temporary test bench, never part of the city).
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "TEST_Ground";
            ground.transform.localScale = new Vector3(groundScale, 1f, groundScale);
            ground.layer = LayerMask.NameToLayer(GameLayers.Road);
            var spawn = new GameObject("PlayerSpawn") { tag = GameTags.SpawnPoint };
            spawn.transform.position = new Vector3(0f, 0.1f, 0f);
            var cam = CreateCamera("Main Camera", new Vector3(0f, 6f, -12f), Quaternion.Euler(18f, 0f, 0f), 3000f);
            cam.AddComponent<GTA.Player.DevFlyCamera>();
            Save(s, name);
        }

        // ---------------------------------------------------------------- helpers

        static GameObject CreateCamera(string name, Vector3 pos, Quaternion rot, float far)
        {
            var go = new GameObject(name) { tag = "MainCamera" };
            go.transform.SetPositionAndRotation(pos, rot);
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = far;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return go;
        }

        static void CreateSun(Vector3 euler, float intensity)
        {
            var go = new GameObject("Sun");
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
        }

        static void CreateGlobalVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CityVolumeProfile)
                          ?? AssetDatabase.LoadAssetAtPath<VolumeProfile>(RenderingDir + "/DefaultVolumeProfile.asset");
            var go = new GameObject("Global Volume");
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = profile;
        }

        static void ConfigureAtmosphere(bool city)
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = city; // atlantic haze hides sector streaming borders
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.82f, 0.86f);
            RenderSettings.fogStartDistance = 900f;
            RenderSettings.fogEndDistance = 5500f;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
