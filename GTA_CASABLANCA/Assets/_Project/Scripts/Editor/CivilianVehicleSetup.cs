using System;
using System.Collections.Generic;
using System.IO;
using GTA.City;
using GTA.Core;
using GTA.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GTA.Editor
{
    /// <summary>
    /// GTA/Vehicles/Build Civilian Cars: drivable prefabs for the models of Tools/Blender/build_vehicles.py (handling,
    /// colliders, seat, exits), the paint colours, and the weighted list of models used by traffic and parking.
    /// </summary>
    public static class CivilianVehicleSetup
    {
        public const string ModelDir = ProjectSetup.Root + "/Art/Vehicles/Civilian";
        public const string MaterialDir = ModelDir + "/Materials";
        public const string PrefabDir = ProjectSetup.Root + "/Prefabs/Vehicles";
        const float TaxiWeight = 0.34f;
        public const float PaintSmoothness = .88f, PaintMetallic = .22f;

        sealed class Spec
        {
            public string name, paints; public VehicleCategory category = VehicleCategory.Car;
            public float weight, mass, top, power = 1f, radius, track, front, rear;   // wheels: Blender axles, front = +Z here
            public float length, width, belt, height, seatZ; public bool parks = true; public float minRoadHalf, camera = 1f; public bool race; public int spokes = 5;
        }

        static readonly Spec[] Specs =
        {
            new() { name = "Hatch", weight = .20f, mass = 1000, top = 34, radius = .30f, track = .73f, front = 1.18f, rear = -1.17f, length = 3.72f, width = 1.66f, belt = .98f, height = 1.49f, seatZ = .05f, paints = "White Silver Blue Yellow Green Orange Red" },
            new() { name = "Sedan", weight = .15f, mass = 1300, top = 39, radius = .32f, track = .76f, front = 1.42f, rear = -1.38f, length = 4.60f, width = 1.74f, belt = .97f, height = 1.44f, seatZ = .05f, paints = "Black Silver Grey Navy White Beige Burgundy" },
            new() { name = "GrandTaxi", weight = .08f, mass = 1350, top = 37, radius = .32f, track = .76f, front = 1.42f, rear = -1.38f, length = 4.60f, width = 1.74f, belt = .97f, height = 1.44f, seatZ = .05f, paints = "White", category = VehicleCategory.Taxi },
            new() { name = "Suv", weight = .11f, mass = 1700, top = 38, radius = .37f, track = .80f, front = 1.32f, rear = -1.32f, length = 4.40f, width = 1.84f, belt = 1.15f, height = 1.70f, seatZ = .1f, paints = "Black White Grey Navy Burgundy Beige", camera = 1.1f },
            new() { name = "Van", weight = .08f, mass = 1900, top = 32, power = .85f, radius = .34f, track = .82f, front = 1.62f, rear = -1.55f, length = 5.0f, width = 1.92f, belt = 1.26f, height = 2.15f, seatZ = .75f, paints = "White White Silver Blue", camera = 1.25f, minRoadHalf = 5f },
            new() { name = "Bus", weight = .04f, mass = 8000, top = 24, power = .6f, radius = .48f, track = 1.06f, front = 2.75f, rear = -2.55f, length = 9.85f, width = 2.5f, belt = 1.15f, height = 2.88f, seatZ = 3.9f, paints = "BusBlue BusGreen", parks = false, category = VehicleCategory.Bus, camera = 1.9f, minRoadHalf = 6.2f },
            // race cars: never in the traffic, a few parked, two waiting near the start (PlaceRaceCars)
            new() { name = "Lynx", weight = .03f, mass = 1350, top = 100, power = 1.42f, radius = .355f, track = .86f, front = 1.36f, rear = -1.36f, length = 4.62f, width = 2.02f, belt = .90f, height = 1.16f, seatZ = .05f, paints = "LynxRed White HyperBlue", race = true },
            new() { name = "Vortex", weight = .02f, mass = 1300, top = 106, power = 1.48f, radius = .355f, track = .86f, front = 1.36f, rear = -1.36f, length = 4.66f, width = 2.02f, belt = .90f, height = 1.15f, seatZ = .05f, paints = "VortexGrey White LynxRed", race = true, spokes = 8 },
            // two-tone hypercar (build_hyper.py): the paint is the front half, the rest is always black
            new() { name = "Hyper", weight = .02f, mass = 1500, top = 112, power = 1.50f, radius = .35f, track = .85f, front = 1.37f, rear = -1.34f, length = 4.56f, width = 2.00f, belt = .92f, height = 1.20f, seatZ = -.1f, paints = "HyperBlue LynxRed White", race = true },
        };

        static readonly Spec Police = new() { name = "Police", mass = 1350, top = 41, power = 1.15f, radius = .32f, track = .76f, front = 1.42f, rear = -1.38f, length = 4.60f, width = 1.74f, belt = .97f, height = 1.44f, seatZ = .05f, category = VehicleCategory.Police };

        static readonly Dictionary<string, Color> Paints = new()
        {
            ["White"] = new(.86f, .86f, .84f), ["Silver"] = new(.58f, .60f, .62f), ["Grey"] = new(.24f, .25f, .27f), ["Black"] = new(.035f, .035f, .04f),
            ["Blue"] = new(.10f, .26f, .52f), ["Navy"] = new(.04f, .08f, .20f), ["Yellow"] = new(.86f, .62f, .10f), ["Green"] = new(.12f, .34f, .22f),
            ["Orange"] = new(.80f, .30f, .07f), ["Red"] = new(.58f, .06f, .05f), ["Burgundy"] = new(.26f, .03f, .06f), ["Beige"] = new(.68f, .60f, .46f),
            ["HyperBlue"] = new(.01f, .36f, .82f), ["LynxRed"] = new(.66f, .045f, .012f), ["VortexGrey"] = new(.36f, .37f, .39f),
            ["BusBlue"] = new(.10f, .34f, .60f), ["BusGreen"] = new(.10f, .42f, .30f),
        };

        [MenuItem("GTA/Vehicles/Build Civilian Cars")]
        public static string BuildAll()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CityConfig>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:CityConfig")[0]));
            cfg.cars = BuildModels(cfg.taxiPrefab);
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            return $"Cars: {string.Join(", ", Array.ConvertAll(cfg.cars, c => $"{c.prefab.name} {c.weight:0.00} x{c.paints.Length}"))}";
        }

        public static CityConfig.CarModel[] BuildModels(GameObject taxi)
        {
            ProjectSetup.EnsureFolder(MaterialDir); ProjectSetup.EnsureFolder(PrefabDir);
            var list = new List<CityConfig.CarModel> { new() { prefab = taxi, weight = TaxiWeight, parks = true, paints = new Material[0] } };
            foreach (var s in Specs)
                list.Add(new CityConfig.CarModel { prefab = BuildPrefab(s), weight = s.weight, parks = s.parks, traffic = !s.race, minRoadHalf = s.minRoadHalf, paints = Array.ConvertAll(s.paints.Split(' '), Paint) });
            return list.ToArray();
        }

        static Material Paint(string n) => Mat("Paint_" + n, Paints[n], PaintSmoothness, PaintMetallic);
        static Material Part(string slot) => slot switch
        {
            "VEH_Glass" => Mat("Car_Glass", new Color(.03f, .04f, .05f), .96f, 0f),
            "VEH_Black" => Mat("Car_Black", new Color(.03f, .03f, .032f), .35f, 0f),
            "VEH_Tyre" => Mat("Car_Tyre", new Color(.025f, .025f, .025f), .1f, 0f),
            "VEH_Chrome" => Mat("Car_Chrome", new Color(.62f, .63f, .65f), .75f, .85f),
            "VEH_Lamp" => Mat("Car_Lamp", new Color(.9f, .9f, .86f), .9f, 0f),
            "VEH_RedLamp" => Mat("Car_RedLamp", new Color(.5f, .02f, .02f), .85f, 0f),
            "VEH_Amber" => Mat("Car_Amber", new Color(.85f, .35f, .04f), .85f, 0f),
            "VEH_Plate" => Mat("Car_Plate", new Color(.85f, .85f, .82f), .4f, 0f),
            "VEH_Paint" => Paint("Silver"),
            "VEH_BlueL" or "VEH_BlueR" => Mat("Police_LightOff", new Color(.02f, .07f, .30f), .9f, 0f),
            "VEH_Stripe" => Mat("Police_Stripe", new Color(.02f, .06f, .25f), .5f, 0f),
            "VEH_Gloss" => Mat("Hyper_Gloss", new Color(.010f, .010f, .012f), .93f, .1f),
            "VEH_Silver" => Mat("Hyper_Silver", new Color(.74f, .75f, .77f), .85f, .3f),
            "VEH_Accent" => Mat("Race_Accent", new Color(.70f, .015f, .015f), .70f, 0f),
            _ => throw new Exception("Unknown material slot " + slot),
        };

        /// <summary>One material for a whole wheel: a strip of swatches, in the order of PALETTE in Tools/Blender/car_wheels.py.</summary>
        static Material WheelMaterial()
        {
            var m = Mat("Car_Wheel", Color.white, 1f, 1f);
            if (m.GetTexture("_BaseMap") != null && m.GetTexture("_MetallicGlossMap") != null) return m;
            var parts = Array.ConvertAll(new[] { "VEH_Tyre", "VEH_Chrome", "VEH_Black", "VEH_Gloss", "VEH_Silver", "VEH_Accent" }, Part);
            m.SetTexture("_BaseMap", Strip("Car_Wheel_BaseColor", true, p => p.GetColor("_BaseColor")));
            m.SetTexture("_MetallicGlossMap", Strip("Car_Wheel_MetallicSmoothness", false, p => { float v = p.GetFloat("_Metallic"); return new Color(v, v, v, p.GetFloat("_Smoothness")); }));
            m.EnableKeyword("_METALLICSPECGLOSSMAP"); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/Car_Wheel.mat");

            Texture2D Strip(string name, bool srgb, Func<Material, Color> pick)
            {
                var path = $"{MaterialDir}/{name}.png"; var t = new Texture2D(parts.Length, 1, TextureFormat.RGBA32, false, !srgb);
                t.SetPixels(Array.ConvertAll(parts, p => pick(p))); File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.sRGBTexture = srgb; ti.mipmapEnabled = false; ti.filterMode = FilterMode.Point; ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }

        static Material Mat(string name, Color c, float smooth, float metal)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); m.enableInstancing = true;
            WeatheredSetup.Finish(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject BuildPrefab(Spec s)
        {
            var fbx = $"{ModelDir}/{s.name}.fbx";
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter mi) throw new FileNotFoundException(fbx);
            mi.bakeAxisConversion = true; mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.importCameras = mi.importLights = false; mi.isReadable = false; mi.SaveAndReimport();

            var wheel = WheelMaterial();                     // before anything is instantiated: the first time, it imports its textures
            int layer = LayerMask.NameToLayer(GameLayers.Vehicle);
            var root = new GameObject(s.name) { tag = GameTags.Vehicle, layer = layer };
            root.AddComponent<Rigidbody>().mass = s.mass;
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0, (s.belt + .5f) * .5f, 0); body.size = new Vector3(s.width, s.belt - .5f + .1f, s.length);
            var cabin = root.AddComponent<BoxCollider>();
            bool boxy = s.name is "Van" or "Bus";
            float cabinLength = s.name == "Bus" ? s.length - .1f : boxy ? s.length * .66f : s.length * .46f;
            cabin.center = new Vector3(0, (s.height + s.belt) * .5f, s.name == "Bus" ? 0 : boxy ? -s.length * .16f : -s.length * .08f);
            cabin.size = new Vector3(s.width * (boxy ? .92f : .78f), s.height - s.belt, cabinLength);

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            visual.name = "Model"; visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0, 180, 0);      // same export convention as the taxi
            var mr = visual.GetComponentInChildren<MeshRenderer>();
            var mats = mr.sharedMaterials;
            if (mats[0].name != "VEH_Paint") throw new Exception($"{s.name}: slot 0 is {mats[0].name}, expected VEH_Paint");
            mr.sharedMaterials = Array.ConvertAll(mats, m => Part(m.name));
            var turning = Array.FindAll(visual.GetComponentsInChildren<MeshRenderer>(), r => r.name.StartsWith("Wheel_"));
            if (mr.transform != visual.transform || turning.Length != 4) throw new Exception($"{s.name}: expected the body at the root and four wheels under it, found {turning.Length}");
            foreach (var r in visual.GetComponentsInChildren<MeshRenderer>()) if (r != mr) r.sharedMaterial = wheel;

            Transform Child(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(root.transform, false); t.localPosition = p; return t; }
            float door = s.width * .5f + .55f, floor = s.name == "Bus" ? .5f : s.belt - .42f;
            var seat = Child("DriverSeat", new Vector3(-s.width * .21f, floor, s.seatZ));
            var cam = Child("CameraTarget", new Vector3(0, s.height * .88f, 0));
            var exits = new[] { Child("ExitLeft", new Vector3(-door, .05f, s.seatZ + .15f)), Child("ExitRight", new Vector3(door, .05f, s.seatZ + .15f)), Child("ExitRear", new Vector3(0, .05f, -s.length * .5f - .75f)) };
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            // suspension scaled with the mass, wheel origins placed so that the car settles with its tyres on the ground
            float k = s.mass / 1250f, spring = 38000f * k, rest = .30f, axle = rest + s.radius - s.mass * 9.81f / (4f * spring);
            var so = new SerializedObject(root.AddComponent<VehicleController>());
            so.FindProperty("category").enumValueIndex = (int)s.category;
            so.FindProperty("driverSeat").objectReferenceValue = seat; so.FindProperty("cameraTarget").objectReferenceValue = cam;
            var ep = so.FindProperty("exitPoints"); ep.arraySize = 3;
            for (int i = 0; i < 3; i++) ep.GetArrayElementAtIndex(i).objectReferenceValue = exits[i];
            var w = so.FindProperty("wheels"); w.arraySize = 4;
            for (int i = 0; i < 4; i++) w.GetArrayElementAtIndex(i).vector3Value = new Vector3(i % 2 == 0 ? -s.track : s.track, axle, i < 2 ? s.front : s.rear);
            so.FindProperty("wheelRadius").floatValue = s.radius;
            so.FindProperty("spokes").intValue = s.spokes;
            so.FindProperty("restLength").floatValue = rest;
            so.FindProperty("spring").floatValue = spring; so.FindProperty("damper").floatValue = 4200f * k;
            so.FindProperty("maxSpeed").floatValue = s.top;
            so.FindProperty("engineForce").floatValue = 14000f * k * s.power; so.FindProperty("brakeForce").floatValue = 16000f * k;
            so.FindProperty("downforce").floatValue = 2.5f * k;
            so.FindProperty("centerOfMass").vector3Value = new Vector3(0, s.name == "Bus" ? .5f : .35f, .05f);
            so.FindProperty("halfLength").floatValue = s.length * .5f; so.FindProperty("halfWidth").floatValue = s.width * .5f;
            so.FindProperty("cameraScale").floatValue = s.camera;
            so.FindProperty("groundMask").intValue = LayerMask.GetMask("Default", GameLayers.Terrain, GameLayers.Road, GameLayers.Building, GameLayers.Prop);
            if (s.race)
            {   // stiff, glued to the road, steering held back at speed
                axle = rest + s.radius - s.mass * 9.81f / (4f * spring * 2.5f);
                for (int i = 0; i < 4; i++) w.GetArrayElementAtIndex(i).vector3Value = new Vector3(i % 2 == 0 ? -s.track : s.track, axle, i < 2 ? s.front : s.rear);
                so.FindProperty("spring").floatValue = spring * 2.5f; so.FindProperty("damper").floatValue = 4200f * k * 2f; so.FindProperty("maxStrut").floatValue = 5f;
                so.FindProperty("grip").floatValue = 2.3f; so.FindProperty("brakeForce").floatValue = 26000f * k; so.FindProperty("downforce").floatValue = 1.4f * k;
                so.FindProperty("steerAngleHigh").floatValue = 5f; so.FindProperty("steerToGrip").floatValue = 1.15f; so.FindProperty("centerOfMass").vector3Value = new Vector3(0, .22f, 0f);
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{s.name}.prefab");
            Object.DestroyImmediate(root);
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>())
                if (Array.IndexOf(r.sharedMaterials, null) >= 0) throw new Exception($"{s.name}: {r.name} lost a material that was just created. Run the build once more.");
            return prefab;
        }

        /// <summary>One race car of each model waiting by the start, along the boulevard (a straight of 1.2 km). Not streamed: they are always there.</summary>
        [MenuItem("GTA/Vehicles/Place Race Cars In City")]
        public static string PlaceRaceCars()
        {
            var scene = EditorSceneManager.OpenScene($"{ProjectSetup.ScenesDir}/{SceneNames.CityMain}.unity", OpenSceneMode.Single);
            AddRaceCars(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "Race cars by the start";
        }

        public static void AddRaceCars()
        {
            var old = GameObject.Find("Race Cars"); if (old != null) Object.DestroyImmediate(old);
            var host = new GameObject("Race Cars").transform; float x = 90f;
            foreach (var (model, paint) in new[] { ("Hyper", "HyperBlue"), ("Lynx", "LynxRed"), ("Vortex", "VortexGrey") })
            {
                var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{model}.prefab"), host);
                car.transform.SetPositionAndRotation(new Vector3(x, 0.02f, 160.6f), Quaternion.Euler(0f, -115f, 0f)); x -= 8f;       // nose out: each one leaves without touching the next
                var mr = car.GetComponentInChildren<MeshRenderer>(); var mats = mr.sharedMaterials; mats[0] = Paint(paint); mr.sharedMaterials = mats;
            }
        }

        /// <summary>The police car prefab, and a PoliceManager in City_Main wired to the HUD.</summary>
        [MenuItem("GTA/Police/Build Police")]
        public static string BuildPolice()
        {
            var scene = EditorSceneManager.OpenScene($"{ProjectSetup.ScenesDir}/{SceneNames.CityMain}.unity", OpenSceneMode.Single);
            var hud = Object.FindAnyObjectByType<GTA.UI.GameHud>();
            var police = Object.FindAnyObjectByType<GTA.Police.PoliceManager>();
            if (police == null) police = new GameObject("Police").AddComponent<GTA.Police.PoliceManager>();
            WirePolice(police, hud, hud.config);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{police.policePrefab.name}: wired in City_Main";
        }

        public static void WirePolice(GTA.Police.PoliceManager police, GTA.UI.GameHud hud, CityConfig cfg)
        {
            police.config = cfg; police.policePrefab = BuildPolicePrefab(); hud.police = police;
            EditorUtility.SetDirty(police); EditorUtility.SetDirty(hud);
        }

        static GameObject BuildPolicePrefab()
        {
            var path = AssetDatabase.GetAssetPath(BuildPrefab(Police));
            var on = Mat("Police_LightOn", new Color(.10f, .30f, 1f), .9f, 0f);
            on.EnableKeyword("_EMISSION"); on.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; on.SetColor("_EmissionColor", new Color(.15f, .45f, 1f) * 6f);
            EditorUtility.SetDirty(on); AssetDatabase.SaveAssets();
            var slots = Array.ConvertAll(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/Police.fbx").GetComponentInChildren<MeshRenderer>().sharedMaterials, m => m.name);
            var root = PrefabUtility.LoadPrefabContents(path);
            root.tag = GameTags.Police;
            var mr = root.GetComponentInChildren<MeshRenderer>(); var mats = mr.sharedMaterials; mats[0] = Paint("White"); mr.sharedMaterials = mats;
            var so = new SerializedObject(root.AddComponent<GTA.Police.PoliceCar>());
            so.FindProperty("lightOn").objectReferenceValue = on; so.FindProperty("lightOff").objectReferenceValue = Part("VEH_BlueL");
            so.FindProperty("leftSlot").intValue = Array.IndexOf(slots, "VEH_BlueL"); so.FindProperty("rightSlot").intValue = Array.IndexOf(slots, "VEH_BlueR");
            if (so.FindProperty("leftSlot").intValue < 0 || so.FindProperty("rightSlot").intValue < 0) throw new Exception("Police.fbx has no light bar slots");
            so.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            return prefab;
        }

        /// <summary>Puts the current pedestrian prefabs in City_Main.</summary>
        [MenuItem("GTA/NPC/Refresh Pedestrians In City")]
        public static string RefreshPedestrians()
        {
            string built = NpcSetup.BuildPrefabs();
            var scene = EditorSceneManager.OpenScene($"{ProjectSetup.ScenesDir}/{SceneNames.CityMain}.unity", OpenSceneMode.Single);
            var peds = Object.FindAnyObjectByType<GTA.NPC.PedestrianManager>();
            peds.prefabs = NpcSetup.LoadPrefabs();
            EditorUtility.SetDirty(peds); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{built}; City_Main uses {peds.prefabs.Length}";
        }
    }
}
