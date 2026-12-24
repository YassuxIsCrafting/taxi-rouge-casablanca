using System.Collections.Generic;
using System.IO;
using GTA.Core;
using GTA.NPC;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>GTA/NPC/Build Pedestrian Prefabs: one prefab per Art/Characters/Pedestrians/Ped_*.fbx
    /// (agent, capsule, Animator), and one per look (Textures/Ped_M*_BaseColor*.png) for the Meshy characters.</summary>
    public static class NpcSetup
    {
        public const string ModelDir = ProjectSetup.Root + "/Art/Characters/Pedestrians";
        public const string PrefabDir = ProjectSetup.Root + "/Prefabs/Characters/Pedestrians";

        static readonly HashSet<string> Women = new() { "Ped_6", "Ped_7", "Ped_8", "Ped_9", "Ped_10", "Ped_M2", "Ped_M3" };     // see build_pedestrians.js, ASSET_SOURCES.md

        [MenuItem("GTA/NPC/Build Pedestrian Prefabs")]
        public static string BuildPrefabs()
        {
            ProjectSetup.EnsureFolder(PrefabDir);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerSetup.ControllerPath);
            int layer = LayerMask.NameToLayer(GameLayers.NPC), n = 0;
            foreach (var path in Directory.GetFiles(ModelDir, "Ped_*.fbx"))
            {
                var p = path.Replace('\\', '/');
                string id = Path.GetFileNameWithoutExtension(p);
                var looks = new List<(string name, Material mat)> { (id, null) };
                if (id.StartsWith("Ped_M"))
                {
                    looks.Clear();
                    foreach (var t in Directory.GetFiles(ModelDir + "/Textures", id + "_BaseColor*.png"))
                    {
                        string look = Path.GetFileNameWithoutExtension(t).Substring((id + "_BaseColor").Length);
                        looks.Add((id + look, ProtagonistAssetSetup.BuildMaterial($"{ModelDir}/{id}{look}.mat", $"{ModelDir}/Textures/{id}", look, 1024, true)));
                    }
                    ProtagonistAssetSetup.ConfigureModel(p, looks[0].mat);
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Avatar avatar = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p)) if (o is Avatar a) avatar = a;
                foreach (var (name, mat) in looks)
                {
                var root = new GameObject(name) { tag = GameTags.NPC, layer = layer };
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 75f;
                rb.interpolation = RigidbodyInterpolation.Interpolate; rb.constraints = RigidbodyConstraints.FreezeRotation;
                var col = root.AddComponent<CapsuleCollider>(); col.height = 1.8f; col.radius = 0.3f; col.center = new Vector3(0f, 0.9f, 0f);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                visual.name = "Model"; visual.transform.SetParent(root.transform, false);
                if (Women.Contains(id)) visual.transform.localScale *= 0.93f;
                var anim = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
                anim.avatar = avatar; anim.runtimeAnimatorController = controller; anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullCompletely;
                foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) 
                {
                    smr.quality = mat != null ? SkinQuality.Bone4 : SkinQuality.Bone2; smr.updateWhenOffscreen = false;
                    if (mat != null) smr.sharedMaterial = mat;
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                root.AddComponent<PedestrianAgent>();
                PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{root.name}.prefab");
                Object.DestroyImmediate(root);
                n++;
                }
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
