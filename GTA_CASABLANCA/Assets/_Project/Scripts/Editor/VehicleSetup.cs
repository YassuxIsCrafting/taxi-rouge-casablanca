using System.IO;
using GTA.City;
using GTA.Core;
using GTA.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTA.Editor
{
    /// <summary>
    /// GTA/Vehicles/Build Vehicles: the drivable taxi prefab (Meshy model + VehicleController, colliders, seat,
    /// exit points, camera target) and the Vehicle_Test scene (player, taxi, ramp, kerb and walls). Idempotent.
    /// </summary>
    public static class VehicleSetup
    {
        public const string PrefabPath = ProjectSetup.Root + "/Prefabs/Vehicles/Taxi.prefab";

        [MenuItem("GTA/Vehicles/Build Vehicles (taxi prefab, Vehicle_Test)")]
        public static string BuildAll() => BuildTaxiPrefab() + "\n" + BuildTestScene();

        public static string BuildTaxiPrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(City.CitySetup.TaxiPath);
            if (model == null) throw new FileNotFoundException(City.CitySetup.TaxiPath);
            int layer = LayerMask.NameToLayer(GameLayers.Vehicle);

            var root = new GameObject("Taxi") { tag = GameTags.Vehicle, layer = layer };
            var rb = root.AddComponent<Rigidbody>(); rb.mass = 1250f;
            var body = root.AddComponent<BoxCollider>(); body.center = new Vector3(0f, 0.98f, 0f); body.size = new Vector3(1.85f, 0.8f, 3.85f);
            var roof = root.AddComponent<BoxCollider>(); roof.center = new Vector3(0f, 1.45f, -0.2f); roof.size = new Vector3(1.6f, 0.38f, 2.1f);

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Model";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // the prop export faces -Z: turn it to the car's +Z forward
            var mat = City.CitySetup.TaxiMaterial();
            foreach (var r in visual.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;

            Transform Child(string name, Vector3 local)
            {
                var t = new GameObject(name).transform; t.SetParent(root.transform, false); t.localPosition = local; return t;
            }
            var seat = Child("DriverSeat", new Vector3(-0.38f, 0.55f, 0.1f));
            var camTarget = Child("CameraTarget", new Vector3(0f, 1.3f, 0f));
            var exits = new[] { Child("ExitLeft", new Vector3(-1.45f, 0.05f, 0.25f)), Child("ExitRight", new Vector3(1.45f, 0.05f, 0.25f)), Child("ExitRear", new Vector3(0f, 0.05f, -2.7f)) };
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            var vc = root.AddComponent<VehicleController>();
            var so = new SerializedObject(vc);
            so.FindProperty("category").enumValueIndex = (int)VehicleCategory.Taxi;
            so.FindProperty("driverSeat").objectReferenceValue = seat;
            so.FindProperty("cameraTarget").objectReferenceValue = camTarget;
            var ep = so.FindProperty("exitPoints"); ep.arraySize = exits.Length;
            for (int i = 0; i < exits.Length; i++) ep.GetArrayElementAtIndex(i).objectReferenceValue = exits[i];
            so.FindProperty("groundMask").intValue = LayerMask.GetMask("Default", GameLayers.Terrain, GameLayers.Road, GameLayers.Building, GameLayers.Prop);
            so.ApplyModifiedPropertiesWithoutUndo();

            ProjectSetup.EnsureFolder(Path.GetDirectoryName(PrefabPath)!.Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return "Prefab " + PrefabPath;
        }

        public static string BuildTestScene()
        {
            string player = PlayerSetup.PlaceInScene(SceneNames.VehicleTest, false);
            var scenePath = $"{ProjectSetup.ScenesDir}/{SceneNames.VehicleTest}.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var g in scene.GetRootGameObjects())
                if (g.name.StartsWith("TEST_") && g.name != "TEST_Ground" || g.name == "Taxi") Object.DestroyImmediate(g);

            var spawn = GameObject.FindGameObjectWithTag(GameTags.SpawnPoint).transform.position;
            var taxi = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            taxi.transform.SetPositionAndRotation(new Vector3(spawn.x + 2.5f, spawn.y, spawn.z + 4f), Quaternion.identity);

            void Block(string name, Vector3 pos, Vector3 size, Vector3 euler)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name; g.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler)); g.transform.localScale = size;
                g.layer = LayerMask.NameToLayer(GameLayers.Road);
                SceneManager.MoveGameObjectToScene(g, scene);
            }
            // TEST ONLY primitives: a kerb to climb, a ramp to jump, walls to crash into
            Block("TEST_Kerb", new Vector3(spawn.x, 0.075f, spawn.z + 60f), new Vector3(30f, 0.15f, 6f), Vector3.zero);
            Block("TEST_Ramp", new Vector3(spawn.x - 40f, 0.9f, spawn.z + 80f), new Vector3(8f, 0.3f, 14f), new Vector3(-8f, 0f, 0f));
            Block("TEST_WallA", new Vector3(spawn.x + 40f, 1.5f, spawn.z + 120f), new Vector3(20f, 3f, 1f), Vector3.zero);
            Block("TEST_WallB", new Vector3(spawn.x - 60f, 1.5f, spawn.z + 30f), new Vector3(1f, 3f, 20f), Vector3.zero);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Vehicle_Test: taxi at {taxi.transform.position} | {player}";
        }
    }
}
