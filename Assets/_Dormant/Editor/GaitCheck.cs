using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Play-mode check of the player's legs: walks him sideways past a camera at each speed, saves strips and foot positions.</summary>
    public static class GaitCheck
    {
        /// <summary>Loads a scene on a temporary run that is never saved.</summary>
        public static void Scene(string name, params string[] flags)
        {
            Dormant.Core.GameSession.Begin(new Dormant.Core.SaveData { slot = -1, playerName = "Test" }); Application.runInBackground = true;
            foreach (var f in flags) Dormant.Story.StoryFlags.Set(f);
            UnityEngine.SceneManagement.SceneManager.LoadScene(name);
        }

        /// <summary>Saves pictures while the game plays: from the game camera, or from a point that follows something.</summary>
        public static void Shots(string path, int count, float every, System.Func<bool> start, System.Func<Pose> from = null, int w = 640, int h = 360, float fov = 32f)
        {
            int n = 0; float next = 0f; Camera own = null; EditorApplication.CallbackFunction f = null;
            f = () =>
            {
                if (!Application.isPlaying || n >= count) { EditorApplication.update -= f; if (own != null) Object.Destroy(own.gameObject); return; }
                if (Time.time < next || (n == 0 && start != null && !start())) return;
                next = Time.time + every; Camera c;
                if (from != null) { if (own == null) { own = new GameObject("shotcam").AddComponent<Camera>(); own.enabled = false; own.fieldOfView = fov; } var p = from(); own.transform.SetPositionAndRotation(p.position, p.rotation); c = own; }
                else c = Camera.main;
                if (c == null) return;
                var rt = RenderTexture.GetTemporary(w, h, 24); var old = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = old; RenderTexture.active = rt;
                var x = new Texture2D(w, h, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
                System.IO.File.WriteAllBytes(path + "_" + n.ToString("00") + ".jpg", x.EncodeToJPG(86)); Object.Destroy(x); n++;
            };
            EditorApplication.update += f;
        }

        public static Pose Side(Transform t, float away, float up)
        {
            Vector3 at = t.position + Vector3.up * 0.95f, p = t.position + t.right * away + Vector3.up * up; return new Pose(p, Quaternion.LookRotation(at - p));
        }

        public static void Go(string dir, float[] speeds, Transform hero, StarterAssets.ThirdPersonController tpc)
        {
            var P = tpc.transform; var an = hero.GetComponentInChildren<Animator>(); int si = 0, n = 0; float t0 = Time.time, next = 0f, dirn = 1f; var log = new System.Text.StringBuilder();
            var cam = new GameObject("legcam").AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 26f; cam.farClipPlane = 200f;
            var lg = new GameObject("leglight").AddComponent<Light>(); lg.type = LightType.Directional; lg.intensity = 2f; lg.transform.rotation = Quaternion.Euler(30f, 10f, 0f);
            Transform L = an.GetBoneTransform(HumanBodyBones.LeftFoot), R = an.GetBoneTransform(HumanBodyBones.RightFoot), H = an.GetBoneTransform(HumanBodyBones.Hips);
            EditorApplication.CallbackFunction f = null;
            f = () =>
            {
                if (!Application.isPlaying || tpc == null || si >= speeds.Length)
                {
                    EditorApplication.update -= f; System.IO.File.WriteAllText(dir + "legs.txt", log.ToString());
                    if (tpc != null) { tpc.ControlLocked = false; tpc.ForcedHorizontalVelocity = Vector3.zero; Object.Destroy(cam.gameObject); Object.Destroy(lg.gameObject); }
                    return;
                }
                tpc.ControlLocked = true; tpc.ForcedHorizontalVelocity = Vector3.right * dirn * speeds[si]; P.rotation = Quaternion.Euler(0f, 90f * dirn, 0f);
                if (Time.time - t0 < 1.2f || Time.time < next) return;
                next = Time.time + 0.06f; float x = P.position.x * dirn;
                log.AppendLine($"{speeds[si]} hip {H.position.y - P.position.y:0.000} L {L.position.x * dirn:0.000},{L.position.y - P.position.y:0.000} ahead {L.position.x * dirn - x:0.00} R {R.position.x * dirn:0.000},{R.position.y - P.position.y:0.000} ahead {R.position.x * dirn - x:0.00}");
                cam.transform.SetPositionAndRotation(P.position + new Vector3(0f, 1f, -5f), Quaternion.identity);
                var rt = RenderTexture.GetTemporary(300, 360, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tx = new Texture2D(300, 360, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 300, 360), 0, 0); RenderTexture.active = null; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
                System.IO.File.WriteAllBytes(dir + "leg_" + si + "_" + n.ToString("00") + ".jpg", tx.EncodeToJPG(85)); Object.Destroy(tx);
                if (++n >= 16) { n = 0; si++; dirn = -dirn; t0 = Time.time; }
            };
            EditorApplication.update += f;
        }
    }
}
