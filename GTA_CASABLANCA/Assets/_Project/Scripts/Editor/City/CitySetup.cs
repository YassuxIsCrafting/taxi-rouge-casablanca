using System.Collections.Generic;
using System.IO;
using System.Linq;
using GTA.City;
using GTA.Core;
using GTA.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GTA.Editor.City
{
    /// <summary>
    /// GTA/City/Build City: everything needed for the fictional Casablanca. Idempotent; safe to re-run after changing
    /// the layout code (the city itself is regenerated at runtime from the seed, scenes only reference sectors).
    /// </summary>
    public static class CitySetup
    {
        public const string Root = "Assets/_Project";
        public const string CityArt = Root + "/Art/City";
        public const string MatDir = CityArt + "/Materials";
        public const string PropDir = CityArt + "/Props";
        public const string CC0 = CityArt + "/Textures/CC0";
        public const string ConfigPath = Root + "/Settings/World/CityConfig.asset";
        public const string GridPath = Root + "/Settings/World/City_World.asset";
        public const string SectorDir = Root + "/Scenes/CitySectors";
        public const string MainScene = Root + "/Scenes/" + SceneNames.CityMain + ".unity";
        const string Group = "City_Sectors";

        [MenuItem("GTA/City/Build City (textures, materials, sectors, main scene)", priority = 0)]
        public static string BuildAll()
        {
            var log = new List<string>
            {
                FacadeTextureGenerator.GenerateAll(),
                ImportTextures(),
                ImportProps(),
            };
            var cfg = BuildConfig(); log.Add("Config: " + ConfigPath);
            log.Add(BuildSectors(cfg));
            cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(ConfigPath);
            log.Add(BuildMainScene(cfg));
            cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(ConfigPath);
            log.Add(Measure(cfg));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---------------------------------------------------------------- textures
        static string ImportTextures()
        {
            AssetDatabase.Refresh();
            int n = 0;
            foreach (var path in Directory.GetFiles(CityArt + "/Textures", "*.*", SearchOption.AllDirectories))
            {
                if (!(path.EndsWith(".png") || path.EndsWith(".jpg"))) continue;
                var p = path.Replace('\\', '/');
                if (AssetImporter.GetAtPath(p) is not TextureImporter ti) continue;
                bool normal = p.Contains("_Normal");
                bool linear = p.Contains("_AmbientOcclusion") || p.Contains("_Roughness");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal && !linear;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 1024;
                ti.streamingMipmaps = true;
                ti.wrapMode = p.Contains("/Facades/") && !p.Contains("Skyline") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.SaveAndReimport();
                n++;
            }
            return $"Textures imported: {n}";
        }

        static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        static Texture2D CC(string id, string map) => Tex($"{CC0}/{id}/{id}_1K-JPG_{map}.jpg");

        static Material Mat(string name, Color color, Texture2D albedo = null, Texture2D normal = null, Texture2D ao = null, float smooth = 0.2f, float normalScale = 1f)
        {
            Directory.CreateDirectory(MatDir);
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", normalScale); m.EnableKeyword("_NORMALMAP"); } else m.DisableKeyword("_NORMALMAP");
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); } else m.DisableKeyword("_OCCLUSIONMAP");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static readonly Dictionary<FacadeStyle, Color[]> Tints = new()
        {
            [FacadeStyle.ArtDeco] = new[] { new Color(1f, 1f, 1f), new Color(1f, 0.97f, 0.90f), new Color(0.97f, 0.95f, 0.92f), new Color(1f, 0.93f, 0.89f), new Color(0.92f, 0.92f, 0.91f) },
            [FacadeStyle.Medina] = new[] { new Color(1f, 1f, 1f), new Color(0.98f, 0.95f, 0.87f), new Color(0.96f, 0.88f, 0.74f), new Color(0.93f, 0.95f, 0.99f), new Color(0.99f, 0.92f, 0.84f) },
            [FacadeStyle.Modern] = new[] { new Color(0.92f, 0.95f, 0.98f), new Color(0.86f, 0.90f, 0.88f), new Color(1f, 1f, 1f), new Color(0.80f, 0.78f, 0.74f), new Color(0.88f, 0.88f, 0.86f) },
            [FacadeStyle.Residential] = new[] { new Color(1f, 1f, 1f), new Color(1f, 0.96f, 0.88f), new Color(1f, 0.91f, 0.82f), new Color(0.93f, 0.95f, 0.90f), new Color(0.96f, 0.91f, 0.86f) },
        };

        static CityConfig BuildConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<CityConfig>(); Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!); AssetDatabase.CreateAsset(cfg, ConfigPath); }
            cfg.asphalt = Mat("City_Asphalt", new Color(0.82f, 0.82f, 0.84f), CC("Asphalt031", "Color"), CC("Asphalt031", "NormalGL"), CC("Asphalt031", "AmbientOcclusion"), 0.18f);
            cfg.sidewalk = Mat("City_Sidewalk", new Color(0.93f, 0.91f, 0.88f), CC("Concrete034", "Color"), CC("Concrete034", "NormalGL"), null, 0.15f);
            cfg.concrete = Mat("City_Concrete", new Color(0.74f, 0.72f, 0.69f), CC("Concrete034", "Color"), CC("Concrete034", "NormalGL"), null, 0.1f);
            cfg.kerb = Mat("City_Kerb", new Color(0.85f, 0.84f, 0.82f), CC("Concrete034", "Color"), CC("Concrete034", "NormalGL"), null, 0.15f);
            cfg.grass = Mat("City_Grass", new Color(0.82f, 0.86f, 0.72f), CC("Grass004", "Color"), CC("Grass004", "NormalGL"), CC("Grass004", "AmbientOcclusion"), 0.05f);
            cfg.cobbles = Mat("City_Cobbles", new Color(1.0f, 0.95f, 0.88f), CC("PavingStones138", "Color"), CC("PavingStones138", "NormalGL"), CC("PavingStones138", "AmbientOcclusion"), 0.2f);
            cfg.sand = Mat("City_Sand", new Color(1.05f, 1.0f, 0.92f), CC("Ground054", "Color"), CC("Ground054", "NormalGL"), CC("Ground054", "AmbientOcclusion"), 0.05f);
            cfg.plaza = Mat("City_Plaza", new Color(0.98f, 0.94f, 0.86f), CC("PavingStones138", "Color"), CC("PavingStones138", "NormalGL"), CC("PavingStones138", "AmbientOcclusion"), 0.25f, 0.6f);
            cfg.docks = Mat("City_Docks", new Color(0.62f, 0.62f, 0.62f), CC("Concrete034", "Color"), CC("Concrete034", "NormalGL"), null, 0.1f);
            cfg.marking = Mat("City_Marking", new Color(0.93f, 0.93f, 0.9f), null, null, null, 0.3f);
            cfg.roof = Mat("City_Roof", new Color(0.78f, 0.76f, 0.72f), CC("Concrete034", "Color"), CC("Concrete034", "NormalGL"), null, 0.1f);
            cfg.wall = Mat("City_MedinaWall", new Color(0.92f, 0.82f, 0.66f), CC("PaintedPlaster017", "Color"), CC("PaintedPlaster017", "NormalGL"), null, 0.1f);
            cfg.water = Mat("City_Sea", new Color(0.05f, 0.20f, 0.27f), null, CC("Ground054", "NormalGL"), null, 0.93f, 0.15f);
            cfg.water.SetTextureScale("_BumpMap", new Vector2(40, 40));
            cfg.skyline = Mat("City_Skyline", new Color(0.97f, 0.95f, 0.92f), Tex($"{FacadeTextureGenerator.OutDir}/Skyline_Albedo.png"), null, null, 0.1f);
            cfg.distantGround = Mat("City_DistantGround", new Color(0.82f, 0.75f, 0.62f), CC("Ground054", "Color"), null, null, 0.05f);
            cfg.distantRoad = Mat("City_DistantRoad", new Color(0.55f, 0.55f, 0.57f), CC("Asphalt031", "Color"), null, null, 0.1f);

            cfg.facades = new CityConfig.StyleMaterials[4];
            foreach (FacadeStyle s in System.Enum.GetValues(typeof(FacadeStyle)))
            {
                var albedo = Tex($"{FacadeTextureGenerator.OutDir}/{s}_Albedo.png");
                var normal = Tex($"{FacadeTextureGenerator.OutDir}/{s}_Normal.png");
                var tints = Tints[s];
                var mats = new Material[tints.Length];
                for (int i = 0; i < tints.Length; i++)
                    mats[i] = Mat($"City_Facade_{s}_{i}", tints[i], albedo, normal, null, s == FacadeStyle.Modern ? 0.55f : 0.12f, 1f);
                cfg.facades[(int)s] = new CityConfig.StyleMaterials { style = s, tints = mats };
            }

            cfg.props = new CityConfig.PropAsset[8];
            AssetDatabase.SaveAssets();
            GTA.Editor.VehicleSetup.BuildTaxiPrefab();
            cfg.taxiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GTA.Editor.VehicleSetup.PrefabPath);
            cfg.cars = GTA.Editor.CivilianVehicleSetup.BuildModels(cfg.taxiPrefab);
            foreach (PropKind k in System.Enum.GetValues(typeof(PropKind))) cfg.props[(int)k] = LoadProp(k);
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        // ---------------------------------------------------------------- props
        static string ImportProps()
        {
            int n = 0;
            foreach (var path in Directory.GetFiles(PropDir, "*.fbx").Append(TaxiPath))
            {
                var p = path.Replace('\\', '/');
                if (AssetImporter.GetAtPath(p) is not ModelImporter mi) continue;
                mi.bakeAxisConversion = true;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.importCameras = mi.importLights = false;
                mi.isReadable = false;
                mi.SaveAndReimport();
                n++;
            }
            return $"Props imported: {n}";
        }

        // Blender (x, y, z) -> Unity (-x, z, -y) for props exported facing -Y (see build_city_props.py).
        static Bounds B(float bx, float by, float bz, float sx, float sy, float sz) => new(new Vector3(-bx, bz, -by), new Vector3(sx, sz, sy));

        public const string TaxiDir = Root + "/Art/Vehicles/Taxi";
        public const string TaxiPath = TaxiDir + "/Taxi.fbx";

        /// <summary>URP Lit material of the Meshy taxi (textures exported by Tools/Blender/import_meshy_taxi.py).</summary>
        public static Material TaxiMaterial()
        {
            string tex = TaxiDir + "/Textures/";
            void Import(string file, bool normal, bool srgb)
            {
                if (AssetImporter.GetAtPath(tex + file) is not TextureImporter ti) return;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = srgb; ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.SaveAndReimport();
            }
            Import("Taxi_BaseColor.png", false, true); Import("Taxi_Normal.png", true, false); Import("Taxi_MetallicSmoothness.png", false, false);
            var m = Mat("Vehicle_Taxi", Color.white, Tex(tex + "Taxi_BaseColor.png"), Tex(tex + "Taxi_Normal.png"), null, 1f);
            m.SetTexture("_MetallicGlossMap", Tex(tex + "Taxi_MetallicSmoothness.png"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static CityConfig.PropAsset LoadProp(PropKind k)
        {
            var path = k == PropKind.Taxi ? TaxiPath : $"{PropDir}/{k}.fbx";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var a = new CityConfig.PropAsset { kind = k };
            if (go == null) { Debug.LogWarning($"[City] Missing prop {path}"); return a; }
            var mf = go.GetComponentInChildren<MeshFilter>(); var mr = go.GetComponentInChildren<MeshRenderer>();
            a.mesh = mf != null ? mf.sharedMesh : null;
            a.materials = mr != null ? mr.sharedMaterials : new Material[0];
            if (k == PropKind.Taxi) a.materials = new[] { TaxiMaterial() };
            a.colliders = k switch
            {
                PropKind.Palm => new[] { new Bounds(new Vector3(0, 4, 0), new Vector3(0.6f, 8, 0.6f)) },
                PropKind.Lamp => new[] { new Bounds(new Vector3(0, 3.5f, 0), new Vector3(0.3f, 7, 0.3f)) },
                PropKind.Ficus => new[] { new Bounds(new Vector3(0, 1.5f, 0), new Vector3(0.5f, 3, 0.5f)) },
                PropKind.Fountain => new[] { new Bounds(new Vector3(0, 0.35f, 0), new Vector3(7.6f, 0.7f, 7.6f)), new Bounds(new Vector3(0, 1.8f, 0), new Vector3(1f, 2.4f, 1f)) },
                PropKind.Container => new[] { B(0, 0, 1.3f, 2.44f, 12f, 2.6f) },
                PropKind.Taxi => new[] { new Bounds(new Vector3(0, 0.8f, 0), new Vector3(1.85f, 1.5f, 3.85f)) },
                PropKind.Bench => new[] { new Bounds(new Vector3(0, 0.4f, 0), new Vector3(1.9f, 0.8f, 0.6f)) },
                PropKind.Mosque => new[]
                {
                    B(0, 0, 0.6f, 120, 90, 1.2f), B(0, 12, 9.2f, 90, 50, 16), B(0, -40, 1.5f, 100, 1.2f, 3), B(-49.5f, -27, 1.5f, 1.2f, 27, 3),
                    B(49.5f, -27, 1.5f, 1.2f, 27, 3), B(52, -36, 33.2f, 12, 12, 64)
                },
                _ => new Bounds[0],
            };
            return a;
        }

        // ---------------------------------------------------------------- sectors
        static string BuildSectors(CityConfig cfg)
        {
            var layout = CityRuntime.GetLayout(cfg.seed);
            int cols = Mathf.RoundToInt(layout.bounds.W / cfg.sectorSize), rows = Mathf.RoundToInt(layout.bounds.D / cfg.sectorSize);
            Directory.CreateDirectory(SectorDir);
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(GridPath);
            if (grid == null) { grid = ScriptableObject.CreateInstance<WorldSectorGrid>(); AssetDatabase.CreateAsset(grid, GridPath); }
            grid.cityName = "Casablanca (fictional)";
            grid.sectorSize = cfg.sectorSize;
            grid.areaMin = new Vector2(layout.bounds.x0, layout.bounds.z0);
            grid.columns = cols; grid.rows = rows;
            grid.attribution = "Original fictional city. Textures: ambientCG (CC0).";
            grid.sectors = new List<SectorInfo>();

            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var group = settings.FindGroup(Group) ?? settings.CreateGroup(Group, false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var bundled = group.GetSchema<BundledAssetGroupSchema>();
            bundled.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;

            var setup = EditorSceneManager.GetSceneManagerSetup();
            CitySector.SuppressBuild = true;
            for (int c = 0; c < cols; c++)
            for (int r = 0; r < rows; r++)
            {
                string name = $"City_X{c}_Y{r}";
                string path = $"{SectorDir}/{name}.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var root = new GameObject(name) { tag = GameTags.Sector };
                SceneManager.MoveGameObjectToScene(root, scene);
                var sr = root.AddComponent<SectorRoot>(); sr.col = c; sr.row = r; sr.sourceFile = "generated (CityLayoutGenerator)";
                var cs = root.AddComponent<CitySector>();
                cs.config = cfg; cs.col = c; cs.row = r;
                EditorSceneManager.SaveScene(scene, path);
                EditorSceneManager.CloseScene(scene, true);
                var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false);
                entry.address = name;
                entry.SetLabel("sector", true, true, false);
                var rect = CityRuntime.SectorRect(layout, cfg.sectorSize, c, r);
                grid.sectors.Add(new SectorInfo
                {
                    col = c, row = r, boundsMin = new Vector2(rect.x0, rect.z0), boundsMax = new Vector2(rect.x1, rect.z1),
                    imported = true, sceneName = name, sceneAddress = name, scenePath = path,
                    buildings = layout.buildings.Count(b => rect.Contains(b.rect.Center.x, b.rect.Center.y)),
                    roads = layout.roads.Count(x => x.Rect.Overlaps(rect)),
                    trees = layout.props.Count(p => rect.Contains(p.pos.x, p.pos.z)),
                });
            }
            CitySector.SuppressBuild = false;
            // Save before restoring the scene setup: restoring may unload unreferenced in-memory assets.
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true);
            EditorUtility.SetDirty(grid);
            AssetDatabase.SaveAssets();
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            return $"Sectors: {cols}x{rows} scenes of {cfg.sectorSize} m in {SectorDir}, Addressables group {Group}";
        }

        // ---------------------------------------------------------------- main scene
        static string BuildMainScene(CityConfig cfg)
        {
            var layout = CityRuntime.GetLayout(cfg.seed);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun"); sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            var light = sun.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2.3f; light.color = new Color(1f, 0.95f, 0.85f); light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            var vol = new GameObject("Global Volume").AddComponent<Volume>(); vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProjectSetup.CityVolumeProfile);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.84f, 0.88f); RenderSettings.fogStartDistance = 600f; RenderSettings.fogEndDistance = 3200f;

            var world = new GameObject("World");
            var streamer = world.AddComponent<WorldStreamer>();
            var so = new SerializedObject(streamer);
            so.FindProperty("grid").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(GridPath);
            so.FindProperty("loadRadius").floatValue = 650f;
            so.FindProperty("unloadRadius").floatValue = 950f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sky = new GameObject("Skyline"); sky.AddComponent<CitySkyline>().config = cfg;
            var traffic = new GameObject("Traffic").AddComponent<GTA.Traffic.TrafficManager>();
            traffic.config = cfg;
            NpcSetup.BuildPrefabs();
            var peds = new GameObject("Pedestrians").AddComponent<GTA.NPC.PedestrianManager>();
            peds.config = cfg; peds.prefabs = NpcSetup.LoadPrefabs();
            var job = new GameObject("TaxiJob").AddComponent<GTA.Missions.TaxiJob>();
            job.config = cfg; job.peds = peds; job.markerMaterial = MissionSetup.MarkerMaterial();
            var hud = new GameObject("HUD").AddComponent<GTA.UI.GameHud>();
            hud.config = cfg; hud.job = job;
            CivilianVehicleSetup.WirePolice(new GameObject("Police").AddComponent<GTA.Police.PoliceManager>(), hud, cfg);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.2f; cam.farClipPlane = 6000f;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.transform.SetPositionAndRotation(layout.spawn + new Vector3(0, 3, -6), Quaternion.Euler(15, 0, 0));

            var spawn = new GameObject("PlayerSpawn") { tag = GameTags.SpawnPoint };
            spawn.transform.position = layout.spawn;
            spawn.transform.rotation = Quaternion.Euler(0, 180f, 0);
            new GameObject("Systems");
            EditorSceneManager.SaveScene(scene, MainScene);
            string player = PlayerSetup.PlaceInScene(SceneNames.CityMain, false);

            // Build list: the fictional city replaces the OSM map as the playable world.
            var list = new List<EditorBuildSettingsScene>();
            foreach (var n in new[] { SceneNames.Bootstrap, SceneNames.MainMenu, SceneNames.CityMain, SceneNames.PlayerTest, SceneNames.VehicleTest })
                list.Add(new EditorBuildSettingsScene($"{ProjectSetup.ScenesDir}/{n}.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
            return $"Main scene {MainScene}: spawn {layout.spawn} | {player}";
        }

        // ---------------------------------------------------------------- report
        static string Measure(CityConfig cfg)
        {
            var L = CityRuntime.GetLayout(cfg.seed);
            var go = new GameObject("_measure") { hideFlags = HideFlags.HideAndDontSave };
            var c = Mathf.FloorToInt((L.placeCenter.x - L.bounds.x0) / cfg.sectorSize);
            var r = Mathf.FloorToInt((L.placeCenter.z - L.bounds.z0) / cfg.sectorSize);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var stats = CitySectorBuilder.Build(L, cfg, CityRuntime.SectorRect(L, cfg.sectorSize, c, r), go.transform, true);
            long ms = sw.ElapsedMilliseconds;
            long tris = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.LongLength / 3;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh)) Object.DestroyImmediate(mf.sharedMesh);
            Object.DestroyImmediate(go);
            return $"City: {L.roads.Count} roads, {L.blocks.Count} blocks, {L.buildings.Count} buildings, {L.props.Count} props. " +
                   $"Centre sector X{c}_Y{r}: {stats.buildings} buildings, {stats.props} props, {tris:N0} triangles (incl. props), built in {ms} ms";
        }
    }
}
