using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Setup Slave Character.
    /// Imports Slave.fbx as a Humanoid (A-pose arms are corrected to a T-pose reference, like Nael), builds the two URP materials
    /// from the baked colour/eye textures, and saves Prefabs/Slave.prefab using the player's animator controller.
    /// </summary>
    public static class SlaveSetup
    {
        const string Dir = "Assets/_Dormant/Characters/Slave";
        const string Fbx = Dir + "/Slave.fbx";
        const string PlayerPrefab = "Assets/_Dormant/Prefabs/PlayerPaladin.prefab";
        const string OutPrefab = "Assets/_Dormant/Prefabs/Slave.prefab";

        [MenuItem("Dormant/Setup Slave Character")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.SaveAndReimport();

            SetTPose();
            MakeMaterials();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[Slave] avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}");
            MakePrefab(avatar);
            AssetDatabase.SaveAssets();
            Debug.Log("[Slave] DONE");
        }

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

        static void MakeMaterials()
        {
            var imported = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Material>().ToList();
            Debug.Log("[Slave] fbx materials: " + string.Join(", ", imported.Select(m => m.name)));
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            foreach (var m in imported)
            {
                bool eye = m.name.ToLower().Contains("eye");
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + (eye ? "/Slave_eye.png" : "/Slave_color.png"));
                string path = Dir + (eye ? "/Slave_Eye.mat" : "/Slave_Lit.mat");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", eye ? 0.4f : 0.15f);
                EditorUtility.SetDirty(mat);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            }
            imp.SaveAndReimport();
        }

        public static void Preview()
        {
            const string outDir = "C:/Users/Mohamed/AppData/Local/Temp/claude/s/705305046896/scratchpad/";
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
            var log = $"avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}\n";
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(OutPrefab));
            var anim = inst.GetComponent<Animator>();
            var light = new GameObject("sun").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 2.8f;
            light.transform.rotation = Quaternion.Euler(40, 150, 0);
            var cam = new GameObject("shot").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.38f, 0.42f); cam.fieldOfView = 30f;
            var rt = new RenderTexture(600, 900, 24); cam.targetTexture = rt;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var clips = anim.runtimeAnimatorController.animationClips;
            log += "clips: " + string.Join(", ", clips.Select(c => c.name).Distinct()) + "\n";
            int i = 0;
            foreach (var k in new[] { "Idle", "Run_N" })
            {
                var clip = clips.FirstOrDefault(c => c.name == k);
                if (clip == null) continue;
                anim.Rebind();
                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(inst, clip, clip.length * 0.3f);
                AnimationMode.EndSampling();
                cam.transform.position = inst.transform.position + Vector3.forward * -3.6f + Vector3.right * 1.2f + Vector3.up * 1.1f;
                cam.transform.LookAt(inst.transform.position + Vector3.up * 0.95f);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes(outDir + $"slave_unity_{i++}_{k}.png", tex.EncodeToPNG());
                RenderTexture.active = null;
                AnimationMode.StopAnimationMode();
            }
            System.IO.File.WriteAllText(outDir + "slave_unity.txt", log);
        }

        static void MakePrefab(Avatar avatar)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            root.name = "Slave";
            var anim = root.GetComponent<Animator>() ?? root.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.applyRootMotion = false;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var pa = player.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.runtimeAnimatorController != null);
            if (pa != null) anim.runtimeAnimatorController = pa.runtimeAnimatorController;
            PrefabUtility.SaveAsPrefabAsset(root, OutPrefab);
            Object.DestroyImmediate(root);
            Debug.Log($"[Slave] prefab saved, controller={(pa != null ? pa.runtimeAnimatorController.name : "none")}");
        }
    }
}
