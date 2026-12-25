using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Builds the Mountain King boss prefab (rigged Blender model: 4 arms) with its Animator and textured material.</summary>
    public static class MountainKingSetup
    {
        const string Dir = "Assets/_Dormant/Resources/Enemies/Models/MountainKing";
        const float Height = 1.9f;   // metres before the boss multipliers (BossEncounter scales it up again)
        const float Yaw = 0f;        // set so the face looks along +Z

        [MenuItem("Dormant/Setup Mountain King")]
        public static void Run()
        {
            var log = new StringBuilder();
            AssetDatabase.Refresh();
            var ti = AssetImporter.GetAtPath(Dir + "/MountainKing_normal.png") as TextureImporter;
            if (ti != null) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }

            string fbx = Dir + "/MountainKing.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            var defs = imp.defaultClipAnimations;
            foreach (var c in defs)
            {
                string n = c.name.ToLowerInvariant();
                c.loopTime = n.Contains("idle") || n.Contains("walk") || n.Contains("run");
            }
            imp.clipAnimations = defs;
            imp.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            log.AppendLine("[MountainKing] clips: " + string.Join(", ", clips.Select(c => c.name + "(" + c.length.ToString("F2") + "s)")));
            AnimationClip Pick(string k) => clips.FirstOrDefault(x => x.name.ToLowerInvariant().Contains(k));
            var idle = Pick("idle") ?? clips.FirstOrDefault();

            string ctrlPath = Dir + "/MountainKing.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var (name, key) in new[] { ("Idle", "idle"), ("Walk", "walk"), ("Run", "run"), ("Attack", "attack"), ("Hit", "hit"), ("Death", "death") })
            {
                var s = sm.AddState(name); s.motion = Pick(key) ?? idle;
                if (name == "Idle") sm.defaultState = s;
            }

            string mp = Dir + "/MountainKing.mat";
            AssetDatabase.DeleteAsset(mp);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/MountainKing_albedo.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/MountainKing_normal.png"));
            mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_Smoothness", 0.28f); mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, mp);

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject("CreatureModel");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
            var anim = inst.GetComponentInChildren<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            inst.transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true; }
            var b = Bounds(inst);
            float k = b.size.y > 0.0001f ? Height / b.size.y : 1f;
            root.transform.localScale = Vector3.one * k;
            b = Bounds(root);
            inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
            log.AppendLine($"[MountainKing] raw {Bounds(inst).size / k} scale {k:F3}");
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/_Dormant/Resources/Enemies/MountainKing.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        /// <summary>Renders Idle / Walk / Attack / Death poses to PNGs (batch mode friendly).</summary>
        public static void Shots()
        {
            string outDir = System.Environment.GetEnvironmentVariable("KING_SHOTS") ?? "C:/Temp";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Resources/Enemies/MountainKing.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
            var l = new GameObject("L").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; l.transform.rotation = Quaternion.Euler(35, 150, 0);
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.55f);
            var cam = new GameObject("C").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.12f, 0.13f, 0.18f);
            var anim = go.GetComponentInChildren<Animator>();
            foreach (var (state, t, name) in new[] { ("Idle", 0.5f, "idle"), ("Walk", 0.25f, "walk"), ("Attack", 0.6f, "attack"), ("Death", 1.0f, "death") })
            {
                anim.Play(state, 0, 0f); anim.Update(0f);
                anim.Update(t * anim.GetCurrentAnimatorStateInfo(0).length);
                cam.transform.position = new Vector3(1.9f, 1.3f, 3.4f); cam.transform.LookAt(new Vector3(0, 0.95f, 0)); cam.fieldOfView = 50f;
                var rt = new RenderTexture(900, 700, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(900, 700); tex.ReadPixels(new Rect(0, 0, 900, 700), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes($"{outDir}/king_{name}.png", tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
            }
            Object.DestroyImmediate(go); Object.DestroyImmediate(l.gameObject); Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[MountainKing] shots written");
        }

        static Bounds Bounds(GameObject go)
        {
            var b = new Bounds(); bool first = true;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (smr.sharedMesh != null) Encap(smr.sharedMesh.bounds, smr.transform.localToWorldMatrix, ref b, ref first);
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
