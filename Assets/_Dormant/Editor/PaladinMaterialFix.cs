using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Fix Paladin Materials.
    /// The Mixamo materials were set up as transparent / alpha-clipped and only switched to opaque at run time (PaladinVisualFix, TeamActor).
    /// A built game only contains the shader variants that some material in the build uses, so the opaque variant was stripped and the
    /// bodies drew nothing (only their shadows) in the EXE. This saves the opaque setup in the material assets themselves.
    /// </summary>
    public static class PaladinMaterialFix
    {
        const string Fbx = "Assets/_Dormant/Characters/Paladin/Paladin.fbx";

        [MenuItem("Dormant/Fix Paladin Materials")]
        public static void Fix()
        {
            var mats = new HashSet<Material>();
            var importer = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (importer != null)
            {
                foreach (var kv in importer.GetExternalObjectMap())
                    if (kv.Value is Material em) mats.Add(em);
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Material>()) mats.Add(m);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Dormant/Characters/Paladin" }))
                mats.Add(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)));

            int fixedCount = 0;
            var log = new List<string>();
            foreach (var m in mats)
            {
                if (m == null || AssetDatabase.GetAssetPath(m).EndsWith(".fbx")) continue;      // embedded ones cannot be edited
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
                if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 2000;
                m.SetOverrideTag("RenderType", "Opaque");
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.15f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1.35f, 1.35f, 1.35f, 1f));
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.05f, 0.055f, 0.065f, 1f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(m);
                fixedCount++;
                log.Add($"{AssetDatabase.GetAssetPath(m)} ({m.shader.name})");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Dormant] Paladin materials made opaque in the assets: {fixedCount}. {string.Join("; ", log)}");
        }
    }
}
