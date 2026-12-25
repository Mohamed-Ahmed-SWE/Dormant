using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Human walking. The old set had one brisk walk and one full run, and everything in between was half of each: an upright body with sprinting legs.
    /// This makes a calm walk and a real jog out of those clips and sets every clip's rate so a planted foot stays where it is on the ground.
    /// </summary>
    public static class HumanGait
    {
        const string Src = "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/", Out = "Assets/_Dormant/Animation/Gait/";
        const string PlayerCtrl = Src + "StarterAssetsThirdPerson.controller", StoryCtrl = "Assets/_Dormant/Resources/Story/StoryHumanoid.controller";
        public const float WalkAt = 1.6f, JogAt = 3.4f, RunAt = 6f;

        // centre of the step, cycle (s), thigh, knee, foot, arm swing, flight
        public static float[] W = { 0.05f, 1.06f, 0.86f, 0.70f, 0.90f, 0.72f, 0f }, J = { -0.04f, 0.72f, 0.62f, 0.66f, 0.80f, 0.70f, 0.55f };

        [MenuItem("Dormant/Build Human Gait")]
        public static string Run()
        {
            if (!AssetDatabase.IsValidFolder(Out.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Dormant/Animation", "Gait");
            var hero = Object.Instantiate(Resources.Load<Dormant.Story.StoryAssets>("Story/StoryAssets").heroModel); hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var log = new StringBuilder();
            try
            {
                var an = hero.GetComponentInChildren<Animator>(); an.applyRootMotion = false;
                AnimationClip idle = Load("Stand--Idle.anim.fbx"), walk0 = Load("Locomotion--Walk_N.anim.fbx"), run = Load("Locomotion--Run_N.anim.fbx");
                idle.SampleAnimation(an.gameObject, 0f);
                var rest = new float[4]; for (int i = 0; i < 4; i++) rest[i] = Foot(an, i).position.y;
                //                                     cycle  thigh knee  foot  arm   flight
                var walk = Balanced(W[0], s => Make(an, rest, walk0, "Walk", W[1], W[2], W[3], W[4], W[5], W[6], s), an, log);
                var jog = Balanced(J[0], s => Make(an, rest, run, "Jog", J[1], J[2], J[3], J[4], J[5], J[6], s), an, log);
                float vw = Stance(an, walk), vj = Stance(an, jog), vr = Stance(an, run);
                log.Append("stance walk " + vw.ToString("0.00") + " jog " + vj.ToString("0.00") + " run " + vr.ToString("0.00") + " walk0 " + Stance(an, walk0).ToString("0.00"));
                foreach (var path in new[] { PlayerCtrl, StoryCtrl })
                {
                    var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                    foreach (var s in c.layers[0].stateMachine.states)
                    {
                        if (s.state.name != "Idle Walk Run Blend" && s.state.name != "Locomotion") continue;
                        var t = (BlendTree)s.state.motion; t.useAutomaticThresholds = false;
                        t.children = new[]
                        {
                            Child(idle, 0f, 1f), Child(walk, WalkAt, WalkAt / vw), Child(jog, JogAt, JogAt / vj), Child(run, RunAt, RunAt / vr)
                        };
                        s.state.iKOnFeet = false;
                        EditorUtility.SetDirty(t); EditorUtility.SetDirty(s.state);
                    }
                    EditorUtility.SetDirty(c);
                }
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(hero); }
            return log.ToString();
        }

        static ChildMotion Child(Motion m, float at, float rate) => new ChildMotion { motion = m, threshold = at, timeScale = rate, directBlendParameter = "Speed" };

        static AnimationClip Load(string f)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Src + f)) if (o is AnimationClip c && !c.name.StartsWith("__")) return c;
            throw new System.Exception("missing " + f);
        }

        static Transform Foot(Animator a, int i) => a.GetBoneTransform(new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }[i]);
        static float Low(Animator a, float[] rest) { float m = 9f; for (int i = 0; i < 4; i++) m = Mathf.Min(m, Foot(a, i).position.y - rest[i]); return m; }

        /// <summary>The same step with a different size and rhythm: each joint keeps its path but swings less around its middle.</summary>
        static AnimationClip Make(Animator an, float[] rest, AnimationClip src, string name, float cycle, float thigh, float knee, float foot, float arm, float flight, float shift)
        {
            var path = Out + name + ".anim"; var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); bool fresh = clip == null;
            if (fresh) clip = new AnimationClip(); else clip.ClearCurves();
            clip.frameRate = 60f; float k = cycle / src.length;
            var binds = AnimationUtility.GetCurveBindings(src); AnimationCurve height = null; EditorCurveBinding hb = default;
            foreach (var b in binds)
            {
                string p = b.propertyName;
                if (p.StartsWith("LeftFootT") || p.StartsWith("RightFootT") || p.StartsWith("LeftFootQ") || p.StartsWith("RightFootQ") || p.StartsWith("LeftHandT") || p.StartsWith("RightHandT") || p.StartsWith("LeftHandQ") || p.StartsWith("RightHandQ")) continue;
                float amp = p.Contains("Upper Leg Front-Back") ? thigh : p.Contains("Lower Leg Stretch") ? knee : p.Contains("Foot Up-Down") ? foot : p.Contains("Arm") ? arm : 1f;
                var c = AnimationUtility.GetEditorCurve(src, b); const int N = 48; float mean = 0f, top = -9f; for (int i = 0; i < N; i++) { float e = c.Evaluate(src.length * i / N); mean += e / N; top = Mathf.Max(top, e); }
                if (p.Contains("Lower Leg Stretch")) mean = top;                 // the knee still straightens fully, it only folds less behind him
                float add = p.Contains("Upper Leg Front-Back") ? shift : 0f;
                var o = new AnimationCurve(); for (int i = 0; i <= N; i++) o.AddKey(new Keyframe(cycle * i / N, mean + (c.Evaluate(src.length * (i % N) / N) - mean) * amp + add));
                for (int i = 0; i < o.length; i++) o.SmoothTangents(i, 0f);
                if (p == "RootT.y") { height = o; hb = b; }
                AnimationUtility.SetEditorCurve(clip, b, o);
            }
            var st = AnimationUtility.GetAnimationClipSettings(src); st.loopTime = true; st.startTime = 0f; st.stopTime = cycle;
            st.loopBlendOrientation = st.loopBlendPositionY = st.loopBlendPositionXZ = true; st.keepOriginalOrientation = st.keepOriginalPositionY = st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            // smaller steps leave the hips too low or the feet in the air: put the lower foot back on the ground (a jog keeps a little of the run's flight)
            if (height != null)
                for (int pass = 0; pass < 2; pass++)
                {
                    var o = new AnimationCurve(); int n = height.length;
                    for (int i = 0; i < n; i++)
                    {
                        float t = height[i].time, u = (i % (n - 1)) / (float)(n - 1);
                        src.SampleAnimation(an.gameObject, src.length * u); float was = Mathf.Max(0f, Low(an, rest));
                        clip.SampleAnimation(an.gameObject, cycle * u); float now = Low(an, rest);
                        o.AddKey(new Keyframe(t, height[i].value + (was * flight - now) / an.humanScale));
                    }
                    for (int i = 0; i < o.length; i++) o.SmoothTangents(i, 0f);
                    height = o; AnimationUtility.SetEditorCurve(clip, hb, height);
                }
            clip.name = name; if (fresh) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>Turns both thighs until the planted foot travels evenly from in front of the hips to behind them (centre = metres ahead of the hips).</summary>
        static AnimationClip Balanced(float centre, System.Func<float, AnimationClip> make, Animator an, StringBuilder log)
        {
            float a = 0f, b = 0.1f; var c = make(a); float fa = Centre(an, c) - centre; float first = fa; c = make(b); float fb = Centre(an, c) - centre;
            for (int i = 0; i < 5 && Mathf.Abs(fb) > 0.005f && Mathf.Abs(fb - fa) > 1e-5f; i++)
            { float n = Mathf.Clamp(b - fb * (b - a) / (fb - fa), -0.6f, 0.6f); a = b; fa = fb; b = n; c = make(b); fb = Centre(an, c) - centre; }
            log.Append(c.name + " thigh shift " + b.ToString("0.000") + " centre was " + (first + centre).ToString("0.000") + " now " + (fb + centre).ToString("0.000") + " | "); return c;
        }

        static float Centre(Animator an, AnimationClip c)
        {
            const int N = 60; float lo = 9f, hi = -9f; var low = new[] { 9f, 9f }; var last = new[] { -9f, -9f };
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < N; i++)
                {
                    c.SampleAnimation(an.gameObject, c.length * i / N); float h = an.GetBoneTransform(HumanBodyBones.Hips).position.z;
                    for (int f = 0; f < 2; f++) { var p = Foot(an, f).position; if (pass == 0) low[f] = Mathf.Min(low[f], p.y); else { if (p.y < low[f] + 0.05f && p.z - h < last[f]) { lo = Mathf.Min(lo, p.z - h); hi = Mathf.Max(hi, p.z - h); } last[f] = p.z - h; } }
                }
            return (lo + hi) * 0.5f;
        }

        /// <summary>How fast the ground has to pass under the planted foot (m/s).</summary>
        static float Stance(Animator an, AnimationClip c)
        {
            // the part of the foot that carries the weight: the ankle after the heel lands, the toes as it pushes off
            const int N = 80; var v = new List<float>();
            var y = new float[4, N + 1]; var z = new float[4, N + 1]; var low = new[] { 9f, 9f, 9f, 9f };
            for (int i = 0; i <= N; i++)
            {
                c.SampleAnimation(an.gameObject, c.length * i / N);
                for (int f = 0; f < 4; f++) { var b = Foot(an, f).position; y[f, i] = b.y; z[f, i] = b.z; low[f] = Mathf.Min(low[f], b.y); }
            }
            for (int i = 0; i < N; i++)
            {
                int best = 0; float g = 9f; for (int f = 0; f < 4; f++) if (y[f, i] - low[f] < g) { g = y[f, i] - low[f]; best = f; }
                if (g < 0.02f) v.Add((z[best, i] - z[best, i + 1]) / (c.length / N));
            }
            v.Sort(); return v.Count > 0 ? v[v.Count / 2] : 1f;
        }
    
        /// <summary>Side view strips of the gaits for a look before playing (walk and jog on the hero, walk on a prisoner, the full run).</summary>
        public static void Strips(string dir)
        {
            var sa = Resources.Load<Dormant.Story.StoryAssets>("Story/StoryAssets"); int row = 0;
            var cam = new GameObject("c").AddComponent<Camera>(); cam.enabled = false; cam.cullingMask = 1 << 31; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.6f, 0.62f, 0.68f); cam.fieldOfView = 26f;
            cam.transform.SetPositionAndRotation(new Vector3(4.6f, 0.95f, 0f), Quaternion.Euler(0f, -90f, 0f)); var rt = new RenderTexture(260, 360, 24); cam.targetTexture = rt;
            var light = new GameObject("l").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2.5f; light.transform.rotation = Quaternion.Euler(30f, -70f, 0f);
            foreach (var kind in new[] { "Walk", "Jog", "PWalk", "Run" })
            {
                var g = Object.Instantiate(kind == "PWalk" ? sa.prisoners[0] : sa.heroModel); foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = 31;
                var c = kind == "Run" ? Load("Locomotion--Run_N.anim.fbx") : AssetDatabase.LoadAssetAtPath<AnimationClip>(Out + kind.TrimStart('P') + ".anim"); var a = g.GetComponentInChildren<Animator>();
                for (int i = 0; i < 12; i++)
                {
                    c.SampleAnimation(a.gameObject, c.length * i / 12f); cam.Render(); RenderTexture.active = rt; var x = new Texture2D(260, 360); x.ReadPixels(new Rect(0, 0, 260, 360), 0, 0); RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(dir + "gait_" + row + "_" + i.ToString("00") + ".jpg", x.EncodeToJPG(88)); Object.DestroyImmediate(x);
                }
                Object.DestroyImmediate(g); row++;
            }
            Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(light.gameObject);
        }
    }
}
