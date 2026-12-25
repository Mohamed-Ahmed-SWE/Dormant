using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Setup Roll Animation.
    /// 1. Put a roll FBX from Mixamo ("In Place", "Without Skin", FBX for Unity) in Assets/_Dormant/Animations/.
    /// 2. Run this menu. It:
    ///    - imports the FBX as a Humanoid clip (no loop, root locked in place)
    ///    - copies the Starter Assets animator to Assets/_Dormant/Animations/PlayerAnimator.controller (once)
    ///    - adds a "Roll" trigger, a "RollSpeed" float and a Roll state (Any State -> Roll -> locomotion)
    ///    - assigns that controller to the Player prefab
    /// PlayerCombat detects the "Roll" trigger and plays the clip, stretched to its rollDuration.
    /// </summary>
    public static class RollAnimationSetup
    {
        const string AnimDir = "Assets/_Dormant/Animations";
        const string SourceController = "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
        const string PlayerController = AnimDir + "/PlayerAnimator.controller";
        const string PlayerPrefab = "Assets/_Dormant/Prefabs/Player.prefab";
        const string LocomotionState = "Idle Walk Run Blend";

        [MenuItem("Dormant/Setup Roll Animation")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(AnimDir)) AssetDatabase.CreateFolder("Assets/_Dormant", "Animations");

            string fbx = AssetDatabase.FindAssets("t:Model", new[] { AnimDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => Path.GetFileName(p).ToLowerInvariant().Contains("roll"))
                .FirstOrDefault();
            if (fbx == null)
            {
                EditorUtility.DisplayDialog("Roll animation", $"No .fbx found in {AnimDir}.\nDownload a roll from Mixamo and put it there first.", "OK");
                return;
            }

            var clip = ImportClip(fbx);
            if (clip == null) { Debug.LogError("[Dormant] Could not find an animation clip in " + fbx); return; }

            var controller = GetPlayerController();
            AddRollState(controller, clip);
            AssignToPrefab(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Dormant] Roll animation set up from {Path.GetFileName(fbx)} (clip '{clip.name}', {clip.length:F2}s).");
        }

        static AnimationClip ImportClip(string fbxPath)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.SaveAndReimport();

            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = "Roll";
                c.loopTime = false;
                c.lockRootRotation = true;            // bake rotation into pose
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;             // bake height into pose (no floating)
                c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true;           // stays in place: PlayerCombat moves the character
                c.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        static AnimatorController GetPlayerController()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerController) == null)
                AssetDatabase.CopyAsset(SourceController, PlayerController);
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerController);
        }

        static void AddRollState(AnimatorController controller, AnimationClip clip)
        {
            if (controller.parameters.All(p => p.name != "Roll"))
                controller.AddParameter("Roll", AnimatorControllerParameterType.Trigger);
            if (controller.parameters.All(p => p.name != "RollSpeed"))
                controller.AddParameter(new AnimatorControllerParameter { name = "RollSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            var sm = controller.layers[0].stateMachine;
            var roll = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Roll");
            if (roll == null) roll = sm.AddState("Roll", new Vector3(500f, 300f, 0f));
            roll.motion = clip;
            roll.speedParameter = "RollSpeed";
            roll.speedParameterActive = true;

            // Any State -> Roll on the trigger
            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == roll).ToArray())
                sm.RemoveAnyStateTransition(t);
            var enter = sm.AddAnyStateTransition(roll);
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Roll");
            enter.hasExitTime = false;
            enter.duration = 0.05f;
            enter.canTransitionToSelf = false;

            // Roll -> locomotion near the end
            var loco = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == LocomotionState) ?? sm.defaultState;
            foreach (var t in roll.transitions.ToArray()) roll.RemoveTransition(t);
            var exit = roll.AddTransition(loco);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.15f;

            EditorUtility.SetDirty(controller);
        }

        static void AssignToPrefab(AnimatorController controller)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            var body = root.GetComponentInChildren<StarterAssets.ThirdPersonController>(true);
            var anim = body.GetComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
