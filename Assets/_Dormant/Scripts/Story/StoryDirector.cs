using System;
using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Core;
using Dormant.World;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Dormant.Story
{
    /// <summary>
    /// Runs the First Nightmare as a story: a list of beats (StoryScript) played one after another, each a coroutine
    /// that sets its objective, spawns what it needs, talks, waits for the player and records Fate.
    ///
    /// Checkpoints: a beat marked as one saves the story's flags + Fate (StoryFlags.TakeCheckpoint). Dying rolls both back
    /// and replays from that beat; quitting and continuing resumes there too. Runs only in the Nightmare scene while the
    /// save has not been appraised; it replaces ObjectiveTracker's chapter one there.
    ///
    /// Debug (editor / development builds): F8 = skip to the next beat, Shift+F8 = back one beat.
    /// From execute_code: StoryDirector.Instance.Jump("a4-rockfall").
    /// </summary>
    public sealed class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Instance { get; private set; }
        public static bool Active => Instance != null;

        /// <summary>True when this scene should run the story (the Nightmare, not yet appraised).</summary>
        public static bool WantsStory(Scene s)
        {
            var data = GameSession.Current;
            if (s.name != NightmareTracker.NightmareScene) return false;
            return data == null || !data.firstNightmareCleared;     // no session yet = playing the scene from the editor
        }

        /// <summary>Domain reload is off in this project: statics survive between Play sessions, so clear them first.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // The editor can retain a cleared temporary run when domain reload is disabled.
#if UNITY_EDITOR
            if (GameSession.Current != null && GameSession.Current.slot < 0) GameSession.End();
#endif
            Instance = null;
            BeatReset = null;
            BeatStarted = null;
            GameplayManager.RespawnOverride = null;
            StoryUI.ResetStatics();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (Instance != null || !WantsStory(s)) return;
            var go = new GameObject("StoryDirector");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StoryDirector>();
        }

        // ------------------------------------------------------------------ beats
        public sealed class Beat
        {
            public string id;
            public int act;
            public string objective;
            public bool checkpoint;
            public string spawn;                 // StoryPoints name to put the player on when (re)starting here
            public Func<IEnumerator> run;
        }

        readonly List<Beat> _beats = new List<Beat>();
        readonly List<UnityEngine.Object> _tracked = new List<UnityEngine.Object>();
        int _cur = -1, _checkpointIdx;
        Coroutine _co;

        public string CurrentBeat => _cur >= 0 && _cur < _beats.Count ? _beats[_cur].id : "";
        public int CurrentAct => _cur >= 0 && _cur < _beats.Count ? _beats[_cur].act : 0;
        public IReadOnlyList<Beat> Beats => _beats;

        // ------------------------------------------------------------------ the player
        public Transform Player { get; private set; }
        public Health PlayerHealth { get; private set; }
        public ThirdPersonController Tpc { get; private set; }
        public CharacterController PlayerCc { get; private set; }

        void Awake()
        {
            Instance = this;
            GameplayManager.RespawnOverride = CheckpointPose;
            GameplayManager.PlayerRespawned += OnRespawned;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (GameplayManager.RespawnOverride == (Func<Pose?>)CheckpointPose) GameplayManager.RespawnOverride = null;
            GameplayManager.PlayerRespawned -= OnRespawned;
        }

        IEnumerator Start()
        {
            yield return null;                          // let GameplayManager / NightmareTracker set up first
            var inv = FindAnyObjectByType<Dormant.Player.PlayerInventory>();
            Player = inv != null ? inv.transform : GameObject.FindWithTag("Player").transform;
            PlayerHealth = Player.GetComponent<Health>();
            Tpc = Player.GetComponent<ThirdPersonController>();
            PlayerCc = Player.GetComponent<CharacterController>();
            var _ = StoryUI.I;
            gameObject.AddComponent<StoryInteractor>();
            PlayerSlaveVisual.Attach(Player);

            StoryScript.Build(this, _beats);
            gameObject.AddComponent<CitadelAdmin>();

            string cp = StoryFlags.Checkpoint;
            if (!string.IsNullOrEmpty(cp) && IndexOf(cp) < 0)
                cp = cp.StartsWith("a1-") ? "a1-march" : cp.StartsWith("a2-") ? "a2-attack" :
                     cp.StartsWith("a3-") ? "a3-refuge" : "a7-king";
            int idx = string.IsNullOrEmpty(cp) ? 0 : Mathf.Max(0, IndexOf(cp));
            if (idx > 0) StoryFlags.RestoreCheckpoint();
            RunFrom(idx, true);
        }

        public void Add(Beat b) => _beats.Add(b);

        int IndexOf(string id) => _beats.FindIndex(b => b.id == id);

        // ------------------------------------------------------------------ flow
        void RunFrom(int index, bool teleport)
        {
            StopAllCoroutines();
            if (PlayerHealth) PlayerHealth.Died -= StoryScript.KingDeath;
            // Player survives a jump or retry, but its noose and bell callbacks belong to the old cast.
            if (Player)
                foreach (var prompt in Player.GetComponents<StoryInteractable>())
                {
                    prompt.enabled = false;
                    Destroy(prompt);
                }
            ClearTracked();
            StoryUI.ClearLines();
            StoryUI.CancelChoice();
            StoryUI.SetEye(0);
            StoryUI.Meter("", -1f);
            StoryUI.BossBar("", -1f);
            StoryGuide.Hide();
            if (Application.isEditor) StoryAutoPilot.Path.Clear();
            StoryInteractor.Blocked = false;
            Goal = null;
            ControlHeld = false;
            if (Tpc != null) { Tpc.ControlLocked = false; Tpc.ForcedHorizontalVelocity = Vector3.zero; }
            BeatReset?.Invoke();
            _co = StartCoroutine(Run(Mathf.Clamp(index, 0, _beats.Count - 1), teleport));
        }

        /// <summary>Fired whenever the story (re)starts a beat sequence: systems drop any temporary state.</summary>
        public static event Action BeatReset;
        /// <summary>Fired when a beat begins (id).</summary>
        public static event Action<string> BeatStarted;

        IEnumerator Run(int from, bool teleport)
        {
            yield return null;          // let ClearTracked's Destroy calls land, so beats see the old cast as gone
            for (int i = from; i < _beats.Count; i++)
            {
                if (i > from)
                {
                    ClearTracked();
                    yield return null;
                }
                _cur = i;
                var inventory = Player.GetComponent<Dormant.Player.PlayerInventory>();
                if (inventory && inventory.Data != null)
                {
                    const string blade = "novice_blade";
                    if (!inventory.Owns(blade)) inventory.AddMemory(blade, false);
                    if (!inventory.HasWeapon) inventory.Equip(blade);
                    if (inventory.GunDrawn) inventory.SwapWeapon();
                    if (inventory.HasWeapon) StoryFlags.Set("sword");
                }
                var b = _beats[i];
                if (b.checkpoint)
                {
                    _checkpointIdx = i;
                    StoryFlags.TakeCheckpoint(b.id);
                }
                if (i == from && teleport && !string.IsNullOrEmpty(b.spawn)) TeleportTo(b.spawn);
                PlayerHealth.SetInvulnerable(1.5f);
                StoryUI.SetObjective(b.objective);
                BeatStarted?.Invoke(b.id);
                if (b.run != null) yield return b.run();
            }
            _co = null;
        }

        /// <summary>Restart from a beat (debug / testing). Flags are kept as they are now.</summary>
        public void Jump(string beatId)
        {
            int i = IndexOf(beatId);
            if (i < 0) { Debug.LogWarning("[Story] No beat " + beatId); return; }
            RunFrom(i, true);
        }

        public void CreatureHit(int damage, GameObject source)
        {
            if (!PlayerHealth || PlayerHealth.IsDead || Time.timeScale <= 0f) return;
            if (PlayerHealth.TakeDamage(Mathf.Min(2,damage),source))
                PlayerHealth.SetInvulnerable(.7f);
        }

        void OnRespawned()
        {
            int deaths = StoryFlags.Get("king-deaths");
            StoryFlags.RestoreCheckpoint();
            if (CurrentBeat == "a7-king" && deaths > StoryFlags.Get("king-deaths"))
            {
                FateLedger.Penalty(2 * (deaths - StoryFlags.Get("king-deaths")));
                StoryFlags.SetInt("king-deaths", deaths);
            }
            RunFrom(_checkpointIdx, true);
        }

        Pose? CheckpointPose()
        {
            if (_checkpointIdx < 0 || _checkpointIdx >= _beats.Count) return null;
            string spawn = _beats[_checkpointIdx].spawn;
            if (string.IsNullOrEmpty(spawn) || !StoryPoints.Has(spawn)) return null;
            var p = StoryPoints.Get(spawn);
            return new Pose(p.pos + Vector3.up * 0.1f, Quaternion.Euler(0f, p.yaw, 0f));
        }

        float _ahead;

        /// <summary>
        /// The mountain is open: a player can climb past the place where the story is waiting. When he really stands on the summit (or the terrace below it),
        /// the story comes to him, so the King is always there.
        /// </summary>
        void CatchUp()
        {
            if (_co == null || _cur < 1 || ControlHeld || Player == null || PlayerHealth.IsDead || StoryUI.ChoiceOpen || Time.timeScale <= 0f) { _ahead = 0f; return; }
            string there = null;
            if (_cur < IndexOf("a7-king") && At("HallCentre", 17f)) there = "a7-king";
            else if (_cur < IndexOf("a3-refuge") && At("CaveInside", 2.6f)) there = "a3-refuge";
            if (there == null) { _ahead = 0f; return; }
            _ahead += Time.deltaTime; if (_ahead < 0.6f) return;
            _ahead = 0f;
            Debug.Log("[Story] The player is ahead of the story (" + CurrentBeat + "): continuing at " + there);
            StoryFlags.Set("unchained");
            RunFrom(IndexOf(there), false);
        }
        bool At(string point, float radius) { if (FlatDistance(StoryPoints.Get(point).pos) > radius) return false; return Mathf.Abs(Player.position.y - StoryPoints.Pos(point).y) < 6f; }

        void Update()
        {
            CatchUp();
            if (!(Application.isEditor || Debug.isDebugBuild)) return;
            var k = Keyboard.current;
            if (k == null || !k.f8Key.wasPressedThisFrame) return;
            int next = k.shiftKey.isPressed ? Mathf.Max(0, _cur - 1) : Mathf.Min(_beats.Count - 1, _cur + 1);
            Debug.Log("[Story] Debug jump to " + _beats[next].id);
            RunFrom(next, true);
        }

        // ------------------------------------------------------------------ helpers for beats
        /// <summary>Keeps an object alive for the current beat sequence; it is destroyed when the story restarts (death / jump).</summary>
        public T Track<T>(T obj) where T : UnityEngine.Object { if (obj != null) _tracked.Add(obj); return obj; }

        void ClearTracked()
        {
            foreach (var o in _tracked) if (o != null) Destroy(o is Component c ? c.gameObject : o);
            _tracked.Clear();
        }

        public void TeleportTo(string point)
        {
            var p = StoryPoints.Get(point);
            Teleport(p.pos, p.yaw);
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            if (Player == null) return;
            if (PlayerCc != null) PlayerCc.enabled = false;
            Player.SetPositionAndRotation(pos + Vector3.up * 0.1f, Quaternion.Euler(0f, yaw, 0f));
            if (PlayerCc != null) PlayerCc.enabled = true;
            if (Tpc != null) Tpc.ResetCameraRotation(yaw);
        }

        /// <summary>Turns the player, and the camera behind him, toward a point - for scripted moments the player must see.</summary>
        public void FaceToward(Vector3 p)
        {
            if (Player == null) return;
            Vector3 d = p - Player.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Player.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Tpc == null) return;
            Tpc.ResetCameraRotation(yaw);
            // tilt the camera down (or up) toward the point too - something far below on a slope is otherwise off-screen
            float pitch = Mathf.Clamp(-Mathf.Atan2(p.y - (Player.position.y + 1.6f), d.magnitude) * Mathf.Rad2Deg, -25f, 55f);
            if (Mathf.Abs(pitch) < 6f) return;
            if (_pitchField == null) _pitchField = Tpc.GetType().GetField("_cinemachineTargetPitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (_pitchField == null || Tpc.CinemachineCameraTarget == null) return;
            _pitchField.SetValue(Tpc, pitch);
            Tpc.CinemachineCameraTarget.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
        static System.Reflection.FieldInfo _pitchField;

        public float FlatDistance(Vector3 p)
        {
            if (Player == null) return float.MaxValue;
            Vector3 d = Player.position - p; d.y = 0f; return d.magnitude;
        }

        public bool Near(string point, float radius) => FlatDistance(StoryPoints.Pos(point)) <= radius;

        /// <summary>Where the story is currently waiting for the player to go (null = nowhere). Used by the waypoint marker and the test pilot.</summary>
        public static Vector3? Goal { get; private set; }

        public IEnumerator WaitNear(string point, float radius)
        {
            yield return WaitNear(StoryPoints.Pos(point), radius);
        }

        public IEnumerator WaitNear(Vector3 p, float radius)
        {
            var prev = Goal;
            Goal = p;
            while (FlatDistance(p) > radius) yield return null;
            Goal = prev;
        }

        public IEnumerator WaitUntil(Func<bool> condition)
        {
            while (!condition()) yield return null;
        }

        /// <summary>True while a beat holds the player still (cutscene moments).</summary>
        public bool ControlHeld { get; private set; }

        public void LockControl(bool locked)
        {
            ControlHeld = locked;
            if (Tpc == null) return;
            Tpc.ControlLocked = locked;
            Tpc.ForcedHorizontalVelocity = Vector3.zero;
        }
    }
}
