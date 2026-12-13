using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GTA.Core;
using GTA.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GTA.Editor
{
    /// <summary>
    /// Imports the user-provided gen-map export (Gen-map_export/, next to the Unity project) tile by tile.
    /// For each 2 km tile: copy the GLB into Assets (original untouched), import it with glTFast, build a
    /// sector scene (orientation check, colliders, layers, static flags), register the scene in Addressables
    /// and mark the sector as imported in Casablanca_World.asset.
    /// </summary>
    public static class MapSectorImporter
    {
        public const string TilesDir = ProjectSetup.Root + "/Art/Environment/Casablanca_Map/Tiles";
        public const string SectorScenesDir = ProjectSetup.ScenesDir + "/Sectors";
        public const string AddressablesGroup = "World_Sectors";
        /// <summary>Project materials named like a gen-map material (e.g. OSM_Water.mat) replace it in every sector.</summary>
        public const string MaterialOverridesDir = ProjectSetup.Root + "/Art/Materials/MapOverrides";

        /// <summary>Folder of the original export. Default: ../Gen-map_export relative to the Unity project.</summary>
        public static string SourceRoot
        {
            get => EditorPrefs.GetString("GTA.MapSourceRoot", Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Gen-map_export")));
            set => EditorPrefs.SetString("GTA.MapSourceRoot", value);
        }

        // Object names produced by gen-map (one merged mesh per category per tile).
        static readonly HashSet<string> TerrainNames = new() { "Terrain_Mesh" };
        static readonly HashSet<string> RoadNames = new() { "Roads", "Paths", "Rails", "Bridges", "Kerbs", "Parking", "Plaza", "Platform", "Tunnel", "Pitch_Court", "Field" };
        static readonly HashSet<string> BuildingNames = new() { "Buildings_Walls", "Buildings_Roofs", "Tower", "Barrier_Wall" };
        static readonly HashSet<string> NoColliderNames = new() { "Markings", "Marking", "Sign", "Water", "Waterways" };

        // ------------------------------------------------------------------ manifest

        [Serializable] class Manifest { public string generator; public string generator_version; public string preset; public Crs crs; public Area area_m; public float sector_m; public ManifestSector[] sectors; }
        [Serializable] class Crs { public string proj4; public double origin_lat; public double origin_lon; public string axis; public string units; }
        [Serializable] class Area { public float width; public float height; }
        [Serializable] class ManifestSector { public int col; public int row; public float[] bounds_m; public string glb; public Stats stats; }
        [Serializable] class Stats { public int buildings; public int roads; public int waterBodies; public int waterways; public int trees; public int terrainTriangles; }

        static Manifest ReadManifest()
        {
            var path = Path.Combine(SourceRoot, "scene_manifest.json");
            if (!File.Exists(path)) throw new FileNotFoundException("gen-map manifest not found. Set GTA/World/Set Map Source Folder.", path);
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
        }

        [MenuItem("GTA/World/Create or Update World Grid")]
        public static string CreateOrUpdateWorldGrid()
        {
            var m = ReadManifest();
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(ProjectSetup.WorldGridPath)!.Replace('\\', '/'));
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath);
            if (grid == null) { grid = ScriptableObject.CreateInstance<WorldSectorGrid>(); AssetDatabase.CreateAsset(grid, ProjectSetup.WorldGridPath); }
            grid.geoReference = new GeoReference { originLatitude = m.crs.origin_lat, originLongitude = m.crs.origin_lon };
            grid.sectorSize = m.sector_m;
            grid.areaMin = new Vector2(-m.area_m.width / 2f, -m.area_m.height / 2f);
            grid.columns = Mathf.RoundToInt(m.area_m.width / m.sector_m);
            grid.rows = Mathf.RoundToInt(m.area_m.height / m.sector_m);
            foreach (var ms in m.sectors)
            {
                var s = grid.Find(ms.col, ms.row);
                if (s == null) { s = new SectorInfo { col = ms.col, row = ms.row }; grid.sectors.Add(s); }
                s.boundsMin = new Vector2(ms.bounds_m[0], ms.bounds_m[1]);
                s.boundsMax = new Vector2(ms.bounds_m[2], ms.bounds_m[3]);
                s.buildings = ms.stats.buildings; s.roads = ms.stats.roads; s.trees = ms.stats.trees;
                s.imported = File.Exists($"{SectorScenesDir}/{s.SceneName}.unity");
                if (s.imported) { s.scenePath = $"{SectorScenesDir}/{s.SceneName}.unity"; s.sceneAddress = s.SceneName; }
            }
            grid.sectors = grid.sectors.OrderBy(s => s.row).ThenBy(s => s.col).ToList();
            EditorUtility.SetDirty(grid);
            AssetDatabase.SaveAssets();
            return $"World grid: {grid.sectors.Count} sectors ({grid.columns}x{grid.rows} x {grid.sectorSize} m), origin {m.crs.origin_lat},{m.crs.origin_lon}, {grid.sectors.Count(s => s.imported)} imported";
        }

        // ------------------------------------------------------------------ import

        [MenuItem("GTA/World/Import Central Sectors (X3-4, Y3-4)")]
        public static string ImportCentral() => ImportSectors("3,3;4,3;3,4;4,4");

        /// <summary>Imports a list of tiles, e.g. "3,3;4,3". Safe to re-run (rebuilds the sector scenes).</summary>
        public static string ImportSectors(string list)
        {
            var results = new List<string>();
            foreach (var pair in list.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = pair.Split(',');
                results.Add(ImportSector(int.Parse(p[0]), int.Parse(p[1])));
            }
            results.Add(SnapSpawnToGround());
            return string.Join("\n", results);
        }

        public static string ImportSector(int col, int row)
        {
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath);
            if (grid == null) { CreateOrUpdateWorldGrid(); grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath); }
            var info = grid.Find(col, row) ?? throw new ArgumentException($"Sector X{col}_Y{row} is not in the manifest.");

            // 1. Copy the GLB (never move/modify the original).
            ProjectSetup.EnsureFolder(TilesDir);
            var fileName = $"Tile_X{col}_Y{row}.glb";
            var src = Path.Combine(SourceRoot, "Meshes_GLB", fileName);
            if (!File.Exists(src)) throw new FileNotFoundException("Tile not found", src);
            var dst = $"{TilesDir}/{fileName}";
            if (!File.Exists(dst) || new FileInfo(dst).Length != new FileInfo(src).Length) File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(dst);
            if (model == null) return $"X{col}_Y{row}: FAILED - glTFast produced no GameObject for {dst} (see Console)";

            // 2. Build the sector scene additively, keep whatever the user has open.
            ProjectSetup.EnsureFolder(SectorScenesDir);
            var scenePath = $"{SectorScenesDir}/{info.SceneName}.unity";
            var existing = SceneManager.GetSceneByPath(scenePath);
            if (existing.IsValid() && existing.isLoaded) EditorSceneManager.CloseScene(existing, true);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            var root = new GameObject(info.SceneName) { tag = GameTags.Sector };
            var sectorRoot = root.AddComponent<SectorRoot>();
            sectorRoot.col = col; sectorRoot.row = row; sectorRoot.sourceFile = $"Gen-map_export/Meshes_GLB/{fileName}";
            SceneManager.MoveGameObjectToScene(root, scene);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            instance.transform.SetParent(root.transform, false);

            // 3. Orientation: game frame is X = east, Z = north. Verify with the terrain bounds against the manifest.
            var orientation = FixOrientation(root, instance, info);

            // 4. Colliders, layers, static flags, shadows.
            var stats = SetupRenderersAndColliders(instance);

            EditorSceneManager.SaveScene(scene, scenePath);
            EditorSceneManager.CloseScene(scene, true);

            // 5. Addressables + grid.
            RegisterAddressableScene(scenePath, info.SceneName);
            info.imported = true; info.scenePath = scenePath; info.sceneAddress = info.SceneName;
            EditorUtility.SetDirty(grid);
            AssetDatabase.SaveAssets();
            return $"X{col}_Y{row}: OK ({new FileInfo(dst).Length / 1048576f:0.0} MB) {orientation}; {stats}";
        }

        static string FixOrientation(GameObject root, GameObject instance, SectorInfo info)
        {
            var terrain = instance.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => TerrainNames.Contains(r.name));
            if (terrain == null) return "orientation: no terrain mesh, left as imported";
            Vector2 expected = info.Center;
            Vector3 c = terrain.bounds.center;
            bool Near(float a, float b) => Mathf.Abs(a - b) < 500f;
            if (Near(c.x, expected.x) && Near(c.z, expected.y)) return "orientation: native (X=east, Z=north)";
            if (Near(c.x, -expected.x) && Near(c.z, -expected.y))
            {
                root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                return "orientation: rotated 180° (glTF→Unity handedness)";
            }
            if (Near(c.x, expected.x) && Near(c.z, -expected.y))
            {
                root.transform.localScale = new Vector3(1f, 1f, -1f);
                return "orientation: Z mirrored (WARNING: check winding)";
            }
            if (Near(c.x, -expected.x) && Near(c.z, expected.y))
            {
                root.transform.localScale = new Vector3(-1f, 1f, 1f);
                return "orientation: X mirrored (WARNING: check winding)";
            }
            return $"orientation: UNEXPECTED terrain centre {c} vs manifest {expected}";
        }

        static string SetupRenderersAndColliders(GameObject instance)
        {
            int terrainL = LayerMask.NameToLayer(GameLayers.Terrain), roadL = LayerMask.NameToLayer(GameLayers.Road),
                buildingL = LayerMask.NameToLayer(GameLayers.Building), propL = LayerMask.NameToLayer(GameLayers.Prop);
            int colliders = 0, renderers = 0, overridden = 0; long tris = 0;
            var overrides = LoadMaterialOverrides();
            foreach (var mf in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                var r = go.GetComponent<MeshRenderer>();
                string n = go.name;
                bool isTerrain = TerrainNames.Contains(n), isRoad = RoadNames.Contains(n), isBuilding = BuildingNames.Contains(n);
                go.layer = isTerrain ? terrainL : isRoad ? roadL : isBuilding ? buildingL : propL;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                if (r != null)
                {
                    renderers++;
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && overrides.TryGetValue(mats[i].name, out var o)) { mats[i] = o; changed = true; }
                    if (changed) { r.sharedMaterials = mats; overridden++; }
                    r.shadowCastingMode = isTerrain || isRoad ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                if (mf.sharedMesh != null)
                {
                    for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris += mf.sharedMesh.GetIndexCount(i) / 3;
                    if (!NoColliderNames.Contains(n) && (isTerrain || isRoad || isBuilding) && go.GetComponent<Collider>() == null)
                    {
                        var mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;
                        colliders++;
                    }
                }
            }
            return $"{renderers} renderers, {tris:N0} triangles, {colliders} mesh colliders, {overridden} material overrides";
        }

        static Dictionary<string, Material> LoadMaterialOverrides()
        {
            var map = new Dictionary<string, Material>();
            if (!AssetDatabase.IsValidFolder(MaterialOverridesDir)) return map;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialOverridesDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null) map[m.name] = m;
            }
            return map;
        }

        /// <summary>Creates the default project overrides (currently: Atlantic water). Existing files are kept.</summary>
        public static string CreateDefaultMaterialOverrides()
        {
            ProjectSetup.EnsureFolder(MaterialOverridesDir);
            var path = MaterialOverridesDir + "/OSM_Water.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return "Overrides: OSM_Water exists";
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "OSM_Water" };
            m.SetColor("_BaseColor", new Color(0.05f, 0.20f, 0.28f));
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, path);
            return "Overrides: created OSM_Water (Atlantic, URP Lit)";
        }

        static void RegisterAddressableScene(string scenePath, string address)
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
            var group = settings.FindGroup(AddressablesGroup) ?? settings.CreateGroup(AddressablesGroup, false, false, true, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var bundled = group.GetSchema<BundledAssetGroupSchema>();
            bundled.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately; // one bundle per sector
            bundled.Compression = BundledAssetGroupSchema.BundleCompressionMode.LZ4;
            var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(scenePath), group, false, false);
            entry.address = address;
            entry.SetLabel("sector", true, true, false);
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
        }

        /// <summary>Raycasts the imported world under PlayerSpawn (Casablanca_Map) and drops it on the ground.</summary>
        public static string SnapSpawnToGround()
        {
            var mapPath = $"{ProjectSetup.ScenesDir}/{SceneNames.CasablancaMap}.unity";
            if (!File.Exists(mapPath)) return "Spawn: Casablanca_Map not created yet";
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath);
            var sector = grid.FindAt(Vector3.zero);
            if (sector == null || !sector.imported) return "Spawn: origin sector not imported";
            var map = EditorSceneManager.OpenScene(mapPath, OpenSceneMode.Single);
            var sectorScene = EditorSceneManager.OpenScene(sector.scenePath, OpenSceneMode.Additive);
            Physics.SyncTransforms();
            var spawn = GameObject.FindGameObjectWithTag(GameTags.SpawnPoint);
            string result;
            var mask = LayerMask.GetMask(GameLayers.Road, GameLayers.Terrain);
            var physicsScene = sectorScene.GetPhysicsScene();
            if (spawn != null && physicsScene.Raycast(new Vector3(spawn.transform.position.x, 2000f, spawn.transform.position.z), Vector3.down, out var hit, 4000f, mask))
            {
                spawn.transform.position = hit.point + Vector3.up * 0.2f;
                EditorSceneManager.MarkSceneDirty(map);
                EditorSceneManager.SaveScene(map);
                result = $"Spawn snapped to {hit.collider.name} at {hit.point}";
            }
            else result = "Spawn: no ground hit (kept placeholder height)";
            EditorSceneManager.CloseScene(sectorScene, true);
            return result;
        }

        /// <summary>
        /// Moves PlayerSpawn (Casablanca_Map, must be the open scene) onto a road near the given local position:
        /// spiral search until the first hit straight down is a Road collider (never a roof). Saves the scene.
        /// </summary>
        public static string PlaceSpawnOnRoad(Vector3 near)
        {
            var grid = AssetDatabase.LoadAssetAtPath<WorldSectorGrid>(ProjectSetup.WorldGridPath);
            var sector = grid.FindAt(near);
            if (sector == null || !sector.imported) return "(spawn: sector not imported, kept)";
            var map = SceneManager.GetActiveScene();
            var sectorScene = SceneManager.GetSceneByPath(sector.scenePath);
            bool opened = false;
            if (!sectorScene.IsValid() || !sectorScene.isLoaded) { sectorScene = EditorSceneManager.OpenScene(sector.scenePath, OpenSceneMode.Additive); opened = true; }
            Physics.SyncTransforms();
            var physics = sectorScene.GetPhysicsScene();
            int road = LayerMask.NameToLayer(GameLayers.Road);
            Vector3? found = null;
            for (int i = 0; i < 4000 && found == null; i++)
            {
                float a = i * 0.35f, r = 0.6f * a; // archimedean spiral, ~2 m spacing
                var p = new Vector3(near.x + Mathf.Cos(a) * r, 3000f, near.z + Mathf.Sin(a) * r);
                if (physics.Raycast(p, Vector3.down, out var hit, 6000f) && hit.collider.gameObject.layer == road && hit.normal.y > 0.95f)
                    found = hit.point;
            }
            var spawn = GameObject.FindGameObjectWithTag(GameTags.SpawnPoint);
            string result;
            if (found.HasValue && spawn != null)
            {
                spawn.transform.position = found.Value + Vector3.up * 0.1f;
                EditorSceneManager.MarkSceneDirty(map);
                EditorSceneManager.SaveScene(map);
                result = $"(spawn on road at {found.Value:F1}, {Vector3.Distance(new Vector3(near.x, 0, near.z), new Vector3(found.Value.x, 0, found.Value.z)):F0} m from target)";
            }
            else result = "(spawn: no road found, kept)";
            if (opened) EditorSceneManager.CloseScene(sectorScene, true);
            return result;
        }

        [MenuItem("GTA/World/Set Map Source Folder...")]
        static void PickSource()
        {
            var p = EditorUtility.OpenFolderPanel("gen-map export folder (contains scene_manifest.json)", SourceRoot, "");
            if (!string.IsNullOrEmpty(p)) SourceRoot = p;
        }
    }
}
