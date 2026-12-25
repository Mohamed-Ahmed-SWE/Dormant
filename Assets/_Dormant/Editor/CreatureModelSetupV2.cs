using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// The current looks of the three Nightmare creatures (replaces the low-poly wolf / skeleton / slime prefabs made by CreatureModelSetup):
    /// Hound = the furred wolf (BlenderSource/Hound/build_hound.py), Acolyte = a drowned prisoner, Scavenger = a carapaced larva.
    /// Each prefab keeps the state names ModelCreatureAnimator plays: Idle Walk Run Attack Hit Death.
    /// </summary>
    public static class CreatureModelSetupV2
    {
        const string Root = "Assets/_Dormant/", Enemies = Root + "Resources/Enemies/", Mixamo = Root + "Animation/Mixamo/Paladin@";

        [MenuItem("Dormant/Setup Creature Models (furred wolf, drowned, larva)")]
        public static string Run()
        {
            var log = new StringBuilder();
            Hound(log); Acolyte(log); Scavenger(log);
            AssetDatabase.SaveAssets();
            Debug.Log("[CreatureModelsV2] " + log);
            return log.ToString();
        }

        static Material Mat(string path, System.Action<Material> set)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            set(m); EditorUtility.SetDirty(m); return m;
        }

        static AnimatorController Controller(string path, IEnumerable<(string state, AnimationClip clip)> states, StringBuilder log)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = c.layers[0].stateMachine;
            foreach (var s in sm.states) sm.RemoveState(s.state);
            foreach (var (state, clip) in states)
            {
                if (clip == null) log.AppendLine("MISSING clip for " + path + " " + state);
                var s = sm.AddState(state); s.motion = clip;
                if (state == "Idle") sm.defaultState = s;
            }
            EditorUtility.SetDirty(c); return c;
        }

        static AnimationClip Clip(string path, string contains = "") =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__") && c.name.EndsWith(contains));

        static void Save(GameObject model, RuntimeAnimatorController ctrl, float scale, string prefabPath)
        {
            var root = new GameObject("CreatureModel");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale *= scale;
            var a = model.GetComponentInChildren<Animator>(); if (a == null) a = model.AddComponent<Animator>();
            a.runtimeAnimatorController = ctrl; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size * 1.5f); }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ the wolf
        static void Hound(StringBuilder log)
        {
            string dir = Enemies + "Models/Hound/";
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "Hound_albedo.png"); var eye = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "Hound_eyes.png");
            var ti = (TextureImporter)AssetImporter.GetAtPath(dir + "Hound_albedo.png"); if (ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp) { ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport(); }
            var fur = Mat(dir + "Hound_Fur.mat", m => { m.SetTexture("_BaseMap", alb); m.SetFloat("_Smoothness", 0.22f); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; });
            var eyes = Mat(dir + "Hound_Eyes.mat", m => { m.SetTexture("_BaseMap", eye); m.SetFloat("_Smoothness", 0.9f); m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", eye); m.SetColor("_EmissionColor", new Color(2.2f, 1.5f, 0.8f)); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; });
            foreach (var (fbx, prefab, ctl, scale) in new[] { (dir + "Hound.fbx", Enemies + "Hound.prefab", Enemies + "Models/Hound.controller", 0.95f), (Root + "Cinematic/WolfHero.fbx", Root + "Cinematic/WolfHero.prefab", Root + "Cinematic/WolfHero.controller", 1f) })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                mi.animationType = ModelImporterAnimationType.Generic; mi.importAnimation = true; mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Wolf"), fur);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "WolfEyes"), eyes);
                var defs = mi.defaultClipAnimations;
                foreach (var c in defs) { c.name = c.name.Substring(c.name.LastIndexOf('|') + 1); c.loopTime = c.name == "Idle" || c.name == "Walk" || c.name == "Run"; }
                mi.clipAnimations = defs; mi.SaveAndReimport();
                var names = new[] { "Idle", "Walk", "Run", "Attack", "Hit", "Death", "Howl", "Leap" };
                var ctrl = Controller(ctl, names.Select(n => (n, Clip(fbx, n))), log);
                Save((GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)), ctrl, scale, prefab);
            }
        }

        // ------------------------------------------------------------------ the drowned acolyte
        static void Acolyte(StringBuilder log)
        {
            string src = Root + "Characters/PrisonerMaleA/PrisonerMaleA";
            var skin = Mat(Enemies + "Models/Acolyte_Drowned.mat", m =>
            {
                m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(src + ".mat"));
                m.SetColor("_BaseColor", new Color(0.40f, 0.56f, 0.58f)); m.SetFloat("_Smoothness", 0.95f);
            });
            var eyes = Mat(Enemies + "Models/Acolyte_Eyes.mat", m => { m.SetColor("_BaseColor", new Color(0.7f, 0.95f, 0.9f)); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.7f, 2.4f, 2.1f)); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; });
            var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(src + ".fbx"));
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterials = new[] { skin, eyes };
            string loco = "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--";
            var ctrl = Controller(Enemies + "Models/Acolyte.controller", new[]
            {
                ("Idle", Clip(Mixamo + "Standing Idle 03.fbx")), ("Walk", Clip(loco + "Walk_N.anim.fbx")), ("Run", Clip(loco + "Run_N.anim.fbx")),
                ("Attack", Clip(Mixamo + "Standing 2H Magic Attack 01.fbx")), ("Hit", Clip(Mixamo + "Standing React Small From Front.fbx")), ("Death", Clip(Mixamo + "Two Handed Sword Death.fbx")),
            }, log);
            Save(go, ctrl, 0.97f, Enemies + "Acolyte.prefab");
        }

        // ------------------------------------------------------------------ the carapace scavenger
        static void Scavenger(StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + "MountainKingLarva.prefab");
            var srcAnim = prefab.GetComponentInChildren<Animator>();
            var clips = srcAnim.runtimeAnimatorController.animationClips.Where(c => c != null).Distinct().ToList();
            log.AppendLine("larva clips: " + string.Join(", ", clips.Select(c => c.name)));
            AnimationClip Pick(params string[] keys) { foreach (var k in keys) { var c = clips.FirstOrDefault(x => x.name.EndsWith(k)); if (c != null) return c; } return null; }
            var go = (GameObject)Object.Instantiate(srcAnim.gameObject);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.sharedMaterials = r.sharedMaterials.Select(o => Mat(Enemies + "Models/Scavenger_" + o.name + ".mat", m =>
                {
                    m.shader = o.shader; m.CopyPropertiesFromMaterial(o);
                    if (!o.name.ToLowerInvariant().Contains("eye")) m.SetColor("_BaseColor", o.GetColor("_BaseColor") * new Color(0.50f, 0.36f, 0.24f));
                })).ToArray();
            var ctrl = Controller(Enemies + "Models/Scavenger.controller", new[]
            {
                ("Idle", Pick("Idle")), ("Walk", Pick("Walk", "Stalk", "Run")), ("Run", Pick("Run")), ("Attack", Pick("ClawR", "Bite")), ("Hit", Pick("HitL", "Stagger")), ("Death", Pick("DeathSide", "Death")),
                ("ClawL", Pick("ClawL")), ("Bite", Pick("Bite")), ("TailSweepL", Pick("TailSweepL")), ("TailSweepR", Pick("TailSweepR")), ("LeapWindup", Pick("LeapWindup")), ("LeapAir", Pick("LeapAir")), ("LeapLand", Pick("LeapLand")),
            }, log);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            Save(go, ctrl, 0.9f, Enemies + "Scavenger.prefab");
        }
    }
}
