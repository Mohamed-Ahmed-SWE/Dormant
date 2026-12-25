using System.Collections.Generic;
using System.Linq;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Swap Player To Paladin.
    /// Builds Assets/_Dormant/Prefabs/PlayerPaladin.prefab from Player.prefab, but with the Mixamo Paladin as the body
    /// (Humanoid avatar, same Starter Assets animator, same components and camera rig), then swaps it into the open scene.
    /// Player.prefab and the robot are left untouched, so this can always be undone by re-opening the old prefab.
    /// </summary>
    public static class PaladinPlayerSwap
    {
        const string CharFbx = "Assets/_Dormant/Characters/Paladin/Paladin.fbx";
        const string SourcePrefab = "Assets/_Dormant/Prefabs/Player.prefab";
        const string OutPrefab = "Assets/_Dormant/Prefabs/PlayerPaladin.prefab";
        const string ChapelScene = "Assets/_Dormant/Scenes/DrownedChapel.unity";

        [MenuItem("Dormant/Swap Player To Paladin")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                EditorUtility.DisplayDialog("Paladin", "The game was running, so I stopped it.\nNow choose Dormant > Swap Player To Paladin again.", "OK");
                return;
            }

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CharFbx);
            if (fbx == null)
            {
                EditorUtility.DisplayDialog("Paladin", "Missing " + CharFbx, "OK");
                return;
            }

            // one click: open the Drowned Chapel first if another scene is open
            if (SceneManager.GetActiveScene().path != ChapelScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ChapelScene);
            }

            PaladinModelPrep.Prepare();
            var prefab = BuildPrefab();
            if (prefab == null) return;
            SwapInOpenScene(prefab);
        }

        static void EnsureHumanoid()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(CharFbx);
            if (imp.animationType == ModelImporterAnimationType.Human && !imp.importAnimation) return;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.SaveAndReimport();
        }

        static GameObject BuildPrefab()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CharFbx);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefab);
            if (src == null) { Debug.LogError("[Dormant] Missing " + SourcePrefab); return null; }

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var wrapper = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                PrefabUtility.UnpackPrefabInstance(wrapper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                var tpc = wrapper.GetComponentInChildren<ThirdPersonController>(true);
                if (tpc == null) { Debug.LogError("[Dormant] No ThirdPersonController in " + SourcePrefab); return null; }
                var oldBody = tpc.gameObject;
                var oldAnim = oldBody.GetComponent<Animator>();
                var oldCamRoot = FindDeep(oldBody.transform, "PlayerCameraRoot");

                var pal = (GameObject)PrefabUtility.InstantiatePrefab(fbx, scene);
                pal.name = "Paladin";
                pal.transform.SetParent(wrapper.transform, false);
                pal.transform.SetPositionAndRotation(oldBody.transform.position, oldBody.transform.rotation);
                pal.tag = oldBody.tag;
                SetLayerRecursively(pal, oldBody.layer);

                // NOTE: the renderer names inside this FBX are shifted ('..._Sword' is really the BODY), so nothing is
                // hidden here. PaladinVisualFix finds the baked sword by its shape and hides it at runtime.

                // ---- animator: same controller as the robot, the Paladin's own Humanoid avatar
                var anim = pal.GetComponent<Animator>();
                if (anim == null) anim = pal.AddComponent<Animator>();
                if (oldAnim != null)
                {
                    anim.runtimeAnimatorController = oldAnim.runtimeAnimatorController;
                    anim.applyRootMotion = oldAnim.applyRootMotion;
                    anim.updateMode = oldAnim.updateMode;
                    anim.cullingMode = oldAnim.cullingMode;
                }
                if (anim.avatar == null || !anim.avatar.isHuman)
                    Debug.LogWarning("[Dormant] The Paladin avatar is not Humanoid - check the FBX Rig tab (Animation Type = Humanoid).");

                // ---- camera target
                var newCamRoot = new GameObject("PlayerCameraRoot").transform;
                newCamRoot.SetParent(pal.transform, false);
                if (oldCamRoot != null) { newCamRoot.localPosition = oldCamRoot.localPosition; newCamRoot.localRotation = oldCamRoot.localRotation; }
                else newCamRoot.localPosition = new Vector3(0f, 1.375f, 0f);

                // ---- copy every component of the old body (CharacterController first, other components may require it)
                var map = new Dictionary<Object, Object>();
                map[oldBody] = pal;
                map[oldBody.transform] = pal.transform;
                if (oldCamRoot != null) { map[oldCamRoot] = newCamRoot; map[oldCamRoot.gameObject] = newCamRoot.gameObject; }
                if (oldAnim != null) map[oldAnim] = anim;

                var comps = oldBody.GetComponents<Component>()
                    .Where(c => c != null && !(c is Transform) && !(c is Animator))
                    .OrderBy(c => c is CharacterController ? 0 : 1)
                    .ToList();
                foreach (var c in comps)
                {
                    var t = c.GetType();
                    var existing = pal.GetComponent(t);
                    ComponentUtility.CopyComponent(c);
                    if (existing != null) { ComponentUtility.PasteComponentValues(existing); map[c] = existing; }
                    else if (ComponentUtility.PasteComponentAsNew(pal)) map[c] = pal.GetComponent(t);
                    else Debug.LogWarning("[Dormant] Could not copy component " + t.Name);
                }

                // ---- re-point every reference that used to target the robot body (follow camera, input, ...)
                int fixedRefs = 0;
                foreach (var comp in wrapper.GetComponentsInChildren<Component>(true))
                {
                    if (comp == null || comp.transform.IsChildOf(oldBody.transform)) continue;
                    if (comp.transform.IsChildOf(pal.transform) && comp.gameObject != pal && comp.transform != newCamRoot) continue;
                    var so = new SerializedObject(comp);
                    var it = so.GetIterator();
                    bool changed = false;
                    while (it.NextVisible(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var v = it.objectReferenceValue;
                        if (v != null && map.TryGetValue(v, out var nv) && nv != null) { it.objectReferenceValue = nv; changed = true; fixedRefs++; }
                    }
                    if (changed) so.ApplyModifiedPropertiesWithoutUndo();
                }

                Object.DestroyImmediate(oldBody);
                wrapper.name = "Player";

                // ---- diagnostics so the model can be inspected from the Editor log
                foreach (var smr in pal.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Debug.Log($"[Dormant] Paladin mesh '{smr.name}' materials=[{string.Join(", ", smr.sharedMaterials.Select(m => m != null ? m.name : "null"))}] bounds={smr.bounds.size}");

                var saved = PrefabUtility.SaveAsPrefabAsset(wrapper, OutPrefab);
                Debug.Log($"[Dormant] Saved {OutPrefab} ({comps.Count} components copied, {fixedRefs} references re-pointed).");
                return saved;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void SwapInOpenScene(GameObject prefab)
        {
            var scene = SceneManager.GetActiveScene();
            var oldTpc = Object.FindAnyObjectByType<ThirdPersonController>();
            if (oldTpc == null)
            {
                Debug.LogWarning("[Dormant] No player in the open scene. Open Dormant > Open Drowned Chapel and run this again.");
                return;
            }

            var oldBody = oldTpc.gameObject;
            var pos = oldBody.transform.position;
            var rot = oldBody.transform.rotation;
            var oldRoot = oldBody.transform.root.gameObject;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var newBody = inst.GetComponentInChildren<ThirdPersonController>(true).gameObject;
            newBody.transform.SetPositionAndRotation(pos, rot);

            var mgr = Object.FindAnyObjectByType<GameplayManager>();
            if (mgr != null)
            {
                var so = new SerializedObject(mgr);
                so.FindProperty("player").objectReferenceValue = newBody;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            Object.DestroyImmediate(oldRoot);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Dormant] Player swapped to the Paladin in scene '" + scene.name + "'. Press Play.");

            // show the result: select the knight and frame him in the Scene view
            Selection.activeGameObject = newBody;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            DevFlags.Info("Paladin", "Done. The Paladin is now the player in the Drowned Chapel.\nLook at the Scene view, then press Play.");
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
