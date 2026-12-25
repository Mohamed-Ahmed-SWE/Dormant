using System.Collections;
using Dormant.Combat;
using Dormant.Enemies;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant.World
{
    /// <summary>
    /// Every story level ends with a guardian in front of its exit. Walk near the exit and the boss bursts out,
    /// its name and health bar appear at the top, and the exit stays sealed until it dies. Kill it: shards + XP,
    /// the exit opens, and walking into it loads the next chapter (Snowy Mountains -> Forgotten Shore -> ...).
    /// </summary>
    public class BossEncounter : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (s, _) => Attach(s);
            Attach(SceneManager.GetActiveScene());
        }

        static void Attach(Scene s)
        {
            if (s.name == "Title" || s.name.StartsWith("TeamArena")) return;

            var exits = FindObjectsByType<SceneExit>(FindObjectsInactive.Include);
            bool hasSceneExit = false;
            foreach (var exit in exits)
            {
                if (exit.gameObject.scene != s) continue;
                hasSceneExit = true;
                if (exit.GetComponent<BossEncounter>() == null) exit.gameObject.AddComponent<BossEncounter>();
            }

            // The Snowy Mountains (the First Nightmare) has no exit yet: a prototype guardian waits up the road from the Caravan Camp
            if (s.name == NightmareTracker.NightmareScene && !hasSceneExit && !Dormant.Story.StoryDirector.WantsStory(s))
            {
                foreach (var encounter in FindObjectsByType<BossEncounter>(FindObjectsInactive.Include))
                    if (encounter.gameObject.scene == s) return;
                var anchor = new GameObject("NightmareBossEncounter");
                SceneManager.MoveGameObjectToScene(anchor, s);
                anchor.transform.position = SnowyMountainsBossSpot;
                anchor.AddComponent<BossEncounter>();
                return;
            }

            if (s.name == "DarkCity" && !hasSceneExit)
            {
                foreach (var encounter in FindObjectsByType<BossEncounter>(FindObjectsInactive.Include))
                    if (encounter.gameObject.scene == s) return;
                var anchor = new GameObject("Chapter3BossEncounter");
                anchor.transform.position = new Vector3(0f, 0f, 150f);
                anchor.AddComponent<BoxCollider>();
                anchor.AddComponent<BossEncounter>();
                return;
            }

            if (s.name == "ForgottenShore" && !hasSceneExit)
            {
                foreach (var encounter in FindObjectsByType<BossEncounter>(FindObjectsInactive.Include))
                    if (encounter.gameObject.scene == s) return;

                // the wolf and its pack keep the castle gate; what they were guarding lives in the broken courtyard behind it
                var gate = new GameObject("ShoreGateGuard"); gate.transform.position = new Vector3(0f, 36f, 137f);
                var g = gate.AddComponent<BossEncounter>(); g._role = Role.GateHound; g._portcullis = CastlePortcullis.Build(new Vector3(0f, 36f, 143f));
                var keep = new GameObject("ShoreCastleBeast"); keep.transform.position = new Vector3(0f, 36f, 156f);
                keep.AddComponent<BossEncounter>()._role = Role.CastleCrab;
                CastlePortcullis.CampBeforeTheGate(new Vector3(9f, 60f, 120f));
            }
        }

        /// <summary>Where the prototype guardian appears in the Snowy Mountains: about 25 m up the Mountain Road from the camp.
        /// Move it by changing this one value.</summary>
        public static readonly Vector3 SnowyMountainsBossSpot = new Vector3(0f, 1f, -62f);

        /// <summary>Fired the moment a guardian is created (NightmareTracker uses it to judge the boss fight).</summary>
        public static event System.Action<GameObject> BossSpawned;
        /// <summary>For bosses that are not spawned by an encounter (the story's Mountain King).</summary>
        public static void NotifyBossSpawned(GameObject boss) => BossSpawned?.Invoke(boss);

        /// <summary>Fired when any guardian dies (the Slave glimpse at the end of the Dark City listens to it).</summary>
        public static event System.Action BossDefeated;

        enum Role { Default, GateHound, CastleCrab }
        const string HoundFlag = "shore-hound-slain";
        /// <summary>True once the wolf at the castle gate has fallen (kept in the save).</summary>
        public static bool GateOpen => Dormant.Story.StoryFlags.Has(HoundFlag);
        Role _role;
        CastlePortcullis _portcullis;
        float TriggerRange => _role == Role.CastleCrab ? 11f : 16f;
        BoxCollider _gate;
        Transform _player;
        Health _boss;
        bool _started, _done;
        Image _barFill;
        GameObject _barRoot;
        Light _seal;

        void Start()
        {
            _gate = GetComponent<BoxCollider>();
            if (_gate != null) _gate.enabled = false;                // sealed until the guardian falls
            var inv = FindAnyObjectByType<PlayerInventory>();
            _player = inv != null ? inv.transform : null;
            _seal = new GameObject("BossSeal").AddComponent<Light>();
            _seal.transform.SetParent(transform, false);
            _seal.transform.localPosition = Vector3.up * 1.5f;
            _seal.type = LightType.Point; _seal.range = 8f; _seal.intensity = 2.5f;
            _seal.color = new Color(0.8f, 0.2f, 0.15f);
        }

        void Update()
        {
            if (_done || _player == null) return;
            if (!_started && _role == Role.GateHound && GateOpen) { _started = _done = true; if (_portcullis != null) _portcullis.Open(true); return; }
            if (!_started && (_role != Role.CastleCrab || GateOpen) && Vector3.Distance(_player.position, transform.position) < TriggerRange) StartCoroutine(Begin());
            if (_boss != null && _barFill != null)
                UIFactory.Rect(_barFill.gameObject).anchorMax = new Vector2(Mathf.Clamp01(_boss.Current / (float)Mathf.Max(1, _boss.Max)), 1f);
        }

        bool IsDarkCity => SceneManager.GetActiveScene().name == "DarkCity";

        bool IsChapterOne => SceneManager.GetActiveScene().name == NightmareTracker.NightmareScene ||
                             SceneManager.GetActiveScene().name == "DrownedChapel";   // the old grey-box, kept for testing

        // placeholder boss name: "Pale Warden" is now the regular giant mob of the Snowy Mountains
        string BossName() => IsDarkCity ? "THE BOUND SOVEREIGN" : IsChapterOne ? "THE MOUNTAIN KING" : _role == Role.CastleCrab ? "THE DROWNED CARAPACE" : "THE TIDE-BOUND HOUND";

        IEnumerator Begin()
        {
            _started = true;
            // the guardian climbs out between the player and the exit, already facing them
            Vector3 toPlayer = _player.position - transform.position; toPlayer.y = 0f;
            Vector3 pos = transform.position + toPlayer.normalized * Mathf.Min(6f, toPlayer.magnitude * 0.5f);
            if (_role == Role.CastleCrab) pos = transform.position + Vector3.forward * 4f;      // it comes from under the keep, not out of the player's back
            if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out var floor, 20f, ~0, QueryTriggerInteraction.Ignore)) pos = floor.point;
            float yaw = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer.normalized).eulerAngles.y : 0f;
            var type = IsDarkCity ? EnemyType.PaleWarden : IsChapterOne ? EnemyType.CarapaceScavenger : _role == Role.CastleCrab ? EnemyType.Fragment : EnemyType.BellHound;
            // Chapter 1's guardian is the Mountain King (rigged four-armed model); falls back to the old model if the prefab is missing
            if (IsChapterOne && Resources.Load<GameObject>("Enemies/MountainKing") != null) CreatureVisuals.ModelOverride = "MountainKing";
            var go = CreatureVisuals.CreateEnemy(type, EnemyRank.Awakened, pos, yaw, 3f, null);
            CreatureVisuals.ModelOverride = null;
            go.name = BossName();
            // the follow camera avoids the Default layer: a huge boss stepping behind the player used to slam it into his back
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) if (col.gameObject.layer == 0) col.gameObject.layer = 1;   // TransparentFX
            BossSpawned?.Invoke(go);
            var brain = go.GetComponent<EnemyBrain>();
            yield return null; yield return null;                           // let the brain apply its preset first
            if (brain != null && IsDarkCity)
            {
                // a huge armoured creature, cracked with purple light: the power of the Slave is bound inside it
                brain.ConfigureForBoss(3, 1.6f, 1.9f, 0.7f);
                BoundSovereignLook.Apply(go);
            }
            else if (brain != null && _role == Role.CastleCrab)
            {
                brain.ConfigureForBoss(2, 1f, 1.3f, 0.9f);
                var crab = go.GetComponent<FragmentBrain>(); if (crab != null) { crab.Boss = true; crab.Wake(); }
                Dormant.Audio.GameAudio.PlayAt("Roar_0", pos, 1f, 120f, 0.75f); CameraShake.Shake(0.3f, 1f);
                // the drowned who lived round it are crushed as it rises: from here on it is only him and it
                foreach (var lesser in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                    if (lesser != brain && Vector3.Distance(lesser.transform.position, transform.position) < 20f && lesser.GetComponent<Health>() is Health lh && !lh.IsDead) lh.TakeDamage(99999, null);
            }
            else if (brain != null)
                // the boss now really gets Scavenger stats (70 hp, 2 dmg) instead of the Acolyte defaults it used to get by mistake;
                // multipliers lowered so it plays like before (~140 hp, 2 dmg per hit)
                brain.ConfigureForBoss(IsChapterOne ? 2 : 8, IsChapterOne ? 1f : 1.5f,
                    IsChapterOne ? 1.55f : 1.9f, IsChapterOne ? 0.35f : 0.8f);
            // the hero has his shadow now: a guardian must outlast a round of every art
            if (brain != null && !IsChapterOne) brain.SetHealth(IsDarkCity ? 2200 : _role == Role.CastleCrab ? 1800 : 1100);
            _boss = go.GetComponent<Health>();
            if (_role == Role.GateHound)
            {
                Dormant.Audio.GameAudio.PlayAt("Howl", pos, 1f, 120f, 0.85f);
                if (brain != null) brain.Provoke(_player.gameObject);
                StartCoroutine(Pack(pos));
            }
            var hud = FindAnyObjectByType<PlayerHUD>();
            if (hud != null) hud.ShowAreaTitle(BossName(), IsDarkCity ? "Guardian of the Dark City" : IsChapterOne ? "King of the Snowy Mountains" : _role == Role.CastleCrab ? "It made the broken castle its shell" : "Warden of the Castle Gate");
            Dormant.Audio.SceneAudioDirector.PlayImpact(pos);
            BuildBar();
            if (_boss != null) _boss.Died += OnBossDied;
        }

        /// <summary>Its wolves: two at once, and two more when it is half dead.</summary>
        IEnumerator Pack(Vector3 at)
        {
            for (int wave = 0; wave < 2; wave++)
            {
                while (wave == 1 && _boss != null && !_boss.IsDead && _boss.Current > _boss.Max / 2) yield return null;
                if (_boss == null || _boss.IsDead) yield break;
                if (wave == 1) Dormant.Audio.GameAudio.PlayAt("Howl", _boss.transform.position, 1f, 120f);
                foreach (float x in new[] { -11f, 11f })
                {
                    Vector3 p = new Vector3(at.x + x, at.y + 10f, at.z - 2f);
                    if (Physics.Raycast(p, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
                    var w = CreatureVisuals.CreateEnemy(EnemyType.BellHound, EnemyRank.Normal, p, 180f, 3f, null);
                    if (_player != null) w.GetComponent<EnemyBrain>().Provoke(_player.gameObject);
                }
                yield return new WaitForSeconds(1f);
            }
        }

        void BuildBar()
        {
            var canvas = UIFactory.CreateCanvas("BossBar", 25);
            _barRoot = canvas.gameObject;
            var title = UIFactory.DisplayLabel(canvas.transform, BossName(), 30, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Place(UIFactory.Rect(title.gameObject), new Vector2(1f, 1f), new Vector2(-24f, -48f), new Vector2(600f, 40f));
            var bg = UIFactory.Panel(canvas.transform, "BarBg", UIFactory.A(UIFactory.Void, 0.92f));
            UIFactory.Place(UIFactory.Rect(bg.gameObject), new Vector2(1f, 1f), new Vector2(-24f, -88f), new Vector2(600f, 16f));
            var o = bg.gameObject.AddComponent<Outline>(); o.effectColor = UIStyle.GoldA(0.5f);
            _barFill = UIFactory.Panel(bg.transform, "Fill", new Color(0.78f, 0.2f, 0.16f, 1f));
            var r = UIFactory.Stretch(UIFactory.Rect(_barFill.gameObject));
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(2f, 2f); r.offsetMax = new Vector2(-2f, -2f);
        }

        void OnBossDied()
        {
            _done = true;
            if (_role == Role.GateHound) { Dormant.Story.StoryFlags.Set(HoundFlag); Dormant.Core.GameSession.SaveNow(); }
            BossDefeated?.Invoke();
            if (_barRoot != null) Destroy(_barRoot, 1.5f);
            if (_gate != null) _gate.enabled = true;                         // the way on is open
            if (_seal != null) _seal.color = new Color(0.55f, 0.75f, 1f);
            bool chapterOne = IsChapterOne;
            if (chapterOne && Dormant.Core.GameSession.Current != null)
            {
                var data = Dormant.Core.GameSession.Current;
                data.chapter1Completed = true;
                data.chapter2Unlocked = true;
                if (!data.chapter1RewardGranted)
                {
                    data.chapter1RewardGranted = true;
                    data.soulShards += 100;
                }
                Dormant.Core.GameSession.SaveNow();
            }
            // First time through: the First Nightmare ends with the Spell's appraisal, which then wakes the player on the Shore
            if (chapterOne && NightmareTracker.TryBeginAppraisal()) return;

            var hud = FindAnyObjectByType<PlayerHUD>();
            if (chapterOne)
            {
                const string victoryMessage = "[ Chapter 1 Complete. Chapter 2 Unlocked. +100 Soul Shards. ]";
                if (hud != null) hud.ShowRune(victoryMessage, 4f);

                var exit = GetComponent<SceneExit>();
                if (exit != null && exit.LoadAfterBossDefeated("Chapter 1 Complete. The Forgotten Shore awaits."))
                    return;

                StartCoroutine(LoadChapterTwoAfterVictory());
                return;
            }

            if (_role == Role.GateHound)
            {
                if (_portcullis != null) _portcullis.Open(false);
                if (hud != null) hud.ShowRune("[ The Tide-Bound Hound has fallen. The castle gate rises. ]", 5f);
                return;
            }
            if (hud != null) hud.ShowRune(IsDarkCity ? "[ The Bound Sovereign has fallen. The dark power escapes. ]" : "[ The Drowned Carapace has fallen. The way to the Dark City opens. ]", 5f);
            if (!IsDarkCity) StartCoroutine(LoadDarkCityAfterVictory());          // Chapter 2 ends -> Chapter 3, the Dark City
        }

        IEnumerator LoadDarkCityAfterVictory()
        {
            yield return new WaitForSecondsRealtime(6f);
            if (Dormant.Core.GameSession.Current != null)
            {
                Dormant.Core.GameSession.Current.sceneName = "DarkCity";
                Dormant.Core.GameSession.SaveNow();
            }
            SceneManager.LoadScene("DarkCity");
        }

        IEnumerator LoadChapterTwoAfterVictory()
        {
            yield return new WaitForSecondsRealtime(2f);
            if (Dormant.Core.GameSession.Current != null)
            {
                Dormant.Core.GameSession.Current.sceneName = "ForgottenShore";
                Dormant.Core.GameSession.Current.chapter2Entered = true;
                Dormant.Core.GameSession.SaveNow();
            }
            SceneManager.LoadScene("ForgottenShore");
        }
    }
}
