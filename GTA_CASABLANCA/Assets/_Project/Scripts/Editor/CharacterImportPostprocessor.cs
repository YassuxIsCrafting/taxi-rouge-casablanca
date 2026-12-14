using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>
    /// Import rules for every model under Art/Characters: Humanoid rig (avatar created from the model),
    /// URP materials from the FBX material descriptions, clean clip names ("Protagonist|Walk" → "Walk")
    /// and looping for locomotion clips. Re-applied automatically on each reimport.
    /// </summary>
    public sealed class CharacterImportPostprocessor : AssetPostprocessor
    {
        const string CharactersRoot = "Assets/_Project/Art/Characters/";
        static readonly string[] LoopingClips = { "Idle", "Walk", "Run", "Fall" };

        bool IsCharacter => assetPath.StartsWith(CharactersRoot) && assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!IsCharacter) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeGameObjects = false; // keep bones visible (attachments: weapons, phone...)

            // A stored mapping is reused as-is by Unity. When the rig gained bones (e.g. fingers) the stored mapping
            // lacks them: drop it once so Unity auto-maps the whole skeleton again.
            var human = mi.humanDescription.human;
            bool hasFingers = human != null && System.Array.Exists(human, h => h.humanName.Contains("Index"));
            if (human != null && human.Length > 0 && !hasFingers && ModelHasFingerBones(mi.assetPath))
            {
                mi.humanDescription = new HumanDescription();
                mi.autoGenerateAvatarMappingIfUnspecified = true;
            }
        }

        static bool ModelHasFingerBones(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) return true; // first import: nothing stored anyway
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("HandIndex1")) return true;
            return false;
        }

        void OnPreprocessAnimation()
        {
            if (!IsCharacter) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                var name = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = name;
                bool loop = System.Array.IndexOf(LoopingClips, name) >= 0;
                c.loopTime = loop;
                c.loopPose = loop;
                // In-place clips: bake root rotation/height into the pose, the CharacterController moves the body.
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }
    }
}
