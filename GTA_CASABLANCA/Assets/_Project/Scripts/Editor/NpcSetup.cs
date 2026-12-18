using System.Collections.Generic;
using System.IO;
using GTA.Core;
using GTA.NPC;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>GTA/NPC/Build Pedestrian Prefabs: one prefab per Art/Characters/Pedestrians/Ped_*.fbx (agent, capsule, Animator).</summary>
    public static class NpcSetup
    {
        public const string ModelDir = ProjectSetup.Root + "/Art/Characters/Pedestrians";
        public const string PrefabDir = ProjectSetup.Root + "/Prefabs/Characters/Pedestrians";

        [MenuItem("GTA/NPC/Build Pedestrian Prefabs")]
        public static string BuildPrefabs()
        {
            ProjectSetup.EnsureFolder(PrefabDir);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerSetup.ControllerPath);
            int layer = LayerMask.NameToLayer(GameLayers.NPC), n = 0;
            foreach (var path in Directory.GetFiles(ModelDir, "Ped_*.fbx"))
            {
                var p = path.Replace('\\', '/');
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Avatar avatar = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p)) if (o is Avatar a) avatar = a;
                var root = new GameObject(Path.GetFileNameWithoutExtension(p)) { tag = GameTags.NPC, layer = layer };
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 75f;
                rb.interpolation = RigidbodyInterpolation.Interpolate; rb.constraints = RigidbodyConstraints.FreezeRotation;
                var col = root.AddComponent<CapsuleCollider>(); col.height = 1.8f; col.radius = 0.3f; col.center = new Vector3(0f, 0.9f, 0f);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                visual.name = "Model"; visual.transform.SetParent(root.transform, false);
                var anim = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
                anim.avatar = avatar; anim.runtimeAnimatorController = controller; anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullCompletely;
                foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.quality = SkinQuality.Bone2; smr.updateWhenOffscreen = false; }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                root.AddComponent<PedestrianAgent>();
                PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{root.name}.prefab");
                Object.DestroyImmediate(root);
                n++;
            }
            return $"Pedestrian prefabs: {n} in {PrefabDir}";
        }

        public static GameObject[] LoadPrefabs()
        {
            var list = new List<GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
                list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));
            return list.ToArray();
        }
    }
}
