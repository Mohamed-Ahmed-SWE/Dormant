#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dormant.Film
{
    /// <summary>
    /// The studio behind the opening film. Editor only: it never ships. In play mode, FilmStage.Shoot("wolf", folder) sets one shot
    /// up with the game's own models, maps and effects and writes it as numbered JPG frames at 30 fps. The frames are then cut,
    /// graded and mixed into Resources/Film/DormantIntro.mp4. The shots themselves are in FilmStage.Shots.cs.
    /// </summary>
    [DefaultExecutionOrder(30000)]
    public sealed partial class FilmStage : MonoBehaviour
    {
        public const int Fps = 30;
        public static string Status = "idle";
        static readonly List<Act> Acts = new List<Act>();

        string _dir, _shot; int _frame, _every = 1, _warm = 3; float _dur;
        Camera _cam; RenderTexture _rt; Texture2D _tex; Volume _vol; DepthOfField _dof; ColorAdjustments _col; Bloom _bloom; WhiteBalance _wb; Vignette _vig; float _fov = 40f;
        Action<float> _step; Action<float> _late;
        static GameObject _player, _skyMoon; static Transform _swordSource; static float _sun = -1f, _amb = 1f;

        /// <summary>Shoots a list one after the other ("scene:shot"), loading each map first. The log says when it is finished.</summary>
        public static void ShootAll(string[] list, string dir, int every, int w, int h)
        {
            Directory.CreateDirectory(dir); File.WriteAllText(dir + "/log.txt", ""); var q = new Queue<string>(list); Status = "idle"; float ready = 0f; string want = null;
            EditorApplication.CallbackFunction cb = null; cb = () =>
            {
                if (!Application.isPlaying) { EditorApplication.update -= cb; return; }
                if (Status.StartsWith("running")) return;
                if (want == null)
                {
                    if (Status != "idle") File.AppendAllText(dir + "/log.txt", Status + "\n"); Status = "idle";
                    if (q.Count == 0) { File.AppendAllText(dir + "/log.txt", "ALL\n"); EditorApplication.update -= cb; return; }
                    want = q.Dequeue(); string sc = want.Split(':')[0];
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != sc || want.Contains("fight")) { foreach (var o in FindObjectsByType<FilmStage>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DestroyImmediate(o.gameObject); ResetStatics(); if (sc == "WinterMountain") Dormant.Core.GameSession.End(); else Dormant.Core.GameSession.Begin(new Dormant.Core.SaveData { slot = -1, playerName = "Nael", inventoryInitialized = true, equippedWeapon = "novice_blade" }); UnityEngine.SceneManagement.SceneManager.LoadScene(sc); ready = Time.realtimeSinceStartup + 2f; }
                    return;
                }
                if (Time.realtimeSinceStartup < ready || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != want.Split(':')[0]) return;
                string shot = want.Split(':')[1]; want = null; Shoot(shot, dir, every, w, h);
            }; EditorApplication.update += cb;
        }

        public static void Shoot(string shot, string dir, int every = 1, int w = 1920, int h = 804)
        {
            foreach (var old in FindObjectsByType<FilmStage>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DestroyImmediate(old.gameObject);
            foreach (var a in Acts) a.Kill(); Acts.Clear();
            var s = new GameObject("FilmStage").AddComponent<FilmStage>();
            s._shot = shot; s._dir = dir; s._every = every; Directory.CreateDirectory(dir);
            s._rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); s._tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Time.captureFramerate = Fps; Time.timeScale = 1f; Application.runInBackground = true; UnityEngine.Random.InitState(7);
            Status = "running " + shot; _terrain = false;
            try { s.Prepare(); s.Build(shot); } catch (Exception e) { Status = "ERROR " + e; Debug.LogException(e); Destroy(s.gameObject); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void ResetStatics() { _player = null; _skyMoon = null; _swordSource = null; _sun = -1f; }

        void Prepare()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) { c.enabled = false; c.tag = "Untagged"; }
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m == null) continue; string n = m.GetType().Name;
                if (n == "StoryDirector" || n == "ObjectiveTracker" || n == "StoryScript" || n == "ElitePacks" || n == "BossEncounter" || n == "SceneAudioDirector") { m.StopAllCoroutines(); m.enabled = false; }
            }
            if (_player == null) _player = GameObject.Find("PlayerPaladin"); else _player.SetActive(true);
            if (_skyMoon == null) _skyMoon = GameObject.Find("Moon"); else _skyMoon.SetActive(true);
            if (RenderSettings.sun != null) { if (_sun < 0f) { _sun = RenderSettings.sun.intensity; _amb = RenderSettings.ambientIntensity; } RenderSettings.sun.intensity = _sun; RenderSettings.ambientIntensity = _amb; }
            if (_player != null && _swordSource == null) { var rig = _player.GetComponentInChildren<Dormant.Player.SwordRig>(true); if (rig != null) _swordSource = rig.transform.Find("Sword"); }
            var go = new GameObject("FilmCamera"); go.transform.SetParent(transform); go.tag = "MainCamera";
            _cam = go.AddComponent<Camera>(); _cam.targetTexture = _rt; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 5000f; _cam.allowHDR = true;
            var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; d.antialiasingQuality = AntialiasingQuality.High; d.dithering = true;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            _dof = p.Add<DepthOfField>(true); _dof.mode.Override(DepthOfFieldMode.Off);
            _col = p.Add<ColorAdjustments>(false); _bloom = p.Add<Bloom>(false); _bloom.intensity.Override(0.9f); _bloom.threshold.Override(0.95f); _bloom.scatter.Override(0.72f);
            _vig = p.Add<Vignette>(false); _vig.intensity.Override(0.32f); _vig.smoothness.Override(0.6f); _wb = p.Add<WhiteBalance>(false);
            var v = new GameObject("FilmVolume"); v.transform.SetParent(transform); _vol = v.AddComponent<Volume>(); _vol.isGlobal = true; _vol.priority = 1000; _vol.profile = p;
        }

        /// <summary>Switches the running game off (player, enemies, HUD) and leaves only the map and its weather.</summary>
        void ClearGame()
        {
            if (_player != null) _player.SetActive(false);
            var sys = GameObject.Find("_Systems"); if (sys != null) sys.SetActive(false);
            foreach (var e in FindObjectsByType<Dormant.Enemies.EnemyBrain>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
            foreach (var a in FindObjectsByType<Dormant.Story.StoryActor>(FindObjectsSortMode.None)) a.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_step == null) return;
            _cam.enabled = true;
            float t = _frame / (float)Fps;
            foreach (var a in Acts) a.Tick(1f / Fps);
            _step(t);
        }

        void LateUpdate()
        {
            if (_step == null) return;
            float t = _frame / (float)Fps;
            _late?.Invoke(t);
            foreach (var a in Acts) a.Late();
            _cam.fieldOfView = _fov;
            _cam.Render(); _cam.enabled = false;
            if (_warm > 0) { _warm--; return; }                                  // the first frames let lights, skies and particles settle
            if (_frame % _every == 0)
            {
                RenderTexture.active = _rt; _tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); RenderTexture.active = null;
                File.WriteAllBytes(_dir + "/" + _shot + "_" + (_frame / _every).ToString("0000") + ".jpg", _tex.EncodeToJPG(94));
            }
            _frame++;
            if (_frame / (float)Fps >= _dur) { Status = "done " + _shot + " " + _frame; _step = null; Time.captureFramerate = 0; }
        }

        // ------------------------------------------------------------------ helpers

        static T Asset<T>(string path) where T : UnityEngine.Object { var a = AssetDatabase.LoadAssetAtPath<T>("Assets/_Dormant/" + path); if (a == null) throw new Exception("missing " + path); return a; }
        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static bool _terrain;
        static Vector3 Ground(Vector3 p, float from = 60f)
        {
            if (_terrain && Terrain.activeTerrain != null) { p.y = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y; return p; }
            return Hit(p, from);
        }
        static Vector3 Hit(Vector3 p, float from) => Physics.Raycast(new Vector3(p.x, p.y + from, p.z), Vector3.down, out var h, 400f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        /// <summary>Handheld life: two slow noises, in degrees.</summary>
        static Quaternion Hand(float t, float amount) => Quaternion.Euler((Mathf.PerlinNoise(t * 0.7f, 3f) - 0.5f) * amount, (Mathf.PerlinNoise(9f, t * 0.6f) - 0.5f) * amount, (Mathf.PerlinNoise(t * 0.5f, 7f) - 0.5f) * amount * 0.5f);
        static Vector3 Shake(float t, float amount) => new Vector3(Mathf.PerlinNoise(t * 19f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 21f) - 0.5f, 0f) * amount;

        void Cam(Vector3 pos, Vector3 look, float fov, float t = 0f, float hand = 0.6f, float roll = 0f)
        { _cam.transform.position = pos; _cam.transform.rotation = Quaternion.LookRotation(look - pos) * Hand(t, hand) * Quaternion.Euler(0, 0, roll); _fov = fov; }

        void Focus(float distance, float aperture = 2f, float focal = 85f)
        { _dof.mode.Override(DepthOfFieldMode.Bokeh); _dof.focusDistance.Override(distance); _dof.aperture.Override(aperture); _dof.focalLength.Override(focal); _dof.bladeCount.Override(9); }

        void Grade(float exposure, float contrast, float saturation, Color filter, float temperature = 0f)
        { _col.postExposure.Override(exposure); _col.contrast.Override(contrast); _col.saturation.Override(saturation); _col.colorFilter.Override(filter); _wb.temperature.Override(temperature); }

        Light Lamp(Vector3 pos, Color c, float intensity, float range, Transform parent = null, float spot = 0f, Vector3 aim = default, bool shadows = false)
        {
            var l = new GameObject("FilmLight").AddComponent<Light>(); l.transform.SetParent(parent != null ? parent : transform, false); l.transform.position = pos;
            l.type = spot > 0f ? LightType.Spot : LightType.Point; if (spot > 0f) { l.spotAngle = spot; l.innerSpotAngle = spot * 0.5f; l.transform.LookAt(aim); }
            l.color = c; l.intensity = intensity; l.range = range; l.shadows = shadows ? LightShadows.Soft : LightShadows.None; return l;
        }

        Transform Card(string tex, Vector3 pos, float w, float h, Color c, Transform parent = null, bool additive = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(g.GetComponent<Collider>()); g.name = "Card"; g.transform.SetParent(parent != null ? parent : transform, true);
            g.transform.position = pos; g.transform.localScale = new Vector3(w, h, 1f); var r = g.GetComponent<Renderer>(); r.shadowCastingMode = ShadowCastingMode.Off;
            r.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Asset<Texture2D>("Cinematic/" + tex + ".png"), color = c }; return g.transform;
        }

        ParticleSystem Mist(Vector3 pos, Vector3 box, int count, float size, Color c, Vector3 wind)
        {
            var g = new GameObject("Mist"); g.transform.SetParent(transform); g.transform.position = pos; g.SetActive(false); var ps = g.AddComponent<ParticleSystem>(); var m = ps.main;
            m.startLifetime = 14f; m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f); m.startSpeed = 0f; m.startColor = c; m.maxParticles = count * 2; m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); m.prewarm = true; m.loop = true; m.duration = 14f;
            var e = ps.emission; e.rateOverTime = count / 14f; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = box;
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = wind.x; v.y = wind.y; v.z = wind.z;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }); col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Asset<Texture2D>("Cinematic/Film_Mist_" + (count % 2) + ".png") }; r.maxParticleSize = 6f; g.SetActive(true); return ps;
        }

        ParticleSystem Flecks(Vector3 pos, Vector3 box, int count, float size, Color c, Vector3 wind, float life = 6f)
        {
            var ps = Mist(pos, box, count, size, c, wind); var m = ps.main; m.startLifetime = life; m.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size * 1.4f); var e = ps.emission; e.rateOverTime = count / life; var n = ps.noise; n.enabled = true; n.strength = 0.7f; n.frequency = 0.4f;
            ps.GetComponent<ParticleSystemRenderer>().material.mainTexture = Asset<Texture2D>("Cinematic/Film_Soft.png"); ps.Clear(); ps.Simulate(life, true, true); ps.Play(); return ps;
        }

        GameObject Prop(string path, Vector3 pos, Quaternion rot, float scale, Material mat = null)
        { var g = Instantiate(Asset<GameObject>(path), pos, rot, transform); g.transform.localScale *= scale; if (mat != null) foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray(); return g; }

        /// <summary>Any prefab or model as a puppet: every game script, collider and agent is taken off before it can wake up.</summary>
        Act Actor(string path, Vector3 pos, float yaw, float scale = 1f) => Actor(Asset<GameObject>(path), pos, yaw, scale);
        Act Actor(GameObject src, Vector3 pos, float yaw, float scale = 1f)
        {
            var box = new GameObject("box"); box.SetActive(false); var g = Instantiate(src, box.transform);
            for (int pass = 0; pass < 3; pass++) foreach (var m in g.GetComponentsInChildren<MonoBehaviour>(true)) if (m != null) DestroyImmediate(m);
            foreach (var c in g.GetComponentsInChildren<CharacterController>(true)) DestroyImmediate(c); foreach (var c in g.GetComponentsInChildren<AudioListener>(true)) DestroyImmediate(c);
            for (int pass = 0; pass < 3; pass++) foreach (var m in g.GetComponentsInChildren<MonoBehaviour>(true)) if (m != null) DestroyImmediate(m);
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c); foreach (var c in g.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) DestroyImmediate(c); foreach (var c in g.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
            g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); g.transform.localScale *= scale; DestroyImmediate(box);
            var a = new Act(g); Acts.Add(a); return a;
        }

        const string Mix = "Animation/Mixamo/Paladin@", Walk = "Walk_N", Run = "Run_N", Idle = "Idle";
        static AnimationClip Human(string name)
        {
            string p = name == "Idle" ? "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/Stand--Idle.anim.fbx" : name == "Walk_N" ? "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Walk_N.anim.fbx" : name == "Run_N" ? "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Run_N.anim.fbx" : "Assets/_Dormant/" + Mix + name + ".fbx";
            var c = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__")); if (c == null) throw new Exception("no clip " + p); return c;
        }

        public sealed class Act
        {
            public readonly GameObject go; public readonly Transform tr; public readonly Animator an; PlayableGraph _g; AnimationMixerPlayable _mix; readonly AnimationClipPlayable[] _p = new AnimationClipPlayable[2]; readonly AnimationClip[] _c = new AnimationClip[2]; readonly bool[] _loop = new bool[2]; int _k; float _fade = 1f, _w = 1f, _speed = 1f;
            readonly AnimationClip[] _own; public Transform sword; public float raise; public Vector3 raiseDir = Vector3.up; public Vector3? blade;
            public Act(GameObject g)
            {
                go = g; tr = g.transform; an = g.GetComponentInChildren<Animator>(); if (an == null) an = g.AddComponent<Animator>(); _own = an.runtimeAnimatorController != null ? an.runtimeAnimatorController.animationClips : new AnimationClip[0];
                an.runtimeAnimatorController = null; an.applyRootMotion = false; an.fireEvents = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; foreach (var s in g.GetComponentsInChildren<SkinnedMeshRenderer>()) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; }
                _g = PlayableGraph.Create("film"); _g.SetTimeUpdateMode(DirectorUpdateMode.GameTime); var o = AnimationPlayableOutput.Create(_g, "o", an); _mix = AnimationMixerPlayable.Create(_g, 2); o.SetSourcePlayable(_mix); _g.Play();
            }
            public AnimationClip Clip(string n) { var c = _own.FirstOrDefault(x => x.name == n || x.name.EndsWith("|" + n)); return c != null ? c : Human(n); }
            public Act Play(string n, float speed = 1f, float start = 0f, float fade = 0.2f, bool loop = true)
            {
                var c = Clip(n); _k = 1 - _k; if (_p[_k].IsValid()) { _g.Disconnect(_mix, _k); _p[_k].Destroy(); }
                _p[_k] = AnimationClipPlayable.Create(_g, c); _p[_k].SetApplyFootIK(false); _p[_k].SetTime(start); _p[_k].SetSpeed(0); _g.Connect(_p[_k], 0, _mix, _k); _c[_k] = c; _loop[_k] = loop; _speed = speed; _fade = fade; _w = fade <= 0f || !_p[1 - _k].IsValid() ? 1f : 0f; Weights(); return this;
            }
            void Weights() { _mix.SetInputWeight(_k, _w); _mix.SetInputWeight(1 - _k, _p[1 - _k].IsValid() ? 1f - _w : 0f); }
            public void Tick(float dt)
            {
                if (_w < 1f) { _w = Mathf.Min(1f, _w + dt / Mathf.Max(0.01f, _fade)); Weights(); }
                for (int i = 0; i < 2; i++) if (_p[i].IsValid()) { double t = _p[i].GetTime() + dt * _speed; float len = _c[i].length; _p[i].SetTime(_loop[i] ? t % len : Math.Min(t, len - 0.001)); }
            }
            public Transform B(HumanBodyBones b) => an.isHuman ? an.GetBoneTransform(b) : null;
            public Transform Find(string n) => go.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name.ToLowerInvariant().Contains(n.ToLowerInvariant()));
            static void Aim(Transform bone, Transform child, Vector3 dir, float w) { var q = Quaternion.FromToRotation(child.position - bone.position, dir) * bone.rotation; bone.rotation = Quaternion.Slerp(bone.rotation, q, w); }
            public void Late()
            {
                if (go == null || !an.isHuman) return;
                var up = B(HumanBodyBones.RightUpperArm); var lo = B(HumanBodyBones.RightLowerArm); var ha = B(HumanBodyBones.RightHand);
                if (raise > 0f) { Aim(up, lo, tr.TransformDirection(raiseDir + new Vector3(0.28f, 0f, 0.1f)), raise); Aim(lo, ha, tr.TransformDirection(raiseDir), raise); }
                if (sword != null)
                {
                    var idx = B(HumanBodyBones.RightIndexProximal); var lit = B(HumanBodyBones.RightLittleProximal); var mid = B(HumanBodyBones.RightMiddleProximal);
                    Vector3 palm = mid != null ? Vector3.Lerp(ha.position, mid.position, 0.8f) : ha.position; Vector3 dir = idx != null && lit != null ? (idx.position - lit.position).normalized : tr.forward;
                    if (blade.HasValue) dir = Vector3.Slerp(dir, tr.TransformDirection(blade.Value).normalized, 1f); if (raise > 0f) dir = Vector3.Slerp(dir, tr.TransformDirection(raiseDir).normalized, raise);
                    sword.SetPositionAndRotation(palm, Quaternion.LookRotation(dir, Vector3.Cross(dir, tr.right).sqrMagnitude > 0.01f ? Vector3.Cross(dir, tr.right) : tr.forward));
                    foreach (HumanBodyBones f in Fingers) { var b = B(f); if (b != null && b.childCount > 0) { } }
                }
            }
            static readonly HumanBodyBones[] Fingers = { };
            public void Kill() { if (_g.IsValid()) _g.Destroy(); }
        }

        void GiveSword(Act a, float scale = 0.95f)
        {
            if (_swordSource == null) throw new Exception("no sword"); var s = Instantiate(_swordSource.gameObject, a.tr).transform; s.gameObject.SetActive(true); s.localScale = Vector3.one * scale;
            foreach (var r in s.GetComponentsInChildren<Renderer>(true)) r.enabled = !(r is TrailRenderer); foreach (var p in s.GetComponentsInChildren<ParticleSystem>(true)) p.gameObject.SetActive(false); a.sword = s;
        }

        void OnDestroy() { foreach (var a in Acts) a.Kill(); Acts.Clear(); Time.captureFramerate = 0; if (_rt != null) _rt.Release(); }
    }
}
#endif
