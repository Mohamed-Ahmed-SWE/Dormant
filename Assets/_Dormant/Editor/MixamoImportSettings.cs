using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Any FBX dropped into Assets/_Dormant/Animation/Mixamo is imported as a Humanoid animation that reuses the Paladin's avatar,
    /// with one clip per file (named after the part after "@"), root motion baked in place, and looping on for walk / run / idle / dance clips.
    /// Menu: Dormant > Reimport Mixamo Animations (after changing this file).
    /// </summary>
    public class MixamoImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/_Dormant/Animation/Mixamo/";
        const string AvatarSource = "Assets/_Dormant/Characters/Paladin/Paladin.fbx";

        static readonly string[] LoopWords = { "idle", "jog", "run", "walk", "strafing", "dancing", "block" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(AvatarSource).OfType<Avatar>().FirstOrDefault();
            if (avatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
            }
            else importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;     // Paladin not imported yet: fall back
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            int at = file.IndexOf('@');
            string clipName = at >= 0 ? file.Substring(at + 1) : file;
            string lower = clipName.ToLowerInvariant();
            bool loop = LoopWords.Any(w => lower.Contains(w));

            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = clipName;
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootRotation = true;           // play in place: gameplay code moves the body
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        [MenuItem("Dormant/Reimport Mixamo Animations")]
        static void Reimport()
        {
            AssetDatabase.ImportAsset(Folder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (clip == null) { Debug.Log($"[Dormant] Mixamo: NO CLIP in {path}"); continue; }
                count++;
                Debug.Log($"[Dormant] Mixamo: {clip.name} {clip.length:0.00}s loop={clip.isLooping} human={clip.humanMotion} avatar={(importer != null ? importer.sourceAvatar != null : false)}");
            }
            Debug.Log($"[Dormant] Mixamo animations reimported: {count} clips.");
        }
    }
}
