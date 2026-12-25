using System.Collections.Generic;
using System.IO;
using Dormant.Combat;
using Dormant.Enemies;
using Dormant.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Dormant > Larva > Build Prefab: clip import (loop flags + events from MountainKingLarva_Events.json), the
    /// Animator Controller (one state per clip, driven by CrossFade from MountainKingLarvaBrain), the LarvaAttack assets
    /// and Resources/Enemies/MountainKingLarva.prefab. Only the larva's own files are written.
    /// </summary>
    public static class LarvaPrefabBuilder
    {
        const string Dir = LarvaSetup.Dir;
        const string EventsJson = Dir + "/MountainKingLarva_Events.json";
        const string ControllerPath = Dir + "/MountainKingLarva.controller";
        const string AttackDir = "Assets/_Dormant/Resources/Enemies/LarvaAttacks";
        public const string PrefabPath = "Assets/_Dormant/Resources/Enemies/MountainKingLarva.prefab";

        [System.Serializable] class Ev { public int frame; public string name; public string arg; }
        [System.Serializable] class Clip { public string name; public int frames; public bool loop; public float nominalSpeed; public Ev[] events; }
        [System.Serializable] class Manifest { public int fps; public Clip[] clips; }

        [MenuItem("Dormant/Larva/Build Prefab (clips, controller, attacks)")]
        public static void Build()
        {
            LarvaSetup.ConfigureImport();
            ConfigureClips();
            var ctrl = BuildController();
            BuildAttacks();
            BuildPrefab(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[Larva] prefab built: " + PrefabPath);
        }

        /// <summary>Play mode: drops a larva 12 m in front of the player (or 1 / 3 at once) for hands-on testing.</summary>
        [MenuItem("Dormant/Larva/Spawn 1 Larva (Play mode)")] static void Spawn1() => Spawn(1);
        [MenuItem("Dormant/Larva/Spawn 3 Larvae (Play mode)")] static void Spawn3() => Spawn(3);
        [MenuItem("Dormant/Larva/Spawn 1 Larva (Play mode)", true)] [MenuItem("Dormant/Larva/Spawn 3 Larvae (Play mode)", true)]
        static bool SpawnValid() => EditorApplication.isPlaying;

        static void Spawn(int count)
        {
            GameObject player = null;
            foreach (var g in GameObject.FindGameObjectsWithTag("Player")) if (g.GetComponent<Health>() != null) player = g;
            var prefab = Resources.Load<GameObject>("Enemies/MountainKingLarva");
            if (player == null || prefab == null) { Debug.LogWarning("[Larva] no player or prefab"); return; }
            Vector3 fwd = player.transform.forward; fwd.y = 0f; fwd.Normalize();
            for (int i = 0; i < count; i++)
            {
                Vector3 at = player.transform.position + Quaternion.Euler(0f, (i - (count - 1) * 0.5f) * 35f, 0f) * fwd * 12f;
                if (!Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var go = Object.Instantiate(prefab, hit.point + Vector3.up * 0.05f, Quaternion.LookRotation(player.transform.position - hit.point, Vector3.up));
                go.name = "MountainKingLarva_" + i;
            }
        }

        static void ConfigureClips()
        {
            var man = JsonUtility.FromJson<Manifest>(File.ReadAllText(EventsJson));
            var byName = new Dictionary<string, Clip>(); foreach (var c in man.clips) byName[c.name] = c;
            var mi = (ModelImporter)AssetImporter.GetAtPath(LarvaSetup.Fbx);
            mi.importAnimation = true; mi.animationType = ModelImporterAnimationType.Generic;
            mi.SaveAndReimport();
            var takes = mi.defaultClipAnimations; var outClips = new List<ModelImporterClipAnimation>();
            foreach (var t in takes)
            {
                string take = t.takeName; string action = take.Contains("|") ? take.Substring(take.LastIndexOf('|') + 1) : take;
                if (!byName.TryGetValue(action, out var c)) continue;
                t.name = action.Replace("Larva_", "");
                t.loopTime = c.loop; t.loopPose = false; t.lockRootRotation = true; t.lockRootHeightY = false;
                var evs = new List<AnimationEvent>();
                foreach (var e in c.events)
                    evs.Add(new AnimationEvent { functionName = e.name, stringParameter = e.arg, time = Mathf.Clamp01(e.frame / (float)Mathf.Max(1, c.frames)) });
                t.events = evs.ToArray();
                outClips.Add(t);
            }
            mi.clipAnimations = outClips.ToArray();
            mi.SaveAndReimport();
        }

        static AnimatorController BuildController()
        {
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(LarvaSetup.Fbx))
            {
                if (!(o is AnimationClip clip) || clip.name.StartsWith("__preview")) continue;
                var st = sm.AddState(clip.name); st.motion = clip; st.writeDefaultValues = false;
                if (clip.name == "Idle") idle = st;
            }
            if (idle != null) sm.defaultState = idle;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static void BuildAttacks()
        {
            Directory.CreateDirectory(AttackDir);
            Attack("ClawR", a => { a.state = "ClawR"; a.hitboxes = new[] { "ClawR" }; a.maxRange = 2.3f; a.maxAngle = 40f; a.weight = 40f; a.cooldown = 1.0f;
                a.totalFrames = 31; a.commitFrame = 9; a.activeStart = 11; a.activeEnd = 16; a.moveDistance = 0.5f; a.moveStart = 10; a.moveEnd = 15;
                a.damage = 1; a.knockback = 0.5f; a.hitStopMs = 60f; a.cameraShake = 0.04f; });
            Attack("ClawL", a => { a.state = "ClawL"; a.hitboxes = new[] { "ClawL" }; a.maxRange = 2.3f; a.maxAngle = 40f; a.weight = 40f; a.cooldown = 1.0f;
                a.totalFrames = 31; a.commitFrame = 9; a.activeStart = 11; a.activeEnd = 16; a.moveDistance = 0.5f; a.moveStart = 10; a.moveEnd = 15;
                a.damage = 1; a.knockback = 0.5f; a.hitStopMs = 60f; a.cameraShake = 0.04f; });
            Attack("Bite", a => { a.state = "Bite"; a.hitboxes = new[] { "Jaw" }; a.maxRange = 2.0f; a.maxAngle = 30f; a.weight = 25f; a.cooldown = 3f;
                a.totalFrames = 43; a.commitFrame = 17; a.activeStart = 19; a.activeEnd = 23; a.moveDistance = 0.6f; a.moveStart = 19; a.moveEnd = 22;
                a.damage = 2; a.knockback = 0.9f; a.hitStopMs = 90f; a.cameraShake = 0.08f; a.mouthVulnerableInTelegraph = true; });
            Attack("TailSweepL", a => { a.state = "TailSweepL"; a.zone = LarvaAttack.Zone.Rear; a.hitboxes = new[] { "Tail" }; a.maxRange = 2.8f; a.maxAngle = 70f;
                a.weight = 60f; a.cooldown = 2.5f; a.totalFrames = 36; a.commitFrame = 11; a.activeStart = 12; a.activeEnd = 18; a.trackSpeed = 0f; a.lockedTurn = 0f;
                a.damage = 1; a.knockback = 1.2f; a.hitStopMs = 70f; a.cameraShake = 0.05f; });
            Attack("TailSweepR", a => { a.state = "TailSweepR"; a.zone = LarvaAttack.Zone.Rear; a.hitboxes = new[] { "Tail" }; a.maxRange = 2.8f; a.maxAngle = 70f;
                a.weight = 60f; a.cooldown = 2.5f; a.totalFrames = 36; a.commitFrame = 11; a.activeStart = 12; a.activeEnd = 18; a.trackSpeed = 0f; a.lockedTurn = 0f;
                a.damage = 1; a.knockback = 1.2f; a.hitStopMs = 70f; a.cameraShake = 0.05f; });
            Attack("Leap", a => { a.state = "LeapWindup"; a.kind = LarvaAttack.Kind.Leap; a.hitboxes = new[] { "Leap" }; a.minRange = 4f; a.maxRange = 7f; a.maxAngle = 30f;
                a.weight = 35f; a.cooldown = 6f; a.totalFrames = 21; a.commitFrame = 19; a.activeStart = 0; a.activeEnd = 0; a.trackSpeed = 240f;
                a.airTime = 0.45f; a.arcHeight = 1.1f; a.missRecovery = 1.2f; a.damage = 2; a.knockback = 1.2f; a.hitStopMs = 100f; a.cameraShake = 0.1f; });
        }

        static void Attack(string name, System.Action<LarvaAttack> set)
        {
            string p = AttackDir + "/" + name + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<LarvaAttack>(p);
            if (a == null) { a = ScriptableObject.CreateInstance<LarvaAttack>(); AssetDatabase.CreateAsset(a, p); }
            set(a); EditorUtility.SetDirty(a);
        }

        static void BuildPrefab(AnimatorController ctrl)
        {
            var root = new GameObject("MountainKingLarva");
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.85f, 0.15f); cc.radius = 0.6f; cc.height = 1.7f; cc.stepOffset = 0.35f; cc.slopeLimit = 45f; cc.skinWidth = 0.06f;
            root.AddComponent<Health>();
            var reward = root.AddComponent<SoulShardReward>();
            var brain = root.AddComponent<EnemyBrain>();
            var so = new SerializedObject(brain);
            so.FindProperty("useTypeDefaults").boolValue = false;
            so.FindProperty("maxHealth").intValue = 60;
            so.FindProperty("damage").intValue = 1;
            so.FindProperty("detectionRadius").floatValue = 18f;
            so.FindProperty("destroyDelay").floatValue = 8f;
            so.FindProperty("staggerResist").floatValue = 0.35f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sr = new SerializedObject(reward); var shards = sr.FindProperty("shards"); if (shards != null) { shards.intValue = 12; sr.ApplyModifiedPropertiesWithoutUndo(); }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LarvaSetup.Fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Model"; model.transform.SetParent(root.transform, false);
            var mat = LarvaSetup.PlaceholderMaterial();
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.updateWhenOffscreen = false; smr.skinnedMotionVectors = true; }
            LarvaSetup.SetupLods(model);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            model.AddComponent<LarvaAnimEvents>();
            root.AddComponent<MountainKingLarvaBrain>();

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }
    }
}
