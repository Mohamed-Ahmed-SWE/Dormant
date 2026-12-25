using System;
using System.IO;
using System.Linq;
using System.Reflection;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Developer tool (Editor only): lets an assistant drive this Unity Editor through a local text file, so it can open a scene,
    /// press Play, move the player, take screenshots and read errors without anyone clicking.
    /// Reads Temp/ClaudeBridge/cmd.txt (one command per line), writes Temp/ClaudeBridge/result.txt and PNG screenshots next to it.
    /// Temp/ is git-ignored. Delete the DevBridge folder to remove the tool. Commands:
    ///   open <scenePath> | play | stop | wait <sec> | menu <Menu/Path> | tp x y z | input move x y | input sprint 0|1 | input jump 0|1
    ///   input look x y | invoke Type.Method | shot <name> | camshot <name> [x y z rx ry rz fov] | state | log <text>
    /// </summary>
    [InitializeOnLoad]
    public static class ClaudeBridge
    {
        const string K = "ClaudeBridge.";
        static readonly string Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ClaudeBridge"));
        static string CmdPath => Path.Combine(Dir, "cmd.txt");
        static string ResPath => Path.Combine(Dir, "result.txt");
        static readonly object Lock = new object();
        static bool _running;

        static ClaudeBridge()
        {
            _running = SessionState.GetBool(K + "running", false);
            EditorApplication.update += Tick;
            Application.logMessageReceivedThreaded += OnLog;
        }

        // ---------------------------------------------------------------------------------------------
        static void OnLog(string msg, string stack, LogType type)
        {
            if (!_running) return;
            bool bad = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
            if (!bad && !msg.StartsWith("[Dormant]")) return;
            string first = msg.Split('\n')[0];
            Append((bad ? "LOG-ERR  " : "LOG      ") + first.Substring(0, Math.Min(260, first.Length)));
        }

        static void Append(string line)
        {
            lock (Lock)
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(ResPath, line + "\n");
            }
        }

        // ---------------------------------------------------------------------------------------------
        static double _nextScan;
        static DateTime _lastSeen = DateTime.UtcNow;

        /// <summary>Unity only imports script changes when its window is focused. This asks for a refresh when a script or shader changed on disk.</summary>
        static void Watch()
        {
            if (EditorApplication.timeSinceStartup < _nextScan) return;
            _nextScan = EditorApplication.timeSinceStartup + 2.0;
            if (EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            DateTime newest = _lastSeen;
            foreach (var root in new[] { "_Dormant", "SourceFiles/Scripts" })
            {
                string dir = Path.Combine(Application.dataPath, root);
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f);
                    if (ext != ".cs" && ext != ".shader" && ext != ".hlsl") continue;
                    var t = File.GetLastWriteTimeUtc(f);
                    if (t > newest) newest = t;
                }
            }
            if (newest > _lastSeen) { _lastSeen = newest; AssetDatabase.Refresh(); }
        }

        static void Tick()
        {
            Watch();
            if (!_running)
            {
                if (!File.Exists(CmdPath)) return;
                StartRun();
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.timeSinceStartup < double.Parse(SessionState.GetString(K + "wakeAt", "0"))) return;

            string pending = SessionState.GetString(K + "pendingShot", "");
            if (pending != "")
            {
                double started = double.Parse(SessionState.GetString(K + "shotStart", "0"));
                if (File.Exists(pending) && new FileInfo(pending).Length > 0) { Append("SHOT     " + pending); SessionState.SetString(K + "pendingShot", ""); }
                else if (EditorApplication.timeSinceStartup - started > 6)
                {
                    Append("SHOT     game view did not render in time, using a camera render instead");
                    SessionState.SetString(K + "pendingShot", "");
                    CamShot(Path.GetFileNameWithoutExtension(pending), new string[0]);
                }
                else return;
            }

            if (SessionState.GetBool(K + "waitPlay", false))
            {
                if (EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode) return;
                SessionState.SetBool(K + "waitPlay", false);
            }

            var steps = SessionState.GetString(K + "steps", "").Split('\n');
            int i = SessionState.GetInt(K + "idx", 0);
            if (i >= steps.Length || string.IsNullOrWhiteSpace(steps[i]) && i >= steps.Length - 1) { Finish(); return; }
            SessionState.SetInt(K + "idx", i + 1);
            try { Exec(steps[i].Trim()); }
            catch (Exception e) { Append("EXC      " + steps[i] + " -> " + e.GetType().Name + ": " + e.Message); }
        }

        static void StartRun()
        {
            var lines = File.ReadAllLines(CmdPath).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
            File.Delete(CmdPath);
            lock (Lock) { Directory.CreateDirectory(Dir); File.WriteAllText(ResPath, "BRIDGE STARTED " + DateTime.Now.ToString("HH:mm:ss") + "\n"); }
            _running = true;
            SessionState.SetBool(K + "running", true);
            SessionState.SetString(K + "steps", string.Join("\n", lines));
            SessionState.SetInt(K + "idx", 0);
            SessionState.SetString(K + "wakeAt", "0");
            SessionState.SetString(K + "pendingShot", "");
            SessionState.SetBool(K + "waitPlay", false);
        }

        static void Finish()
        {
            Append("DONE");
            _running = false;
            SessionState.SetBool(K + "running", false);
        }

        // ---------------------------------------------------------------------------------------------
        static void Exec(string line)
        {
            var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = a[0].ToLowerInvariant();
            string rest = line.Length > a[0].Length ? line.Substring(a[0].Length).Trim() : "";
            switch (cmd)
            {
                case "log": Append("NOTE     " + rest); break;
                case "wait": SessionState.SetString(K + "wakeAt", (EditorApplication.timeSinceStartup + F(a, 1)).ToString("R")); break;
                case "open":
                    EditorSceneManager.SaveOpenScenes();
                    EditorSceneManager.OpenScene(rest);
                    Append("OPEN     " + rest);
                    break;
                case "play":
                    if (!EditorApplication.isPlaying)
                    {
                        EditorSceneManager.SaveOpenScenes();
                        EditorApplication.ExecuteMenuItem("Window/General/Game");
                        EditorApplication.isPlaying = true;
                        SessionState.SetBool(K + "waitPlay", true);
                    }
                    Append("PLAY");
                    break;
                case "stop":
                    if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; SessionState.SetBool(K + "waitPlay", true); }
                    Append("STOP");
                    break;
                case "menu":
                    EditorSceneManager.SaveOpenScenes();
                    Append("MENU     " + rest + " -> " + EditorApplication.ExecuteMenuItem(rest));
                    break;
                case "setmat":   // setmat <materialAssetPath> <floatProperty> <value>
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(a[1]);
                    if (m == null) { Append("SETMAT   not found " + a[1]); break; }
                    m.SetFloat(a[2], F(a, 3));
                    EditorUtility.SetDirty(m);
                    Append("SETMAT   " + a[2] + "=" + F(a, 3));
                    break;
                }
                case "tp": Teleport(new Vector3(F(a, 1), F(a, 2), F(a, 3))); break;
                case "input": Input(a); break;
                case "key": PressKey(a.Length > 1 ? a[1] : "", a.Length > 2 ? F(a, 2) : 0.3f); break;   // key <Key enum name, e.g. I, G, H, K, Digit1, Escape> [seconds held]
                case "record": Record(a.Length > 1 ? F(a, 1) : 3f); break;   // report big per-frame bone jumps (pose snaps)
                case "click": Click(a.Length > 1 ? F(a, 1) : 0.15f); break;   // left mouse button (sword swing)
                case "invoke": Invoke(rest); break;
                case "give": { var inv = UnityEngine.Object.FindAnyObjectByType<Dormant.Player.PlayerInventory>(); if (inv != null && a.Length > 1) inv.AddMemory(a[1], false); break; }   // give <memoryId>
                case "state": State(); break;
                case "enemies": Enemies(); break;
                case "shot": Shot(a.Length > 1 ? a[1] : "shot"); break;
                case "camshot": CamShot(a.Length > 1 ? a[1] : "cam", a.Skip(2).ToArray()); break;
                case "pshot": PlayerShot(a.Length > 1 ? a[1] : "pshot", a.Skip(2).ToArray()); break;   // pshot <name> <right> <up> <forward> [fov]: camera placed relative to the player, looking at his chest
                default: Append("UNKNOWN  " + line); break;
            }
        }

        static float F(string[] a, int i) => i < a.Length ? float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture) : 0f;

        // ---------------------------------------------------------------------------------------------
        static void Teleport(Vector3 p)
        {
            var tpc = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
            if (tpc == null) { Append("TP       no player"); return; }
            var cc = tpc.GetComponent<CharacterController>();
            cc.enabled = false;
            tpc.transform.position = p;
            cc.enabled = true;
            Append("TP       " + p);
        }

        static void Input(string[] a)
        {
            var inp = UnityEngine.Object.FindAnyObjectByType<StarterAssetsInputs>();
            if (inp == null) { Append("INPUT    no StarterAssetsInputs (is the game running?)"); return; }
            switch (a.Length > 1 ? a[1] : "")
            {
                case "move": inp.MoveInput(new Vector2(F(a, 2), F(a, 3))); break;
                case "look": inp.LookInput(new Vector2(F(a, 2), F(a, 3))); break;
                case "sprint": inp.SprintInput(F(a, 2) > 0.5f); break;
                case "jump": inp.JumpInput(F(a, 2) > 0.5f); break;
            }
            Append("INPUT    " + string.Join(" ", a.Skip(1)));
        }

        /// <summary>Presses a keyboard key through the Input System (Play mode), releases it after <paramref name="seconds"/>.</summary>
        static void PressKey(string name, float seconds)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) { Append("KEY      no keyboard (is the game running?)"); return; }
            if (!Enum.TryParse(name, true, out UnityEngine.InputSystem.Key key)) { Append("KEY      unknown key " + name); return; }
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
            double until = EditorApplication.timeSinceStartup + Math.Max(0.05f, seconds);
            EditorApplication.CallbackFunction release = null;
            release = () =>
            {
                if (EditorApplication.timeSinceStartup < until) return;
                EditorApplication.update -= release;
                if (UnityEngine.InputSystem.Keyboard.current != null)
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            };
            EditorApplication.update += release;
            Append("KEY      " + key);
        }

        /// <summary>Records the hips / head / feet positions (player space) every frame for a few seconds and reports the biggest per-frame jumps.</summary>
        static void Record(float seconds)
        {
            var player = UnityEngine.Object.FindAnyObjectByType<Dormant.Player.PlayerCombat>();
            var anim = player != null ? player.GetComponent<Animator>() : null;
            if (anim == null || !anim.isHuman) { Append("REC      no player animator"); return; }
            var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.RightHand };
            var tr = bones.Select(b => anim.GetBoneTransform(b)).ToArray();
            var prev = new Vector3[tr.Length];
            bool have = false;
            double end = EditorApplication.timeSinceStartup + seconds, start = EditorApplication.timeSinceStartup;
            string lastState = "";
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                double now = EditorApplication.timeSinceStartup;
                if (now >= end || player == null)
                {
                    EditorApplication.update -= tick;
                    Append("REC      done");
                    return;
                }
                string st = player.CurrentState.ToString();
                var cur = tr.Select(t => player.transform.InverseTransformPoint(t.position)).ToArray();
                if (have)
                {
                    float worst = 0f; int wi = 0;
                    for (int i = 0; i < cur.Length; i++) { float d = (cur[i] - prev[i]).magnitude; if (d > worst) { worst = d; wi = i; } }
                    if (worst > 0.12f || st != lastState)
                        Append($"REC      t={now - start:F2} game={Time.time:F2} scale={Time.timeScale:F2} state={st} jump={worst:F2}m ({bones[wi]}) hips=({cur[0].x:F2},{cur[0].y:F2},{cur[0].z:F2})");
                }
                prev = cur; have = true; lastState = st;
            };
            EditorApplication.update += tick;
            Append("REC      start");
        }

        /// <summary>Presses the left mouse button through the Input System (Play mode) and releases it after a moment.</summary>
        static void Click(float seconds)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) { Append("CLICK    no mouse (is the game running?)"); return; }
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { buttons = 1 });
            double until = EditorApplication.timeSinceStartup + Math.Max(0.05f, seconds);
            EditorApplication.CallbackFunction release = null;
            release = () =>
            {
                if (EditorApplication.timeSinceStartup < until) return;
                EditorApplication.update -= release;
                if (UnityEngine.InputSystem.Mouse.current != null)
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current, new UnityEngine.InputSystem.LowLevel.MouseState());
            };
            EditorApplication.update += release;
            Append("CLICK");
        }

        static void Invoke(string spec)
        {
            var parts = spec.Split('.');
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(asm => { try { return asm.GetTypes(); } catch { return new Type[0]; } })
                .FirstOrDefault(t => t.Name == parts[0]);
            if (type == null) { Append("INVOKE   type not found: " + parts[0]); return; }
            var m = type.GetMethod(parts[1], BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (m == null) { Append("INVOKE   method not found: " + spec); return; }
            object target = m.IsStatic ? null : UnityEngine.Object.FindAnyObjectByType(type);
            if (!m.IsStatic && target == null) { Append("INVOKE   no instance of " + parts[0]); return; }
            m.Invoke(target, null);
            Append("INVOKE   " + spec);
        }

        /// <summary>One line per creature: height above the terrain under it (should be about 0) and whether it stands on something.</summary>
        static void Enemies()
        {
            var terrain = Terrain.activeTerrain;
            var all = UnityEngine.Object.FindObjectsByType<Dormant.Enemies.EnemyBrain>(FindObjectsSortMode.None);
            float worst = 0f;
            foreach (var e in all)
            {
                var p = e.transform.position;
                float ground = terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : float.NaN;
                var cc = e.GetComponent<CharacterController>();
                float above = p.y - ground;
                if (!float.IsNaN(above)) worst = Mathf.Max(worst, Mathf.Abs(above));
                Append($"ENEMY    {e.name,-28} pos=({p.x:F1},{p.y:F2},{p.z:F1}) aboveTerrain={above:F2} grounded={(cc != null && cc.isGrounded)} state={e.State}");
            }
            Append($"ENEMIES  count={all.Length} worstDistanceFromTerrain={worst:F2}");
        }

        static void State()
        {
            var sb = new System.Text.StringBuilder("STATE    scene=" + SceneManager.GetActiveScene().name + " playing=" + EditorApplication.isPlaying);
            var tpc = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
            if (tpc != null)
            {
                var cc = tpc.GetComponent<CharacterController>();
                sb.Append($" player={tpc.transform.position:F2} grounded={tpc.Grounded} speed={cc.velocity.magnitude:F2} move={tpc.MoveSpeed:F2} sprint={tpc.SprintSpeed:F2} jumpH={tpc.JumpHeight:F2}");
            }
            else sb.Append(" player=none");
            if (Camera.main != null) sb.Append($" camFov={Camera.main.fieldOfView:F1}");
            if (EditorApplication.isPlaying) sb.Append($" fps={1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f):F0}");
            Append(sb.ToString());
        }

        static void Shot(string name)
        {
            if (!EditorApplication.isPlaying) { CamShot(name, new string[0]); return; }
            string path = Path.Combine(Dir, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            SessionState.SetString(K + "pendingShot", path);
            SessionState.SetString(K + "shotStart", EditorApplication.timeSinceStartup.ToString("R"));
        }

        /// <summary>Renders a camera to a PNG. With a pose (x y z rx ry rz [fov]) it uses a temporary camera, otherwise the main camera.</summary>
        static void PlayerShot(string name, string[] a)
        {
            var tpc = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
            if (tpc == null) { Append("PSHOT    no player"); return; }
            var t = tpc.transform;
            Vector3 pos = t.position + t.right * F(a, 0) + Vector3.up * F(a, 1) + t.forward * F(a, 2);
            Vector3 rot = Quaternion.LookRotation(t.position + Vector3.up * 1.3f - pos, Vector3.up).eulerAngles;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var args = new[] { pos.x, pos.y, pos.z, rot.x, rot.y, rot.z, a.Length > 3 ? F(a, 3) : 45f }.Select(v => v.ToString("R", inv)).ToArray();
            CamShot(name, args);
        }

        static void CamShot(string name, string[] a)
        {
            Directory.CreateDirectory(Dir);
            var go = new GameObject("ClaudeBridgeCam") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                var src = Camera.main;
                if (a.Length >= 6)
                {
                    go.transform.SetPositionAndRotation(new Vector3(F(a, 0), F(a, 1), F(a, 2)), Quaternion.Euler(F(a, 3), F(a, 4), F(a, 5)));
                    cam.fieldOfView = a.Length >= 7 ? F(a, 6) : 60f;
                    cam.nearClipPlane = 0.3f; cam.farClipPlane = 1200f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = RenderSettings.fogColor;
                }
                else if (src != null)
                {
                    cam.CopyFrom(src);
                    go.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
                }
                cam.cullingMask = ~0;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;

                const int w = 1280, h = 720;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                string path = Path.Combine(Dir, name + ".png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Append("CAMSHOT  " + path);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }

    /// <summary>Lets the Dormant editor tools skip modal dialogs while the bridge is driving the editor.</summary>
    public static class DevFlags
    {
        public static bool Silent => SessionState.GetBool("ClaudeBridge.running", false);

        public static void Info(string title, string message)
        {
            if (Silent) Debug.Log("[Dormant] " + title + ": " + message);
            else EditorUtility.DisplayDialog(title, message, "OK");
        }
    }
}
