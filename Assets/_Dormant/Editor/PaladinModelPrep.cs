using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Gets the Mixamo Paladin FBX ready, automatically when Unity loads (and from the swap menu):
    /// Humanoid rig, embedded textures extracted to files, and the untextured FBX material replaced by a proper
    /// URP Lit material that uses the diffuse and normal map. Safe to run repeatedly.
    /// </summary>
    [InitializeOnLoad]
    public static class PaladinModelPrep
    {
        const string Fbx = "Assets/_Dormant/Characters/Paladin/Paladin.fbx";
        const string Dir = "Assets/_Dormant/Characters/Paladin";
        const string TexDir = Dir + "/Textures";
        const string MatPath = Dir + "/Paladin_Lit.mat";

        static PaladinModelPrep()
        {
            EditorApplication.delayCall += AutoRun;
        }

        static void AutoRun()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!File.Exists(Path.GetFullPath(Fbx))) return;
            if (NeedsPrep()) Prepare();
        }

        static bool NeedsPrep()
        {
            var imp = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (imp == null) return false;
            if (imp.animationType != ModelImporterAnimationType.Human) return true;
            foreach (var kv in imp.GetExternalObjectMap())
                if (kv.Key.type == typeof(Material) && kv.Value != null) return false;
            return true;
        }

        public static void Prepare()
        {
            var imp = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (imp == null) return;

            if (imp.animationType != ModelImporterAnimationType.Human)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.SaveAndReimport();
            }

            if (!AssetDatabase.IsValidFolder(TexDir)) AssetDatabase.CreateFolder(Dir, "Textures");
            if (AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }).Length == 0)
            {
                imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
                imp.ExtractTextures(TexDir);
                AssetDatabase.Refresh();
            }

            var diffuse = FindTexture("diffuse");
            var normal = FindTexture("normal");
            if (normal != null)
            {
                string np = AssetDatabase.GetAssetPath(normal);
                var ti = (TextureImporter)AssetImporter.GetAtPath(np);
                if (ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                    normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
                }
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetFloat("_Surface", 0f);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0.2f);
            mat.SetFloat("_Smoothness", 0.38f);
            if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);

            imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Paladin_MAT"), mat);
            imp.SaveAndReimport();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Dormant] Paladin model prepared (Humanoid, diffuse={(diffuse != null ? diffuse.name : "none")}, normal={(normal != null ? normal.name : "none")}).");
        }

        static Texture2D FindTexture(string keyword)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D " + keyword, new[] { TexDir }))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
            return null;
        }
    }
}
