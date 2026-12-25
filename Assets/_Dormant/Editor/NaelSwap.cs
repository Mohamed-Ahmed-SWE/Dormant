using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Swap Knight To Nael.
    /// Puts the Nael model where the Paladin model was (player prefab and arena bots). Components, camera rig,
    /// animator controller and the Mixamo clips stay as they are; only the model and its Humanoid avatar change.
    /// </summary>
    public static class NaelSwap
    {
        const string Dir = "Assets/_Dormant/Characters/Nael";
        const string Fbx = Dir + "/Nael.fbx";
        const string TexDir = Dir + "/Textures";
        const string MatPath = Dir + "/Nael_Lit.mat";
        const string OldFbx = "Assets/_Dormant/Characters/Paladin/Paladin.fbx";
        const string PlayerPrefab = "Assets/_Dormant/Prefabs/PlayerPaladin.prefab";
        static readonly string[] Scenes =
        {
            "DrownedChapel", "ForgottenShore", "TeamArena", "TeamArena2", "WinterMountain"
        };

        [MenuItem("Dormant/Swap Knight To Nael")]
        public static void Run()
        {
            var avatar = PrepareModel();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            SwapPrefab(model, avatar);
            SwapScenes(model, avatar);
            AssetDatabase.SaveAssets();
            Preview();
            Debug.Log("[Nael] DONE");
        }

        static Avatar PrepareModel()
        {
            AssetDatabase.Refresh();
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.SaveAndReimport();

            if (!AssetDatabase.IsValidFolder(TexDir)) AssetDatabase.CreateFolder(Dir, "Textures");
            imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (Directory.GetFiles(TexDir).Length == 0) imp.ExtractTextures(TexDir);
            AssetDatabase.Refresh();
            imp.SaveAndReimport();

            SetTPose();
            MakeMaterial();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[Nael] avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}");
            return avatar;
        }

        /// <summary>The model is bound with its arms hanging; Humanoid retargeting needs a T-pose as the reference.</summary>
        static void SetTPose()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var go = Object.Instantiate(model);
            go.name = model.name;
            var all = go.GetComponentsInChildren<Transform>(true);
            Transform Bone(string n) => all.First(t => t.name == "mixamorig:" + n);

            foreach (var side in new[] { "Left", "Right" })
            {
                var chain = new[] { Bone(side + "Arm"), Bone(side + "ForeArm"), Bone(side + "Hand") };
                var outward = Vector3.right * Mathf.Sign(chain[0].position.x - go.transform.position.x);
                for (int i = 0; i < 2; i++)
                {
                    var dir = (chain[i + 1].position - chain[i].position).normalized;
                    chain[i].rotation = Quaternion.FromToRotation(dir, outward) * chain[i].rotation;
                }
            }

            var human = new Dictionary<string, string>
            {
                { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine1" }, { "UpperChest", "Spine2" },
                { "Neck", "Neck" }, { "Head", "Head" }
            };
            foreach (var s in new[] { "Left", "Right" })
            {
                human[s + "Shoulder"] = s + "Shoulder";
                human[s + "UpperArm"] = s + "Arm";
                human[s + "LowerArm"] = s + "ForeArm";
                human[s + "Hand"] = s + "Hand";
                human[s + "UpperLeg"] = s + "UpLeg";
                human[s + "LowerLeg"] = s + "Leg";
                human[s + "Foot"] = s + "Foot";
                human[s + "Toes"] = s + "ToeBase";
            }

            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            var desc = imp.humanDescription;
            desc.human = human.Select(kv =>
            {
                var b = new HumanBone { humanName = kv.Key, boneName = "mixamorig:" + kv.Value };
                b.limit.useDefaultValues = true;
                return b;
            }).ToArray();
            desc.skeleton = all.Select(t => new SkeletonBone
            {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
            }).ToArray();
            imp.humanDescription = desc;
            imp.SaveAndReimport();
            Object.DestroyImmediate(go);
        }

        static void MakeMaterial()
        {
            var imported = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Material>().FirstOrDefault();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            // the FBX stores the textures without a file extension, so they are picked up from the folder
            Texture baseMap = null, bump = null;
            foreach (var file in Directory.GetFiles(TexDir).Where(f => !f.EndsWith(".meta")))
            {
                var path = file.Replace('\\', '/');
                if (Path.GetFileNameWithoutExtension(path).EndsWith("_normal"))
                {
                    var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                    bump = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
                else baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
            if (bump != null)
            {
                mat.SetTexture("_BumpMap", bump);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0.1f);
            mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            if (imported != null)
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), imported.name), mat);
                imp.SaveAndReimport();
            }
            Debug.Log($"[Nael] material base={(baseMap != null ? baseMap.name : "none")} normal={(bump != null ? bump.name : "none")}");
        }

        static bool IsOldModel(GameObject go) =>
            PrefabUtility.IsAnyPrefabInstanceRoot(go) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == OldFbx;

        static void Replace(GameObject instance, GameObject model, Avatar avatar)
        {
            var settings = new PrefabReplacingSettings
            {
                objectMatchMode = ObjectMatchMode.ByHierarchy,
                logInfo = false
            };
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(instance, model, settings, InteractionMode.AutomatedAction);
            var anim = instance.GetComponent<Animator>();
            if (anim != null)
            {
                anim.avatar = avatar;
                PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
            }
            foreach (var t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = instance.layer;
        }

        static void SwapPrefab(GameObject model, Avatar avatar)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            var targets = root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).Where(IsOldModel).ToList();
            foreach (var go in targets) Replace(go, model, avatar);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[Nael] player prefab: replaced {targets.Count}");
        }

        static void SwapScenes(GameObject model, Avatar avatar)
        {
            foreach (var name in Scenes)
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Dormant/Scenes/{name}.unity");
                var targets = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Select(t => t.gameObject)
                    .Where(g => IsOldModel(g) && !PrefabUtility.IsPartOfPrefabInstance(g.transform.parent))
                    .ToList();
                foreach (var go in targets) Replace(go, model, avatar);
                if (targets.Count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                var mgr = Object.FindAnyObjectByType<GameplayManager>();
                var player = mgr != null ? new SerializedObject(mgr).FindProperty("player").objectReferenceValue : null;
                Debug.Log($"[Nael] scene {name}: replaced {targets.Count}, manager={(mgr != null)}, player={(player != null)}");
            }
        }

        static void Shot(Camera cam, RenderTexture rt, Vector3 from, Vector3 at, string name)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"C:/Users/Mohamed/AppData/Local/Temp/claude/s/705305046896/scratchpad/nael_preview_{name}.png", tex.EncodeToPNG());
        }

        /// <summary>Renders the player prefab playing a few of its clips, to check the retargeting by eye.</summary>
        static void Preview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            var anim = inst.GetComponentsInChildren<Animator>(true).First(a => a.avatar != null && a.avatar.isHuman);
            foreach (var c in inst.GetComponentsInChildren<Camera>(true)) c.enabled = false;

            var light = new GameObject("sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2.8f;
            light.transform.rotation = Quaternion.LookRotation(-inst.transform.forward - Vector3.up * 0.7f - inst.transform.right * 0.4f);
            var cam = new GameObject("shot").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.38f, 0.42f);
            cam.fieldOfView = 30f;
            var body = anim.transform;
            cam.transform.position = body.position + body.forward * 3.6f + body.right * 1.2f + Vector3.up * 1.1f;
            cam.transform.LookAt(body.position + Vector3.up * 0.95f);
            var rt = new RenderTexture(600, 900, 24);
            cam.targetTexture = rt;

            anim.fireEvents = false;   // footstep/landing events need the running game
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var clips = anim.runtimeAnimatorController.animationClips;
            Debug.Log("[Nael] clips: " + string.Join(", ", clips.Select(c => c.name).Distinct()));
            var start = body.position;
            var picked = new[] { "Idle", "Run_N", "InAir" }
                .Select(k => clips.FirstOrDefault(c => c.name == k))
                .Where(c => c != null).Distinct().ToList();
            int i = 0;
            foreach (var clip in picked)
            {
                anim.Rebind();
                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(anim.gameObject, clip, clip.length * 0.3f);
                AnimationMode.EndSampling();
                body.position = start;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes($"C:/Users/Mohamed/AppData/Local/Temp/claude/s/705305046896/scratchpad/nael_preview_{i++}.png", tex.EncodeToPNG());
                if (clip.name == "Idle")
                {
                    var front = cam.transform.position;
                    var look = cam.transform.rotation;
                    Shot(cam, rt, body.position - body.forward * 3.8f + Vector3.up * 1.2f, body.position + Vector3.up * 0.95f, "back");
                    Shot(cam, rt, body.position + body.forward * 1.3f + Vector3.up * 1.6f, body.position + Vector3.up * 1.55f, "face");
                    cam.transform.SetPositionAndRotation(front, look);
                }
                RenderTexture.active = null;
                AnimationMode.StopAnimationMode();
            }
        }
    }
}
