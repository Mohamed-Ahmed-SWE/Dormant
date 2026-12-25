using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Enemies;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// The First Nightmare trial. Lives in the Snowy Mountains until the save has been appraised.
    /// Records deaths, time, damage taken, creatures slain and the guardian fight into SaveData.nightmare,
    /// then, when the guardian dies (BossEncounter calls TryBeginAppraisal), grades the run, awakens an Aspect,
    /// shows the Spell's appraisal screen and wakes the player up on the Forgotten Shore as a Sleeper.
    /// Added at runtime: nothing to place in the scene.
    /// </summary>
    public class NightmareTracker : MonoBehaviour
    {
        public const string NightmareScene = "WinterMountain";      // "The Snowy Mountains"
        public const string NightmareAreaName = "The Snowy Mountains";
        public const string WakeScene = "ForgottenShore";

        public static NightmareTracker Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (s, _) => Attach(s);
            Attach(SceneManager.GetActiveScene());
        }

        static void Attach(Scene s)
        {
            if (s.name != NightmareScene || Instance != null) return;
            var data = GameSession.Current;
            if (data == null || data.firstNightmareCleared) return;
            new GameObject("NightmareTracker").AddComponent<NightmareTracker>();
        }

        NightmareRecord Rec
        {
            get
            {
                var data = GameSession.Current;
                if (data.nightmare == null) data.nightmare = new NightmareRecord();
                return data.nightmare;
            }
        }

        Health _player;
        GameObject _boss;
        bool _bossActive, _appraising;
        float _scanTimer;
        readonly HashSet<Health> _tracked = new HashSet<Health>();

        void Awake()
        {
            Instance = this;
            BossEncounter.BossSpawned += OnBossSpawned;
        }

        void Start()
        {
            var inv = FindAnyObjectByType<PlayerInventory>();
            _player = inv != null ? inv.GetComponent<Health>() : null;
            if (_player != null)
            {
                _player.Damaged += OnPlayerDamaged;
                _player.Died += OnPlayerDied;
            }
            ScanEnemies();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            BossEncounter.BossSpawned -= OnBossSpawned;
            if (_player != null)
            {
                _player.Damaged -= OnPlayerDamaged;
                _player.Died -= OnPlayerDied;
            }
        }

        void Update()
        {
            if (_appraising || GameplayManager.IsPaused) return;
            Rec.seconds += Time.deltaTime;
            if (_bossActive) Rec.bossSeconds += Time.deltaTime;

            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0f) { _scanTimer = 0.5f; ScanEnemies(); }
        }

        // ------------------------------------------------------------------
        // Recording
        // ------------------------------------------------------------------

        void OnPlayerDamaged(int amount, GameObject source)
        {
            if (_appraising) return;
            Rec.damageTaken += amount;
            if (_bossActive) { Rec.bossHitsTaken++; Rec.bossDamageTaken += amount; }
        }

        void OnPlayerDied()
        {
            if (_appraising) return;
            Rec.deaths++;
            if (_bossActive) Rec.deathsDuringBoss++;
        }

        void OnBossSpawned(GameObject boss)
        {
            if (boss == null || boss.scene != gameObject.scene) return;
            _boss = boss;
            _bossActive = true;
            Rec.bossStarted = true;
            var h = boss.GetComponent<Health>();
            if (h != null && _tracked.Remove(h)) h.Died -= OnCreatureDied;
        }

        /// <summary>Regular creatures (not the guardian). Counts each one's death once.</summary>
        void ScanEnemies()
        {
            int alive = 0;
            foreach (var brain in LockOnTarget.All)              // wolves, larvae, everything that hunts him
            {
                if (brain == null || brain.gameObject == _boss || brain.GetComponent<EnemyBrain>() == null && brain.GetComponent<Dormant.Story.LarvaBrain>() == null) continue;
                var h = brain.GetComponent<Health>();
                if (h == null || h.IsDead) continue;
                alive++;
                if (_tracked.Add(h)) h.Died += OnCreatureDied;
            }
            Rec.enemiesTotal = Mathf.Max(Rec.enemiesTotal, Rec.kills + alive);
        }

        void OnCreatureDied()
        {
            if (_appraising) return;
            Rec.kills++;
            Rec.enemiesTotal = Mathf.Max(Rec.enemiesTotal, Rec.kills);
        }

        // ------------------------------------------------------------------
        // Relics: every pickup and weapon cache in the Nightmare except the starter blade
        // ------------------------------------------------------------------

        static readonly FieldInfo PickupIdField = typeof(ItemPickup).GetField("pickupId", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static readonly FieldInfo CrateItemField = typeof(GunCrate).GetField("memoryId", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        void CountRelics(out int found, out int total)
        {
            found = total = 0;
            var data = GameSession.Current;
            foreach (var p in FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p.gameObject.scene != gameObject.scene || p.name.StartsWith("StarterBlade")) continue;
                total++;
                string id = PickupIdField != null ? PickupIdField.GetValue(p) as string : null;
                bool got = !string.IsNullOrEmpty(id) ? data.collectedPickups.Contains(id) : !p.gameObject.activeSelf;
                if (got) found++;
            }
            var inv = FindAnyObjectByType<PlayerInventory>();
            foreach (var c in FindObjectsByType<GunCrate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.gameObject.scene != gameObject.scene) continue;
                total++;
                string item = CrateItemField != null ? CrateItemField.GetValue(c) as string : null;
                if (inv != null && !string.IsNullOrEmpty(item) && inv.Owns(item)) found++;
            }
        }

        // ------------------------------------------------------------------
        // Appraisal
        // ------------------------------------------------------------------

        /// <summary>Called by BossEncounter when the Chapel's guardian dies. False if the Nightmare was already appraised.</summary>
        public static bool TryBeginAppraisal()
        {
            if (Instance == null || Instance._appraising) return false;
            Instance.StartCoroutine(Instance.Appraise());
            return true;
        }

        IEnumerator Appraise()
        {
            _appraising = true;
            _bossActive = false;
            var data = GameSession.Current;
            var rec = Rec;
            rec.bossDefeated = true;

            CountRelics(out int found, out int total);
            var result = NightmareAppraisal.Evaluate(rec, found, total);

            // The Spell's record changes now, so quitting during the screen still keeps the Aspect
            data.firstNightmareCleared = true;
            data.rank = "Sleeper";
            data.aspect = result.aspect.name;
            data.aspectRank = result.aspect.rank;
            data.aspectAbilities = new List<string>(result.aspect.abilities);
            data.flaw = result.aspect.flaw;
            data.appraisalGrade = $"{result.grade} ({result.percent}%)";
            if (!string.IsNullOrEmpty(result.trueName)) data.trueName = result.trueName;
            data.soulShards += result.shardBonus;
            data.sceneName = WakeScene;
            data.areaName = "The Forgotten Shore";
            data.lastCampfire = "Start";
            GameSession.SaveNow();

            var stats = FindAnyObjectByType<PlayerStats>();
            if (stats != null) stats.Recalculate(refillHealth: true);

            // let the guardian finish falling before the world fades
            yield return new WaitForSecondsRealtime(1.8f);
            while (GameplayManager.Instance != null && !GameplayManager.Instance.TryOpenOverlay(this))
                yield return null;

            yield return AppraisalScreen.Play(result, data.playerName);

            if (GameplayManager.Instance != null) GameplayManager.Instance.CloseOverlay(this);
            data.chapter2Entered = true;
            GameSession.SaveNow();
            Time.timeScale = 1f;
            SceneManager.LoadScene(WakeScene);
        }
    }
}
