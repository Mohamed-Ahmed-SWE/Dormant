using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Humanoid-imports the four new rigged characters, builds textured prefabs in Resources/Story/Actors and registers them in StoryAssets.</summary>
    public static class StoryCharacterSetup
    {
        static readonly string[] Names = { "NaelNew", "PrisonerMaleA", "PrisonerMaleB", "PrisonerFemale" };

        public static void Check3()
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include))
            {
                
                if (++n > 14) break;
                var m = r.sharedMaterial;
                Debug.LogError($"R3 {r.name} ({r.GetType().Name}) path={r.transform.root.name} mats={r.sharedMaterials.Length} m={(m != null ? m.name + " sh=" + m.shader.name + " ok=" + m.shader.isSupported : "NULL")}");
            }
            Debug.LogError("R3 count " + n);
        }

        public static void Check2()
        {
            foreach (var n in Names)
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Dormant/Resources/Story/Actors/{n}.prefab");
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    Debug.LogError($"MAT {n}: {r.GetType().Name} mats={r.sharedMaterials.Length} first={(r.sharedMaterial != null ? r.sharedMaterial.name + " shader=" + r.sharedMaterial.shader.name + " supported=" + r.sharedMaterial.shader.isSupported : "NULL")}");
            }
        }

        public static void Check()
        {
            foreach (var n in Names)
            {
                string f = $"Assets/_Dormant/Characters/{n}/{n}.fbx";
                var imp = AssetImporter.GetAtPath(f) as ModelImporter;
                var av = AssetDatabase.LoadAllAssetsAtPath(f).OfType<Avatar>().FirstOrDefault();
                Debug.LogError($"FBX {n}: type={imp.animationType} setup={imp.avatarSetup} avatar={(av != null)} human={(av != null && av.isHuman)} valid={(av != null && av.isValid)}");
            }
            foreach (var n in Names)
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Dormant/Resources/Story/Actors/{n}.prefab");
                var a = g != null ? g.GetComponent<Animator>() : null;
                Debug.LogError($"CHECK {n}: prefab={(g != null)} animator={(a != null)} avatarHuman={(a != null && a.avatar != null && a.avatar.isHuman)}");
            }
        }

        [MenuItem("Dormant/Setup Story Characters")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            System.IO.Directory.CreateDirectory("Assets/_Dormant/Resources/Story/Actors");
            var prefabs = new System.Collections.Generic.Dictionary<string, GameObject>();
            foreach (var n in Names)
            {
                string dir = $"Assets/_Dormant/Characters/{n}";
                var nt = AssetImporter.GetAtPath($"{dir}/{n}_normal.png") as TextureImporter;
                if (nt != null && nt.textureType != TextureImporterType.NormalMap) { nt.textureType = TextureImporterType.NormalMap; nt.SaveAndReimport(); }
                var imp = AssetImporter.GetAtPath($"{dir}/{n}.fbx") as ModelImporter;
                imp.animationType = ModelImporterAnimationType.Generic; imp.SaveAndReimport();   // drop the stale human description of an earlier rig
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false; imp.globalScale = n == "PrisonerFemale" ? 1.5f : n == "NaelNew" ? 1.62f : 1.58f;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.SaveAndReimport();

                string mp = $"{dir}/{n}.mat";
                AssetDatabase.DeleteAsset(mp);
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{n}_albedo.png"));
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{n}_normal.png")); mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_Smoothness", 0.2f); mat.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(mat, mp);

                // bind our textured material to every material slot of the FBX itself (a prefab override on a slot-less mesh is ignored = pink)
                foreach (var m0 in AssetDatabase.LoadAllAssetsAtPath($"{dir}/{n}.fbx").OfType<Material>().ToArray())
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m0.name), mat);
                imp.SaveAndReimport();
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{n}.fbx");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true; }
                var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
                Debug.Log($"[StoryChars] {n}: human={(anim.avatar != null && anim.avatar.isHuman)} valid={(anim.avatar != null && anim.avatar.isValid)} height ok");
                string pp = $"Assets/_Dormant/Resources/Story/Actors/{n}.prefab";
                prefabs[n] = PrefabUtility.SaveAsPrefabAsset(inst, pp);
                Object.DestroyImmediate(inst);
            }
            var sa = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Dormant/Resources/Story/StoryAssets.asset");
            var so = new SerializedObject(sa);
            so.FindProperty("heroModel").objectReferenceValue = prefabs["NaelNew"];
            var arr = so.FindProperty("prisoners");
            var list = new[] { "PrisonerMaleA", "PrisonerMaleB", "PrisonerFemale" };
            arr.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[list[i]];
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryChars] done");
        }
    }
}
