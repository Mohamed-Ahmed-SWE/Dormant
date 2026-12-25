using System.Collections;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Player;
using Dormant.UI;
using Dormant.World;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant
{
    /// <summary>
    /// One per gameplay scene. Spawns the player at the right point, counts play time,
    /// handles death / falling, auto-saves, and owns the pause menu (Esc / Start).
    /// If you press Play directly in this scene, a temporary "Tester" session is created (never saved).
    /// </summary>
    public class GameplayManager : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }
        public static GameplayManager Instance { get; private set; }

        /// <summary>Raised with true when the game pauses for any menu and false when it resumes (HUD hides itself).</summary>
        public static event System.Action<bool> OverlayChanged;

        /// <summary>True while a full-screen menu (inventory, status runes) is open.</summary>
        public bool OverlayOpen => _overlayOwner != null;

        [Header("Area")]
        [SerializeField] string areaName = "The Drowned Chapel";
        [SerializeField] string areaSubtitle = "First Nightmare";
        [SerializeField] string titleScene = "Title";

        [Header("References")]
        [SerializeField] Transform playerSpawn;
        [SerializeField] GameObject player;
        [SerializeField] PlayerHUD hud;

        [Header("Rules")]
        [SerializeField] float killHeight = -15f;
        [SerializeField] float respawnDelay = 1.8f;
        [SerializeField] float autoSaveInterval = 30f;

        Health _health;
        CharacterController _cc;
        ThirdPersonController _tpc;
        StarterAssetsInputs _inputs;
        PlayerInput _playerInput;
        GameObject _pausePanel, _pauseMain, _settingsPanel, _controlsPanel;
        float _saveTimer;
        bool _respawning;
        object _overlayOwner;
        int _overlayClosedFrame = -1;

        void Awake()
        {
            Instance = this;
            IsPaused = false;
            Time.timeScale = 1f;

            if (!GameSession.HasSession)
                GameSession.Begin(new SaveData { slot = -1, playerName = "Tester" });

            if (player == null) player = GameObject.FindGameObjectWithTag("Player");
            if (playerSpawn == null)
            {
                var spawn = GameObject.Find("PlayerSpawn");
                if (spawn != null) playerSpawn = spawn.transform;
            }

            _health = player.GetComponent<Health>();
            _cc = player.GetComponent<CharacterController>();
            _tpc = player.GetComponent<ThirdPersonController>();
            _inputs = player.GetComponent<StarterAssetsInputs>();
            _playerInput = player.GetComponent<PlayerInput>();
            _health.Died += OnPlayerDied;

            if (hud == null) hud = FindAnyObjectByType<PlayerHUD>();
            if (hud != null) hud.Bind(_health, player.GetComponent<PlayerCombat>(), player.GetComponent<PlayerLockOn>());

            BuildPauseMenu();

            // No skybox in the Nightmare: the camera clears to the fog colour so distance fades to black-blue
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
            }
        }

        void Start()
        {
            var data = GameSession.Current;
            data.sceneName = SceneManager.GetActiveScene().name;
            data.areaName = areaName;
            GameSession.SaveNow();

            TeleportPlayerToSpawn();
            if (hud != null && data.slot >= 0)      // the Team Battle arena (slot -1) has its own banner: no story title over it
            {
                hud.ShowAreaTitle(areaName, areaSubtitle);
                if (data.playTimeSeconds < 5f && !Dormant.Story.StoryDirector.WantsStory(SceneManager.GetActiveScene()))
                    hud.ShowRune("[ Your First Nightmare begins. ]", 3.5f);
            }
        }

        void Update()
        {
            bool pausePressed =
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            // Esc closes an open menu first (the menu handles it), so don't also open the pause menu that frame
            bool menuOwnsEsc = _overlayOwner != null || Time.frameCount == _overlayClosedFrame || Dormant.UI.SettingsUI.OwnsEsc;
            if (pausePressed && !menuOwnsEsc) SetPaused(!IsPaused);
            if (IsPaused) return;

            GameSession.Current.playTimeSeconds += Time.unscaledDeltaTime;
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer >= autoSaveInterval)
            {
                _saveTimer = 0f;
                GameSession.SaveNow();
            }

            if (!_respawning && player.transform.position.y < killHeight)
                StartCoroutine(Respawn("You fell into the dark."));
        }

        /// <summary>The story (StoryDirector) sets this: where the player rises after death (its last checkpoint). null = the usual campfire / spawn.</summary>
        public static System.Func<Pose?> RespawnOverride;
        /// <summary>Fired after the player has risen again (health refilled, teleported).</summary>
        public static event System.Action PlayerRespawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStoryHooks() { RespawnOverride = null; PlayerRespawned = null; }

        /// <summary>Team Battle sets this: a dead player waits for the round to end instead of respawning at once.</summary>
        public static bool SuppressRespawn;

        void OnPlayerDied()
        {
            if (SuppressRespawn) return;
            if (!_respawning) StartCoroutine(Respawn("The Nightmare claims you."));
        }

        /// <summary>Team Battle: start-of-round reset (back to the team spawn, full health).</summary>
        public void DuelReset(Vector3 pos, Quaternion rot)
        {
            if (player == null || _cc == null) return;
            _cc.enabled = false;
            player.transform.SetPositionAndRotation(pos, rot);
            _cc.enabled = true;
            _tpc.ResetCameraRotation(rot.eulerAngles.y);
            _health.ResetHealth();
        }

        IEnumerator Respawn(string message)
        {
            _respawning = true;
            if (_tpc != null) _tpc.ControlLocked = true;

            // the cause, without the Spell's brackets (the death screen adds its own title)
            string cause = message.Trim().TrimStart('[').TrimEnd(']').Trim();
            var data = GameSession.Current;
            var campfire = data != null ? Campfire.Find(data.lastCampfire) : null;
            string riseAt = campfire != null ? "the " + campfire.DisplayName : null;
            yield return null;                                                  // let the Nightmare tracker count this death first
            int nightmareDeaths = data != null && !data.firstNightmareCleared && data.nightmare != null ? data.nightmare.deaths : 0;

            yield return Dormant.UI.DeathScreen.Play(cause, riseAt, nightmareDeaths, () =>
            {
                TeleportPlayerToSpawn();
                _health.ResetHealth();
            });

            if (_tpc != null) _tpc.ControlLocked = false;
            _respawning = false;
            PlayerRespawned?.Invoke();
        }

        /// <summary>Respawn at the last campfire rested at, or the level's PlayerSpawn.</summary>
        void TeleportPlayerToSpawn()
        {
            Vector3 pos; Quaternion rot;
            var campfire = Campfire.Find(GameSession.Current.lastCampfire);
            var story = RespawnOverride != null ? RespawnOverride() : null;
            if (story.HasValue) { pos = story.Value.position; rot = story.Value.rotation; }
            else if (campfire != null) { pos = campfire.RespawnPosition; rot = campfire.RespawnRotation; }
            else if (playerSpawn != null) { pos = playerSpawn.position; rot = playerSpawn.rotation; }
            else return;

            _cc.enabled = false;
            player.transform.SetPositionAndRotation(pos, rot);
            _cc.enabled = true;
            _tpc.ResetCameraRotation(rot.eulerAngles.y);
        }

        // ---------- Pause ----------

        public void SetPaused(bool paused) => ApplyPause(paused, showPauseMenu: true);

        /// <summary>Open a full-screen menu that pauses the game. Returns false if another menu is open.</summary>
        public bool TryOpenOverlay(object owner)
        {
            if (_overlayOwner == owner) return true;
            if (_overlayOwner != null || IsPaused || _respawning) return false;
            _overlayOwner = owner;
            ApplyPause(true, showPauseMenu: false);
            return true;
        }

        public void CloseOverlay(object owner)
        {
            if (_overlayOwner != owner) return;
            _overlayOwner = null;
            _overlayClosedFrame = Time.frameCount;
            ApplyPause(false, showPauseMenu: false);
        }

        void ApplyPause(bool paused, bool showPauseMenu)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            _pausePanel.SetActive(paused && showPauseMenu);
            OverlayChanged?.Invoke(paused); // HUD + hotbar hide behind any menu
            if (_pauseMain != null && paused && showPauseMenu) ShowPausePage(_pauseMain);

            if (_playerInput != null)
            {
                if (paused) _playerInput.DeactivateInput();
                else _playerInput.ActivateInput();
            }
            if (_inputs != null)
            {
                _inputs.move = Vector2.zero;
                _inputs.look = Vector2.zero;
                _inputs.jump = false;
                _inputs.sprint = false;
            }

            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        void BuildPauseMenu()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("PauseCanvas", 50);
            canvas.transform.SetParent(transform, false);

            var dim = UIFactory.Panel(canvas.transform, "PauseMenu", UIFactory.A(UIFactory.Void, 0.97f));
            UIFactory.Stretch(UIFactory.Rect(dim.gameObject));
            _pausePanel = dim.gameObject;

            // main page
            _pauseMain = Page(dim.transform, "Main", new Vector2(600, 520));
            Title(_pauseMain.transform, "Paused");
            UIFactory.GameButton(_pauseMain.transform, "Resume", () => SetPaused(false), new Vector2(440, 80));
            UIFactory.GameButton(_pauseMain.transform, "Settings", () =>
            {
                _pausePanel.SetActive(false);
                SettingsUI.Open(() => { if (IsPaused) { _pausePanel.SetActive(true); ShowPausePage(_pauseMain); } });
            }, new Vector2(440, 80));
            UIFactory.GameButton(_pauseMain.transform, "Save & Quit to Title", SaveAndQuit, new Vector2(440, 80));

            // settings page
            _settingsPanel = Page(dim.transform, "Settings", new Vector2(760, 820));
            Title(_settingsPanel.transform, "Settings");
            StepRow(_settingsPanel.transform, "Mouse sensitivity", () => Dormant.Core.GameSettings.Look.ToString("0.0"), d => Dormant.Core.GameSettings.Look += d * 0.1f);
            StepRow(_settingsPanel.transform, "Scope sensitivity", () => Dormant.Core.GameSettings.Scope.ToString("0.0"), d => Dormant.Core.GameSettings.Scope += d * 0.1f);
            StepRow(_settingsPanel.transform, "Invert Y", () => Dormant.Core.GameSettings.InvertY ? "On" : "Off", d => Dormant.Core.GameSettings.InvertY = !Dormant.Core.GameSettings.InvertY);
            UIFactory.GameButton(_settingsPanel.transform, "Controls", () => ShowPausePage(_controlsPanel), new Vector2(440, 80));
            UIFactory.GameButton(_settingsPanel.transform, "Back", () => ShowPausePage(_pauseMain), new Vector2(440, 80));

            // controls page
            _controlsPanel = Page(dim.transform, "Controls", new Vector2(1300, 820));
            Title(_controlsPanel.transform, "Controls");
            var rows = new[]
            {
                ("Move", "WASD  /  Left stick"),
                ("Look", "Mouse  /  Right stick"),
                ("Jump", "Space  /  A"),
                ("Sprint", "Hold Left Ctrl or Shift"),
                ("Dodge", "Tap Left Shift  /  B"),
                ("Dance / Headbutt / Kick", "G  /  H  /  K"),
                ("Attack", "Left mouse  /  X"),
                ("Lock-on", "Middle mouse or Tab  /  R3"),
                ("Aspect power", "Q  /  LB"),
                ("Blink / Vanish", "X  /  Z"),
                ("Flight", "V   (Space up, Ctrl down, click dives)"),
                ("Shadow Blades / Nightfall", "T  /  R"),
                ("Swap weapon", "1  /  D-pad up"),
                ("Use item / next item", "2 / 3  /  D-pad down / right"),
                ("Reload (pistol out)", "R  /  X"),
                ("Interact / rest", "F  /  Y"),
                ("Memories", "I  /  View"),
                ("Status runes", "C"),
                ("Pause", "Esc  /  Start"),
            };
            var sb = new System.Text.StringBuilder();
            foreach (var r in rows) sb.AppendLine($"<color=#A580CA>{r.Item1}</color>\t\t{r.Item2}");
            var left = UIFactory.Label(_controlsPanel.transform, "", 30, TextAnchor.UpperLeft, UIFactory.TextColor);
            UIFactory.Rect(left.gameObject).sizeDelta = new Vector2(1000, 560);
            var names = new System.Text.StringBuilder();
            var keys = new System.Text.StringBuilder();
            foreach (var r in rows) { names.AppendLine(r.Item1); keys.AppendLine(r.Item2); }
            left.text = "";
            var cols = new GameObject("Columns", typeof(RectTransform));
            cols.transform.SetParent(left.transform, false);
            UIFactory.Stretch(UIFactory.Rect(cols));
            var nameCol = UIFactory.Label(cols.transform, names.ToString(), 30, TextAnchor.UpperLeft, UIFactory.RuneColor);
            var nr = UIFactory.Rect(nameCol.gameObject); nr.anchorMin = new Vector2(0f, 0f); nr.anchorMax = new Vector2(0.42f, 1f); nr.offsetMin = nr.offsetMax = Vector2.zero;
            nameCol.lineSpacing = 1.15f;
            var keyCol = UIFactory.Label(cols.transform, keys.ToString(), 30, TextAnchor.UpperLeft, UIFactory.TextColor);
            var kr = UIFactory.Rect(keyCol.gameObject); kr.anchorMin = new Vector2(0.42f, 0f); kr.anchorMax = new Vector2(1f, 1f); kr.offsetMin = kr.offsetMax = Vector2.zero;
            keyCol.lineSpacing = 1.15f;
            UIFactory.GameButton(_controlsPanel.transform, "Back", () => ShowPausePage(_settingsPanel), new Vector2(440, 80));

            ShowPausePage(_pauseMain);
            _pausePanel.SetActive(false);
        }

        /// <summary>One settings line:  Name   [ - ]  value  [ + ]  (the value text refreshes after each click).</summary>
        static void StepRow(Transform parent, string name, System.Func<string> value, System.Action<int> change)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            UIFactory.Rect(row).sizeDelta = new Vector2(700, 64);
            var le = row.AddComponent<LayoutElement>(); le.preferredWidth = 700; le.preferredHeight = 64;
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var label = UIFactory.Label(row.transform, name, 26, TextAnchor.MiddleLeft, UIFactory.MutedText);
            var ll = label.gameObject.AddComponent<LayoutElement>(); ll.preferredWidth = 300; ll.preferredHeight = 60;
            Text val = null;
            UIFactory.GameButton(row.transform, "-", () => { change(-1); val.text = value(); }, new Vector2(64, 60));
            val = UIFactory.Label(row.transform, value(), 28, TextAnchor.MiddleCenter, UIFactory.TextColor);
            var vl = val.gameObject.AddComponent<LayoutElement>(); vl.preferredWidth = 180; vl.preferredHeight = 60;
            UIFactory.GameButton(row.transform, "+", () => { change(1); val.text = value(); }, new Vector2(64, 60));
        }

        static GameObject Page(Transform parent, string name, Vector2 size)
        {
            var page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            UIFactory.Place(UIFactory.Rect(page), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UIFactory.VerticalGroup(page, 24, TextAnchor.MiddleCenter);
            return page;
        }

        static void Title(Transform parent, string text)
        {
            var t = UIFactory.Label(parent, text, 64, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Rect(t.gameObject).sizeDelta = new Vector2(600, 100);
        }

        void ShowPausePage(GameObject page)
        {
            _pauseMain.SetActive(page == _pauseMain);
            _settingsPanel.SetActive(page == _settingsPanel);
            _controlsPanel.SetActive(page == _controlsPanel);
        }

        void SaveAndQuit()
        {
            GameSession.SaveNow();
            IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(titleScene);
        }

        void OnApplicationQuit() => GameSession.SaveNow();

        void OnDestroy()
        {
            if (_health != null) _health.Died -= OnPlayerDied;
            IsPaused = false;
            if (Instance == this) Instance = null;
        }
    }
}
