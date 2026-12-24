using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>
    /// Finishes the import of the protagonist FBX and of the Meshy pedestrians (rigged by Tools/Blender/rig_meshy_character.py):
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
        public static string Configure() => ConfigureModel(ModelPath, BuildMaterial(MaterialPath, Dir + "/Textures/Protagonist", "", 2048));

        /// <summary>Material remap, explicit Humanoid mapping and T-pose reference for a model with the project's 51-bone rig.</summary>
        public static string ConfigureModel(string modelPath, Material material)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                if (o is Material m && m != material)         // the embedded material may bear the same name
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), material);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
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
                    // legs apart in the A-pose: vertical in the reference, feet still flat
                    var thigh = byName[side + "UpLeg"]; var foot = byName[side + "Foot"];
                    Vector3 leg = foot.position - thigh.position; var flat = foot.rotation;
                    thigh.rotation = Quaternion.FromToRotation(leg, new Vector3(0f, leg.y, leg.z)) * thigh.rotation;
                    foot.rotation = flat;
                }

                var human = new List<HumanBone>();
                void Map(string humanName, string bone)
                {
                    if (!byName.ContainsKey(bone)) throw new System.Exception($"Bone {bone} missing in {modelPath}");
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

            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(modelPath);
            int mapped = ((ModelImporter)AssetImporter.GetAtPath(modelPath)).humanDescription.human.Length;
            return $"{model.name}: material {material.name}, avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman} mapped={mapped}";
        }

        /// <summary>URP Lit material from {prefix}_BaseColor{look}.png, _Normal and _MetallicSmoothness.</summary>
        public static Material BuildMaterial(string materialPath, string prefix, string look, int maxSize, bool doubleSided = false)
        {
            string color = $"{prefix}_BaseColor{look}.png", normalMap = prefix + "_Normal.png", mask = prefix + "_MetallicSmoothness.png";
            void Import(string file, bool normal, bool srgb)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(file);
                if (ti == null) throw new System.Exception("Missing texture " + file + " (run rig_meshy_character.py)");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = srgb; ti.maxTextureSize = maxSize; ti.mipmapEnabled = true; ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            Import(color, false, true);
            Import(normalMap, true, false);
            Import(mask, false, false);
            var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, materialPath); }
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(color));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap));
            m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Cull", doubleSided ? 0f : 2f); m.doubleSidedGI = doubleSided;     // robes and coats: the inside shows when walking
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }
    }
}
