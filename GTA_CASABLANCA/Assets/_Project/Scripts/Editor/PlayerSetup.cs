using System.Collections.Generic;
using System.IO;
using GTA.Core;
using GTA.Player;
using GTA.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GTA.Editor
{
    /// <summary>
    /// Builds the playable protagonist: Animator Controller, Player prefab, Cinemachine 3 camera rig,
    /// and places them in Casablanca_Map and Player_Test. Idempotent (GTA/Player/Build Player).
    /// </summary>
    public static class PlayerSetup
    {
        public const string ModelPath = ProjectSetup.Root + "/Art/Characters/Protagonist/Protagonist.fbx";
        public const string ControllerPath = ProjectSetup.Root + "/Animations/Protagonist.controller";
        public const string PrefabPath = ProjectSetup.Root + "/Prefabs/Characters/Player.prefab";
        public const string InputPath = ProjectSetup.Root + "/Settings/Input/InputSystem_Actions.inputactions";

        // Place Mohammed V, downtown Casablanca (33.5928 N, 7.6187 W) — the default on-foot spawn.
        public const double SpawnLat = 33.5928, SpawnLon = -7.6187;

        [MenuItem("GTA/Player/Build Player (controller, prefab, scenes)")]
        public static string BuildAll()
        {
            var log = new List<string> { ProtagonistAssetSetup.Configure(), BuildAnimatorController(), BuildPrefab() };
            log.Add(PlaceInScene(SceneNames.PlayerTest, false));
            if (File.Exists($"{ProjectSetup.ScenesDir}/{SceneNames.CityMain}.unity")) log.Add(PlaceInScene(SceneNames.CityMain, false));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static AnimationClip Clip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
                if (o is AnimationClip c && c.name == name) return c;
            throw new FileNotFoundException($"Clip '{name}' not found in {ModelPath}");
        }

        public static string BuildAnimatorController()
        {
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(ControllerPath)!.Replace('\\', '/'));
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            var p = ac.parameters; p[1].defaultBool = true; ac.parameters = p;

            var sm = ac.layers[0].stateMachine;
            var loco = ac.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Walk"), 1.7f);
            tree.AddChild(Clip("Run"), 5.2f);
            sm.defaultState = loco;

            var jump = sm.AddState("Jump"); jump.motion = Clip("Jump");
            var fall = sm.AddState("Fall"); fall.motion = Clip("Fall");

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur)
            {
                var t = from.AddTransition(to); t.hasExitTime = false; t.duration = dur; return t;
            }
            var t1 = T(loco, jump, 0.08f); t1.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); t1.AddCondition(AnimatorConditionMode.Greater, 0.5f, "VerticalSpeed");
            var t2 = T(loco, fall, 0.2f); t2.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); t2.AddCondition(AnimatorConditionMode.Less, -4f, "VerticalSpeed");
            var t3 = T(jump, fall, 0.25f); t3.AddCondition(AnimatorConditionMode.Less, -1f, "VerticalSpeed");
            var t4 = T(jump, loco, 0.1f); t4.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); t4.AddCondition(AnimatorConditionMode.Less, 0.1f, "VerticalSpeed");
            var t5 = T(fall, loco, 0.12f); t5.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            var layers = ac.layers; layers[0].iKPass = true; ac.layers = layers; // FootIK
            AssetDatabase.SaveAssets();
            return "Animator: Locomotion blend (Idle 0 / Walk 1.7 / Run 5.2 m/s), Jump, Fall, IK pass";
        }

        public static string BuildPrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath) ?? FindAvatar();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);

            var root = new GameObject("Player") { tag = "Player" };
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Model";
            visual.transform.SetParent(root.transform, false);
            var anim = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var camTarget = new GameObject("CameraTarget").transform;
            camTarget.SetParent(root.transform, false);
            camTarget.localPosition = new Vector3(0f, 1.55f, 0f);

            var pc = root.AddComponent<PlayerCharacterController>();
            var so = new SerializedObject(pc);
            so.FindProperty("actions").objectReferenceValue = input;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("groundMask").intValue = LayerMask.GetMask("Default", GameLayers.Terrain, GameLayers.Road, GameLayers.Building, GameLayers.Prop);
            so.ApplyModifiedPropertiesWithoutUndo();

            var ik = visual.AddComponent<FootIK>();
            var iso = new SerializedObject(ik);
            iso.FindProperty("controller").objectReferenceValue = pc;
            iso.FindProperty("groundMask").intValue = LayerMask.GetMask("Default", GameLayers.Terrain, GameLayers.Road, GameLayers.Building, GameLayers.Prop);
            iso.ApplyModifiedPropertiesWithoutUndo();

            var pvi = root.AddComponent<PlayerVehicleInteraction>();
            var pso = new SerializedObject(pvi); pso.FindProperty("actions").objectReferenceValue = input; pso.ApplyModifiedPropertiesWithoutUndo();

            var st = root.AddComponent<StreamingTarget>();
            var sso = new SerializedObject(st); sso.FindProperty("priority").intValue = 10; sso.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, LayerMask.NameToLayer(GameLayers.Player));
            ProjectSetup.EnsureFolder(Path.GetDirectoryName(PrefabPath)!.Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return $"Prefab: {PrefabPath} (avatar {(avatar != null && avatar.isHuman ? "humanoid" : "MISSING")})";
        }

        static Avatar FindAvatar()
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ModelPath)) if (o is Avatar a) return a;
            return null;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursively(c.gameObject, layer);
        }

        /// <summary>Adds (or replaces) the Player + camera rig in a scene, at its PlayerSpawn.</summary>
        public static string PlaceInScene(string sceneName, bool snapSpawnDowntown)
        {
            var scenePath = $"{ProjectSetup.ScenesDir}/{sceneName}.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string spawnNote = "";
            if (snapSpawnDowntown) spawnNote = MapSectorImporter.PlaceSpawnOnRoad(GeoReference.Casablanca.GeoToLocal(SpawnLat, SpawnLon));
            scene = SceneManager.GetSceneByPath(scenePath);
            SceneManager.SetActiveScene(scene);

            foreach (var old in new[] { "Player", "Player Camera", "TEST_Kerb", "TEST_Ramp", "TEST_Stairs" })
            {
                var o = FindRoot(scene, old);
                if (o != null) Object.DestroyImmediate(o);
            }

            if (sceneName == SceneNames.PlayerTest) BuildTestObstacles(scene);
            var spawn = FindRoot(scene, "PlayerSpawn");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (spawn != null) player.transform.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
            var pc = player.GetComponent<PlayerCharacterController>();
            var camTarget = player.transform.Find("CameraTarget");

            // Cinemachine 3 third-person rig
            var rig = new GameObject("Player Camera");
            SceneManager.MoveGameObjectToScene(rig, scene);
            var vcam = rig.AddComponent<CinemachineCamera>();
            vcam.Follow = camTarget; vcam.LookAt = camTarget;
            var lens = vcam.Lens; lens.FieldOfView = 60f; lens.NearClipPlane = 0.2f; lens.FarClipPlane = 6000f; vcam.Lens = lens;
            var orbit = rig.AddComponent<CinemachineOrbitalFollow>();
            orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbit.Radius = 4.2f;
            orbit.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            orbit.HorizontalAxis.Range = new Vector2(-180f, 180f); orbit.HorizontalAxis.Wrap = true;
            orbit.VerticalAxis.Range = new Vector2(-15f, 60f); orbit.VerticalAxis.Value = 14f; orbit.VerticalAxis.Center = 14f;
            orbit.RadialAxis.Value = 1f;
            var composer = rig.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.3f, 0.3f);
            var deocc = rig.AddComponent<CinemachineDeoccluder>();
            deocc.CollideAgainst = LayerMask.GetMask(GameLayers.Building, GameLayers.Terrain, GameLayers.Road, GameLayers.Prop);
            deocc.MinimumDistanceFromTarget = 0.4f;
            var avoid = deocc.AvoidObstacles; avoid.Enabled = true; avoid.CameraRadius = 0.25f; avoid.DistanceLimit = 0f;
            avoid.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
            avoid.SmoothingTime = 0.1f; avoid.Damping = 0.2f; avoid.DampingWhenOccluded = 0f;
            deocc.AvoidObstacles = avoid;
            var camInput = rig.AddComponent<ThirdPersonCameraInput>();
            var ci = new SerializedObject(camInput);
            ci.FindProperty("actions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            ci.FindProperty("orbital").objectReferenceValue = orbit;
            ci.FindProperty("recenterTarget").objectReferenceValue = player.transform;
            ci.ApplyModifiedPropertiesWithoutUndo();
            if (spawn != null) rig.transform.position = spawn.transform.position + new Vector3(0, 2.5f, -4f);

            // Main camera: Cinemachine brain + optional dev fly camera (F1)
            var mainCam = FindRoot(scene, "Main Camera");
            if (mainCam != null)
            {
                var brain = mainCam.GetComponent<CinemachineBrain>() ?? mainCam.AddComponent<CinemachineBrain>();
                var fly = mainCam.GetComponent<DevFlyCamera>() ?? mainCam.AddComponent<DevFlyCamera>();
                fly.enabled = false;
                var st = mainCam.GetComponent<StreamingTarget>();
                if (st != null) Object.DestroyImmediate(st);
                var toggle = mainCam.GetComponent<DevCameraToggle>() ?? mainCam.AddComponent<DevCameraToggle>();
                var t = new SerializedObject(toggle);
                t.FindProperty("brain").objectReferenceValue = brain;
                t.FindProperty("devCamera").objectReferenceValue = fly;
                t.FindProperty("player").objectReferenceValue = pc;
                t.FindProperty("cameraInput").objectReferenceValue = camInput;
                t.ApplyModifiedPropertiesWithoutUndo();
                var c = mainCam.GetComponent<Camera>(); c.nearClipPlane = 0.2f;
                mainCam.transform.SetPositionAndRotation(rig.transform.position, Quaternion.LookRotation(player.transform.position - rig.transform.position));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{sceneName}: Player at {player.transform.position:F1} + Cinemachine rig {spawnNote}";
        }

        /// <summary>TEST ONLY primitives (Player_Test): kerb, 15° ramp and stairs to exercise foot IK and step offset.</summary>
        static void BuildTestObstacles(Scene scene)
        {
            GameObject Block(string name, Vector3 pos, Vector3 size, Vector3 euler)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name; g.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler)); g.transform.localScale = size;
                g.layer = LayerMask.NameToLayer(GameLayers.Road);
                SceneManager.MoveGameObjectToScene(g, scene);
                return g;
            }
            Block("TEST_Kerb", new Vector3(0f, 0.075f, 6f), new Vector3(8f, 0.15f, 3f), Vector3.zero);
            var ramp = Block("TEST_Ramp", new Vector3(-8f, 0.9f, 6f), new Vector3(4f, 0.2f, 7f), new Vector3(-15f, 0f, 0f));
            var stairs = new GameObject("TEST_Stairs"); SceneManager.MoveGameObjectToScene(stairs, scene);
            for (int i = 0; i < 8; i++)
                Block($"Step{i}", new Vector3(8f, 0.09f * (i + 1), 4f + i * 0.3f), new Vector3(3f, 0.18f * (i + 1), 0.3f), Vector3.zero)
                    .transform.SetParent(stairs.transform, true);
        }

        static GameObject FindRoot(Scene s, string name)
        {
            foreach (var g in s.GetRootGameObjects()) if (g.name == name) return g;
            return null;
        }
    }
}
