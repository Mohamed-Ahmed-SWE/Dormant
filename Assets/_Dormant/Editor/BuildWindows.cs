using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Build Windows EXE. Writes Builds/Dormant/Dormant.exe with the title screen, the two story levels
    /// and both Team Battle maps. The game must keep running when its window is not in front (a LAN host that alt-tabs must not freeze the room).
    /// </summary>
    public static class BuildWindows
    {
        static readonly string[] Scenes =
        {
            "Assets/_Dormant/Scenes/Title.unity",
            "Assets/_Dormant/Scenes/DrownedChapel.unity",
            "Assets/_Dormant/Scenes/ForgottenShore.unity",
            "Assets/_Dormant/Scenes/WinterMountain.unity",
            "Assets/_Dormant/Scenes/DarkCity.unity",
            "Assets/_Dormant/Scenes/TeamArena.unity",
            "Assets/_Dormant/Scenes/TeamArena2.unity",
        };

        // looked up by name at run time (Shader.Find), so the player build must not strip them
        static readonly string[] RuntimeShaders =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Sprites/Default",
        };

        [MenuItem("Dormant/Build Windows EXE")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                Debug.LogWarning("[Dormant] The game was running, so it was stopped. Choose Dormant > Build Windows EXE again.");
                return;
            }
            EditorSceneManager_SaveAll();

            PlayerSettings.runInBackground = true;
            PlayerSettings.productName = "Dormant";
            KeepRuntimeShaders();
            KeepRuntimeVariants();

            string dir = "Builds/Dormant";
            Directory.CreateDirectory(dir);
            var options = new BuildPlayerOptions
            {
                scenes = Scenes.Where(File.Exists).ToArray(),
                locationPathName = dir + "/Dormant.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Dormant] Windows build {s.result}: {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:F0}s -> {s.outputPath}");
        }

        static void EditorSceneManager_SaveAll() => UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

        /// <summary>
        /// Keywords switched on from code (team colours, PaladinVisualFix...) are invisible to the build, so it strips that version of Lit and
        /// the character renders as a see-through ghost in the EXE only. A material in Resources that uses the same keywords keeps each version.
        /// </summary>
        public static void KeepRuntimeVariants()
        {
            const string dir = "Assets/_Dormant/Resources/ShaderKeep";
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            var bump = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dormant/Characters/Nael/Nael_Lit.mat")?.GetTexture("_BumpMap");
            Keep(dir + "/Lit_Emission.mat", null, false);
            Keep(dir + "/Lit_Emission_Normal.mat", bump, false);
            Keep(dir + "/Lit_Transparent.mat", null, true);
            AssetDatabase.SaveAssets();
        }

        static void Keep(string path, Texture bump, bool transparent)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
            }
            else
            {
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                m.SetColor("_EmissionColor", new Color(0.05f, 0.05f, 0.05f, 1f));
                m.EnableKeyword("_EMISSION");
            }
            if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(m);
        }

        static void KeepRuntimeShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gs == null) return;
            var so = new SerializedObject(gs);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;
            foreach (var name in RuntimeShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null) continue;
                bool present = false;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
