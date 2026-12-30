using System.IO;
using GTA.Missions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>GTA/Setup/Taxi Luggage: three leather suitcases from Suitcase.fbx (Tools/Blender/build_suitcase.py), given to the taxi's clients.</summary>
    public static class LuggageSetup
    {
        const string Dir = ProjectSetup.Root + "/Art/Props/Luggage", PrefabDir = ProjectSetup.Root + "/Prefabs/Props";
        static readonly (string name, Color leather, Color strap)[] Looks =
        {
            ("Brown", new Color(.56f, .29f, .14f), new Color(.24f, .12f, .06f)),
            ("Tan", new Color(.80f, .54f, .30f), new Color(.42f, .23f, .12f)),
            ("Black", new Color(.13f, .12f, .12f), new Color(.34f, .18f, .09f)),
        };

        [MenuItem("GTA/Setup/Taxi Luggage")]
        public static string Build()
        {
            var fbx = Dir + "/Suitcase.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.bakeAxisConversion = true; mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.isReadable = false;
            mi.SaveAndReimport();
            var brass = Mat("Brass", new Color(.80f, .58f, .26f), WeatheredSetup.Surf.Glass, .80f, 1f);
            Directory.CreateDirectory(PrefabDir);
            foreach (var (name, leather, strap) in Looks)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                var r = go.GetComponentInChildren<MeshRenderer>(); var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i].name switch
                    {
                        "LUG_Leather" => Mat("Leather_" + name, leather, WeatheredSetup.Surf.Leather, .54f, 0f),
                        "LUG_Strap" => Mat("Strap_" + name, strap, WeatheredSetup.Surf.Leather, .46f, 0f),
                        "LUG_Brass" => brass,
                        _ => throw new System.Exception("Suitcase.fbx: unknown material " + mats[i].name),
                    };
                r.sharedMaterials = mats;
                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Suitcase_{name}.prefab"); Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            var job = Object.FindAnyObjectByType<TaxiJob>();
            if (job == null) return "Suitcases built; open City_Main to give them to the clients";
            Assign(job); EditorSceneManager.MarkSceneDirty(job.gameObject.scene); EditorSceneManager.SaveScene(job.gameObject.scene);
            return $"Suitcases built and assigned: {job.luggage.Length}";
        }

        public static void Assign(TaxiJob job)
        {
            job.luggage = System.Array.ConvertAll(Looks, l => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/Suitcase_{l.name}.prefab"));
            EditorUtility.SetDirty(job);
        }

        static Material Mat(string name, Color c, WeatheredSetup.Surf surf, float smooth, float metal)
        {
            var path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(WeatheredSetup.ShaderName)); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            WeatheredSetup.Set(m, surf);
            return m;
        }
    }
}
