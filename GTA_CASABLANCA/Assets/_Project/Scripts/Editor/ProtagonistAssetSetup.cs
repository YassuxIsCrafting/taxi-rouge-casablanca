using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>
    /// Finishes the import of the protagonist FBX (rigged by Tools/Blender/rig_meshy_protagonist.py):
    ///  - URP Lit material from the exported textures (base colour, normal, metallic + smoothness) remapped onto the FBX;
    ///  - an explicit Humanoid mapping of all 51 bones (Unity's auto-mapper misses the fingers when the arms hang);
    ///  - the avatar's reference pose set to a T-pose (arms rotated up about the shoulders, as "Enforce T-Pose" does),
    ///    so Unity's arm muscles are measured from the usual reference even though the model rests arms-down.
    /// Idempotent; run by PlayerSetup.BuildAll and from GTA/Player/Configure Protagonist Import.
    /// </summary>
    public static class ProtagonistAssetSetup
    {
        public const string Dir = ProjectSetup.Root + "/Art/Characters/Protagonist";
        public const string ModelPath = Dir + "/Protagonist.fbx";
        public const string MaterialPath = Dir + "/Protagonist.mat";

        static readonly Dictionary<string, string> Body = new()
        {
            ["Hips"] = "Hips", ["Spine"] = "Spine", ["Chest"] = "Chest", ["Neck"] = "Neck", ["Head"] = "Head",
        };
        static readonly (string human, string bone)[] PerSide =
        {
            ("Shoulder", "Shoulder"), ("UpperArm", "Arm"), ("LowerArm", "ForeArm"), ("Hand", "Hand"),
            ("UpperLeg", "UpLeg"), ("LowerLeg", "Leg"), ("Foot", "Foot"), ("Toes", "ToeBase"),
        };
        static readonly (string human, string bone)[] Fingers =
            { ("Thumb", "Thumb"), ("Index", "Index"), ("Middle", "Middle"), ("Ring", "Ring"), ("Little", "Pinky") };
        static readonly string[] Phalanx = { "Proximal", "Intermediate", "Distal" };

        [MenuItem("GTA/Player/Configure Protagonist Import")]
        public static string Configure()
        {
            string mat = BuildMaterial();
            var mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
                if (o is Material m && m.name != material.name)
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), material);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var inst = Object.Instantiate(model);
            inst.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var byName = new Dictionary<string, Transform>();
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;

                // T-pose reference: swing each upper arm (with its children) up so the forearm points straight out.
                foreach (var side in new[] { "Left", "Right" })
                {
                    var arm = byName[side + "Arm"]; var fore = byName[side + "ForeArm"]; var hand = byName[side + "Hand"];
                    Vector3 dir = hand.position - arm.position;
                    var target = new Vector3(Mathf.Sign(dir.x), 0f, 0f);
                    arm.rotation = Quaternion.FromToRotation(dir, target) * arm.rotation;
                }

                var human = new List<HumanBone>();
                void Map(string humanName, string bone)
                {
                    if (!byName.ContainsKey(bone)) throw new System.Exception($"Bone {bone} missing in {ModelPath}");
                    human.Add(new HumanBone { humanName = humanName, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
                }
                foreach (var kv in Body) Map(kv.Key, kv.Value);
                foreach (var side in new[] { "Left", "Right" })
                {
                    foreach (var (h, b) in PerSide) Map($"{side}{h}", side + b);
                    foreach (var (h, b) in Fingers)
                        for (int i = 0; i < 3; i++) Map($"{side} {h} {Phalanx[i]}", $"{side}Hand{b}{i + 1}");
                }
                var skeleton = new List<SkeletonBone>();
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    skeleton.Add(new SkeletonBone
                    {
                        name = t == inst.transform ? model.name : t.name,
                        position = t.localPosition, rotation = t.localRotation, scale = t.localScale,
                    });

                var hd = mi.humanDescription;
                if (hd.upperArmTwist == 0f) { hd.upperArmTwist = hd.lowerArmTwist = hd.upperLegTwist = hd.lowerLegTwist = 0.5f; hd.armStretch = hd.legStretch = 0.05f; }
                hd.human = human.ToArray();
                hd.skeleton = skeleton.ToArray();
                hd.hasTranslationDoF = false;
                mi.humanDescription = hd;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            finally { Object.DestroyImmediate(inst); }
            mi.SaveAndReimport();

            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath);
            int mapped = ((ModelImporter)AssetImporter.GetAtPath(ModelPath)).humanDescription.human.Length;
            return $"{mat}; avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman} mapped={mapped}";
        }

        static string BuildMaterial()
        {
            string tex = Dir + "/Textures/";
            void Import(string file, bool normal, bool srgb)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(tex + file);
                if (ti == null) throw new System.Exception("Missing texture " + tex + file + " (run rig_meshy_protagonist.py)");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = srgb; ti.maxTextureSize = 2048; ti.mipmapEnabled = true; ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            Import("Protagonist_BaseColor.png", false, true);
            Import("Protagonist_Normal.png", true, false);
            Import("Protagonist_MetallicSmoothness.png", false, false);
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, MaterialPath); }
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "Protagonist_BaseColor.png"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "Protagonist_Normal.png"));
            m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "Protagonist_MetallicSmoothness.png"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return "Material " + MaterialPath;
        }
    }
}
