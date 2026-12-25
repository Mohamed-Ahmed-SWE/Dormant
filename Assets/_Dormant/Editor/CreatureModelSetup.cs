using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Imports the free (CC0) Quaternius creature models as Generic rigs, builds an Animator Controller per model
    /// (states Idle/Walk/Run/Attack/Hit/Death) and a ready prefab in Resources/Enemies, sized to the creature's gameplay height.</summary>
    public static class CreatureModelSetup
    {
        const string Dir = "Assets/_Dormant/Resources/Enemies/Models";
        // key (prefab name), fbx, target height in metres
        static readonly (string key, string fbx, float height, float yaw)[] Models =
        {
            ("Hound",    "Wolf",     1.05f, 90f),
            ("Acolyte",  "Skeleton", 1.85f, 0f),
            ("Scavenger","Slime",    0.95f, 0f),
        };

        [MenuItem("Dormant/Setup Creature Models")]
        public static void Run()
        {
            var log = new StringBuilder();
            AssetDatabase.Refresh();
            foreach (var m in Models)
            {
                string fbx = $"{Dir}/{m.fbx}.fbx";
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (imp == null) { Debug.LogError("[CreatureModels] missing " + fbx); continue; }
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.SaveAndReimport();

                // loop the locomotion clips
                var clipsDef = imp.defaultClipAnimations;
                foreach (var c in clipsDef)
                {
                    string n = c.name.ToLowerInvariant();
                    c.loopTime = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("fly") || n.Contains("gallop");
                }
                imp.clipAnimations = clipsDef;
                imp.SaveAndReimport();

                var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
                log.AppendLine($"[CreatureModels] {m.fbx}: " + string.Join(", ", clips.Select(c => c.name + "(" + c.length.ToString("F2") + "s)")));

                AnimationClip Pick(params string[] keys)
                {
                    foreach (var k in keys) { var c = clips.FirstOrDefault(x => x.name.ToLowerInvariant().Contains(k)); if (c != null) return c; }
                    return null;
                }
                var idle = Pick("idle", "stand") ?? clips.FirstOrDefault();
                var walk = Pick("walk") ?? idle;
                var run = Pick("run", "gallop", "fly") ?? walk;
                var attack = Pick("attack", "bite", "punch", "claw", "hit_") ?? run;
                var hit = Pick("hit", "recieve", "receive", "damage", "hurt") ?? idle;
                var death = Pick("death", "die", "dead") ?? hit;

                string ctrlPath = $"{Dir}/{m.key}.controller";
                AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                var sm = ctrl.layers[0].stateMachine;
                void St(string name, AnimationClip clip) { var s = sm.AddState(name); s.motion = clip; if (name == "Idle") sm.defaultState = s; }
                St("Idle", idle); St("Walk", walk); St("Run", run); St("Attack", attack); St("Hit", hit); St("Death", death);
                log.AppendLine($"[CreatureModels]   {m.key}: idle={idle?.name} walk={walk?.name} run={run?.name} attack={attack?.name} hit={hit?.name} death={death?.name}");

                // prefab sized to gameplay height
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var root = new GameObject("CreatureModel");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                var anim = inst.GetComponentInChildren<Animator>();
                if (anim == null) anim = inst.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                inst.transform.localRotation = Quaternion.Euler(0f, m.yaw, 0f);
                var b = Bounds(inst);
                float k = b.size.y > 0.0001f ? m.height / b.size.y : 1f;
                root.transform.localScale = Vector3.one * k;
                b = Bounds(root);
                inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);   // feet on the ground, centred
                log.AppendLine($"[CreatureModels]   {m.key}: raw size {Bounds(inst).size / k} scale {k:F3} -> {Bounds(root).size}");

                // own dark, moody materials (the pack's bright flat colours clash with the Nightmare palette)
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                {
                    var olds = r.sharedMaterials; var news = new Material[olds.Length];
                    for (int si = 0; si < olds.Length; si++)
                    {
                        string on = olds[si] != null ? olds[si].name : "Body";
                        bool eye = on.ToLowerInvariant().Contains("eye");
                        Color col; Color emis = Color.black; float smooth = 0.25f;
                        switch (m.key)
                        {
                            case "Hound": col = new Color(0.19f, 0.18f, 0.23f); smooth = 0.2f; break;
                            case "Acolyte": col = new Color(0.58f, 0.55f, 0.47f); smooth = 0.3f; break;
                            default: col = eye ? new Color(0.03f, 0.03f, 0.03f) : new Color(0.30f, 0.14f, 0.38f); smooth = eye ? 0.9f : 0.7f; break;
                        }
                        if (eye) emis = new Color(2.2f, 0.5f, 0.2f);
                        string mp = $"{Dir}/{m.key}_{on.Replace(' ', '_')}.mat";
                        AssetDatabase.DeleteAsset(mp);
                        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        mat.SetColor("_BaseColor", col); mat.SetFloat("_Smoothness", smooth);
                        if (emis.maxColorComponent > 0f) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emis); }
                        AssetDatabase.CreateAsset(mat, mp);
                        news[si] = mat;
                    }
                    r.sharedMaterials = news;
                }
                string pp = $"Assets/_Dormant/Resources/Enemies/{m.key}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, pp);
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        static Bounds Bounds(GameObject go)
        {
            var b = new Bounds(); bool first = true;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                Encap(smr.sharedMesh.bounds, smr.transform.localToWorldMatrix, ref b, ref first);
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Encap(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref b, ref first);
            }
            return b;
        }
        static void Encap(Bounds mb, Matrix4x4 m, ref Bounds b, ref bool first)
        {
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var w = m.MultiplyPoint3x4(c);
                if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
            }
        }
    }
}
