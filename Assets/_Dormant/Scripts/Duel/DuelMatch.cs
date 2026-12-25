using System.Collections;
using System.Collections.Generic;
using System.Text;
using Dormant.Combat;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.Duel
{
    /// <summary>
    /// Team Deathmatch: White against Black on a timer. Nobody stays dead - a fighter who falls disappears and comes back a few
    /// seconds later somewhere safe near where they died, with a fresh life, until the clock runs out. Every kill scores for the
    /// killer's team; the team with more kills when time is up wins, and the top fighter is named.
    /// Every fighter is a "combatant": the local player, a bot standing in for a human, or (in the LAN mode) a remote player.
    /// The host's lobby sets <see cref="MatchSeconds"/> and <see cref="KillLimit"/>.
    /// </summary>
    public sealed class DuelMatch : MonoBehaviour
    {
        public enum Phase { Waiting, Countdown, Live, MatchOver }

        public sealed class Combatant
        {
            public string name;
            public TeamSide side;
            public Transform t;
            public Health h;
            public TeamActor bot;
            public bool isPlayer;
            public int peerId = -1;                 // LAN: the player this fighter is (the local player's own id, or a puppet's owner)
            public bool IsRemote => bot != null && bot.IsRemote;
            public int kills, deaths;
            public int lives = StartLives, xp;
            public bool Out => false;   // arena: no lives, everyone respawns until the kill target or the timer ends the match
            public int Level => 1 + xp / XpPerLevel;
            public float hp = 100f;
            public float respawnAt;
            public Vector3 spawnPos;
            public Quaternion spawnRot;
            public Vector3 lastDeathPos;
            public Combatant lastHitBy;
            public bool Alive => h != null && !h.IsDead;
        }

        public static DuelMatch Instance { get; private set; }
        /// <summary>The host's choice: how long a match lasts, and an optional kill target that ends it early (0 = timer only).</summary>
        public static float MatchSeconds = 300f;
        public static int KillLimit = 60;
        public const float MaxHp = 100f;
        public const int StartLives = 3, XpPerLevel = 500, XpKill = 100, XpCrate = 10;
        public int PlayerLives => _player != null ? Mathf.Max(0, _player.lives) : 0;
        public int PlayerXp => _player != null ? _player.xp : 0;
        public int PlayerLevel => _player != null ? _player.Level : 1;

        /// <summary>Gives the local player XP (kills, crates) and shows a small "+N XP" under the crosshair.</summary>
        public void AddPlayerXp(int amount)
        {
            if (_player == null || amount <= 0) return;
            int before = _player.Level;
            _player.xp += amount;
            _xpPopText = _player.Level > before ? $"LEVEL {_player.Level}" : $"+{amount} XP";
            _xpPopAt = Time.time;
        }

        bool TeamOut(TeamSide side)
        {
            bool any = false;
            foreach (var c in _all) { if (c.side != side) continue; any = true; if (!c.Out) return false; }
            return any;
        }

        public float countdownSeconds = 3f;
        public float respawnSeconds = 3f;
        public float spawnProtection = 2f;
        public float arenaHalf = 27f;

        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public bool IsLive => CurrentPhase == Phase.Live;
        public readonly int[] Score = new int[2];
        public float TimeLeft => Mathf.Max(0f, MatchSeconds - _liveElapsed);
        public float PlayerHp => _player != null ? Mathf.Max(0f, _player.hp) : 0f;

        readonly List<Combatant> _all = new List<Combatant>();
        Combatant _player;
        StarterAssets.ThirdPersonController _tpc;
        PlayerGun _gun;
        bool _lockPlayer;
        float _liveElapsed;

        Text _score, _info, _banner, _sub, _feed, _board, _hpText;
        Image _deathTint;
        readonly List<KeyValuePair<float, string>> _feedLines = new List<KeyValuePair<float, string>>();

        void Awake()
        {
            Instance = this;
            GameplayManager.SuppressRespawn = true;
            BuildUi();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameplayManager.SuppressRespawn = false;
        }

        IEnumerator Start()
        {
            yield return null;
            yield return null;
            Collect();
            while (true)
            {
                Score[0] = Score[1] = 0;
                foreach (var c in _all) { c.kills = 0; c.deaths = 0; c.lives = StartLives; c.xp = 0; }
                yield return CountdownPhase();
                yield return LivePhase();
                yield return MatchOverPhase();
            }
        }

        // ---------------------------------------------------------------------
        // Roster
        // ---------------------------------------------------------------------

        void Collect()
        {
            _all.Clear();
            var combat = FindAnyObjectByType<PlayerCombat>();
            if (combat != null)
            {
                _tpc = combat.GetComponent<StarterAssets.ThirdPersonController>();
                _gun = combat.GetComponent<PlayerGun>();
                _player = new Combatant
                {
                    name = SessionName(), side = MySide(), t = combat.transform, h = combat.GetComponent<Health>(), isPlayer = true,
                    peerId = LanSession.Mode == PlayMode.Lan ? LanSession.MyId : -1,
                    spawnPos = combat.transform.position, spawnRot = combat.transform.rotation,
                };
                _all.Add(_player);
                TeamActor.PaintTeam(combat.gameObject, _player.side, false);   // your body wears your team colour too
            }
            foreach (var bot in FindObjectsByType<TeamActor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                _all.Add(new Combatant
                {
                    name = !string.IsNullOrEmpty(bot.displayName) ? bot.displayName : bot.name.Replace("_", " "),
                    side = bot.side, t = bot.transform, h = bot.Health, bot = bot, peerId = bot.peerId,
                    spawnPos = bot.transform.position, spawnRot = bot.transform.rotation,
                });
            }
            foreach (var c in _all)
            {
                var self = c;
                if (c.h != null) c.h.Died += () => OnDied(self);
            }
        }

        static TeamSide MySide()
        {
            if (LanSession.Mode == PlayMode.None) return TeamSide.White;
            var me = LanSession.Roster.Find(p => p.id == (LanSession.Mode == PlayMode.Lan ? LanSession.MyId : 0));
            return me != null ? me.team : TeamSide.White;
        }

        public Combatant ByPeer(int peer)
        {
            foreach (var c in _all) if (c.peerId == peer && peer >= 0) return c;
            return null;
        }

        /// <summary>Nearest living enemy whether or not it can be seen (bots walk toward it until they see it).</summary>
        public Combatant NearestEnemy(TeamActor from)
        {
            Combatant best = null; float bd = float.MaxValue;
            foreach (var c in _all)
            {
                if (c.side == from.side || !c.Alive || c.t == null) continue;
                float d = (c.t.position - from.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        static string SessionName()
        {
            var s = Dormant.Core.GameSession.Current;
            return s != null && !string.IsNullOrEmpty(s.playerName) ? s.playerName : "You";
        }

        Combatant Find(GameObject source)
        {
            if (source == null) return null;
            foreach (var c in _all)
                if (c.t != null && (source.transform == c.t || source.transform.IsChildOf(c.t) || c.t.IsChildOf(source.transform))) return c;
            return null;
        }

        Combatant Find(Health h)
        {
            foreach (var c in _all) if (c.h == h) return c;
            return null;
        }

        public Combatant NearestVisibleEnemy(TeamActor from, float maxRange)
        {
            Combatant best = null;
            float bestD = maxRange * maxRange;
            Vector3 eye = from.transform.position + Vector3.up * 1.4f;
            foreach (var c in _all)
            {
                if (c.side == from.side || !c.Alive || c.t == null || c.h.IsInvulnerable) continue;
                Vector3 chest = c.t.position + Vector3.up * 1.2f;
                float d = (chest - eye).sqrMagnitude;
                if (d >= bestD) continue;
                Vector3 dir = (chest - eye).normalized;
                if (Physics.Linecast(eye + dir * 0.6f, chest, out var hit, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Health>() != c.h) continue;
                best = c;
                bestD = d;
            }
            return best;
        }

        // ---------------------------------------------------------------------
        // Damage: everyone has 100 HP; the pips shown on the health bar are each a fifth of it.
        // ---------------------------------------------------------------------

        /// <summary>The player's bullet landed on <paramref name="victim"/>. Returns false when nothing was hurt (friendly, dead, shielded, protected).</summary>
        public bool HitFromPlayer(Health victim, float damage, GameObject source, bool headshot)
        {
            var v = Find(victim);
            if (v == null) return victim.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(damage)), source);
            if (_player != null && v.side == _player.side && v != _player) return false;      // no friendly fire
            if (v.IsRemote)
            {
                // a human on another machine: tell them, their own game applies the damage (and reports the kill)
                if (!IsLive || !v.Alive) return false;
                LanNet.Instance?.Send("H|" + v.peerId + "|" + damage.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
                return true;
            }
            return Hurt(v, damage, source);
        }

        /// <summary>LAN: another player's bullet hit me.</summary>
        public void NetHurtLocal(int shooterPeer, float damage)
        {
            if (_player == null) return;
            var shooter = ByPeer(shooterPeer);
            Hurt(_player, damage, shooter != null ? shooter.t.gameObject : null);
        }

        /// <summary>LAN: a kill that happened on another machine. Score it, show it, lay the victim down.</summary>
        public void NetKill(int killerPeer, int victimPeer)
        {
            var victim = ByPeer(victimPeer);
            var killer = ByPeer(killerPeer);
            if (victim == null || victim.isPlayer) return;
            victim.deaths++;
            victim.respawnAt = victim.Out ? float.PositiveInfinity : Time.time + respawnSeconds;
            if (killer != null && killer.side != victim.side)
            {
                killer.kills++; Score[(int)killer.side]++;
                if (killer.isPlayer) AddPlayerXp(XpKill); else killer.xp += XpKill;
            }
            Feed(killer != null ? $"{Colored(killer)}  >  {Colored(victim)}" : $"{Colored(victim)} fell");
            if (victim.bot != null) victim.bot.NetDie();
        }

        public void BotHit(TeamActor shooter, Combatant victim, float damage)
        {
            if (victim != null) Hurt(victim, damage, shooter.gameObject);
        }

        bool Hurt(Combatant v, float damage, GameObject source)
        {
            if (!IsLive || !v.Alive || v.h.IsInvulnerable) return false;
            var attacker = Find(source);
            if (attacker != null && attacker != v) v.lastHitBy = attacker;
            SyncUp(v);
            v.hp -= damage;
            if (v.isPlayer) { _hurtAt = Time.time; _hurtFromValid = attacker != null; if (attacker != null) _hurtFrom = attacker.t.position; }
            int max = v.h.Max;
            int want = v.hp <= 0f ? 0 : Mathf.Max(1, Mathf.CeilToInt(v.hp / MaxHp * max));
            int lose = v.h.Current - want;
            if (lose <= 0) return true;                       // a scratch inside the same pip
            bool landed = v.h.TakeDamage(lose, source);
            if (!landed) v.hp += damage;                      // the shield took it
            return landed;
        }

        /// <summary>Healing from outside (a draught heals pips directly): raise HP to match the pips the body shows.</summary>
        static void SyncUp(Combatant v)
        {
            float floor = (v.h.Current - 1f) / v.h.Max * MaxHp + 1f;
            if (v.Alive && v.hp < floor) v.hp = floor;
        }

        /// <summary>Medic crate / pickup: restores HP (and the pips with it).</summary>
        public void HealPlayer(float amount)
        {
            if (_player == null || !_player.Alive) return;
            _player.hp = Mathf.Min(MaxHp, _player.hp + amount);
            int want = Mathf.CeilToInt(_player.hp / MaxHp * _player.h.Max);
            if (want > _player.h.Current) _player.h.Heal(want - _player.h.Current);
        }

        void OnDied(Combatant c)
        {
            if (CurrentPhase != Phase.Live) return;
            if (c.IsRemote) return;                    // a remote player's death is scored from their "K" message (NetKill)
            c.deaths++;
            c.hp = 0f;
            c.lastDeathPos = c.t.position;
            c.respawnAt = c.Out ? float.PositiveInfinity : Time.time + respawnSeconds;
            var killer = c.lastHitBy;
            if (killer != null && killer.side != c.side)
            {
                killer.kills++; Score[(int)killer.side]++;
                if (killer.isPlayer) AddPlayerXp(XpKill); else killer.xp += XpKill;
            }
            if (c.isPlayer)
            {
                _fallT = 0f;
                _deathAt = Time.time;
            }
            Feed(killer != null ? $"{Colored(killer)}  >  {Colored(c)}" : $"{Colored(c)} fell");
            if (c.isPlayer)
            {
                _lockPlayer = true;
                if (LanSession.Mode == PlayMode.Lan) LanNet.Instance?.Send($"K|{(killer != null ? killer.peerId : -1)}|{c.peerId}");
            }
        }

        static string Colored(Combatant c) =>
            c.side == TeamSide.White ? $"<color=#ffffff>{c.name}</color>" : $"<color=#a99bff>{c.name}</color>";

        // ---------------------------------------------------------------------
        // Respawn: near where the fighter fell, on open ground, away from enemies
        // ---------------------------------------------------------------------

        void Respawn(Combatant c)
        {
            Vector3 pos = PickRespawn(c);
            Vector3 look = Vector3.zero - pos; look.y = 0f;
            var enemy = NearestEnemyTo(c, pos);
            if (enemy != null) { look = enemy.t.position - pos; look.y = 0f; }
            var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : c.spawnRot;
            c.hp = MaxHp;
            c.lastHitBy = null;
            if (c.isPlayer)
            {
                if (GameplayManager.Instance != null) GameplayManager.Instance.DuelReset(pos, rot);
                else c.h.ResetHealth();
                var shield = FindAnyObjectByType<PlayerShield>();
                if (shield != null) shield.ResetForRound();
                if (_gun != null) _gun.RefillAll();
                _lockPlayer = false;
                _fallT = 0f;
                if (_tpc != null) _tpc.ControlLocked = false;
            }
            else if (c.bot != null) c.bot.ResetForRound(pos, rot);
            c.h.SetInvulnerable(spawnProtection);
        }

        Combatant NearestEnemyTo(Combatant c, Vector3 from)
        {
            Combatant best = null; float bd = float.MaxValue;
            foreach (var o in _all)
            {
                if (o.side == c.side || !o.Alive) continue;
                float d = (o.t.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        Vector3 PickRespawn(Combatant c)
        {
            Vector3 around = c.lastDeathPos != Vector3.zero ? c.lastDeathPos : c.spawnPos;
            float y = c.spawnPos.y;
            for (int i = 0; i < 40; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                float rad = Random.Range(7f, 16f);
                var p = new Vector3(around.x + Mathf.Cos(ang) * rad, y, around.z + Mathf.Sin(ang) * rad);
                p.x = Mathf.Clamp(p.x, -arenaHalf, arenaHalf);
                p.z = Mathf.Clamp(p.z, -arenaHalf, arenaHalf);
                if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool nearEnemy = false;
                foreach (var o in _all)
                    if (o.side != c.side && o.Alive && (o.t.position - p).sqrMagnitude < 11f * 11f) { nearEnemy = true; break; }
                if (nearEnemy && i < 35) continue;
                return p;
            }
            return c.spawnPos;
        }

        // ---------------------------------------------------------------------
        // Phases
        // ---------------------------------------------------------------------

        void ResetAll()
        {
            foreach (var c in _all)
            {
                c.hp = MaxHp;
                c.lastHitBy = null;
                c.lastDeathPos = Vector3.zero;
                if (c.isPlayer)
                {
                    if (GameplayManager.Instance != null) GameplayManager.Instance.DuelReset(c.spawnPos, c.spawnRot);
                    else c.h.ResetHealth();
                    var shield = FindAnyObjectByType<PlayerShield>();
                    if (shield != null) shield.ResetForRound();
                    if (_gun != null) _gun.RefillAll();
                }
                else if (c.bot != null) c.bot.ResetForRound(c.spawnPos, c.spawnRot);
            }
        }

        IEnumerator CountdownPhase()
        {
            CurrentPhase = Phase.Countdown;
            _liveElapsed = 0f;
            ResetAll();
            _lockPlayer = true;
            foreach (var c in _all) if (c.h != null) c.h.SetInvulnerable(countdownSeconds + 0.3f);
            for (int i = Mathf.CeilToInt(countdownSeconds); i >= 1; i--)
            {
                SetBanner("TEAM DEATHMATCH", i.ToString());
                yield return new WaitForSeconds(1f);
            }
            SetBanner("FIGHT", "");
            _lockPlayer = false;
            if (_tpc != null) _tpc.ControlLocked = false;
            yield return new WaitForSeconds(0.6f);
            SetBanner("", "");
        }

        IEnumerator LivePhase()
        {
            CurrentPhase = Phase.Live;
            _liveElapsed = 0f;
            while (_liveElapsed < MatchSeconds && !(KillLimit > 0 && (Score[0] >= KillLimit || Score[1] >= KillLimit))
                   && !TeamOut(TeamSide.White) && !TeamOut(TeamSide.Black))
            {
                _liveElapsed += Time.deltaTime;
                foreach (var c in _all)
                    if (!c.Alive && !c.Out && Time.time >= c.respawnAt) Respawn(c);
                yield return null;
            }
        }

        IEnumerator MatchOverPhase()
        {
            CurrentPhase = Phase.MatchOver;
            string winner = TeamOut(TeamSide.Black) && !TeamOut(TeamSide.White) ? "WHITE TEAM WINS"
                          : TeamOut(TeamSide.White) && !TeamOut(TeamSide.Black) ? "BLACK TEAM WINS"
                          : Score[0] == Score[1] ? "DRAW" : Score[0] > Score[1] ? "WHITE TEAM WINS" : "BLACK TEAM WINS";
            Combatant top = null;
            foreach (var c in _all) if (top == null || c.kills > top.kills) top = c;
            string mvp = top != null ? $"\nMost kills: {top.name}  ({top.kills})" : "";
            bool lan = LanSession.Mode == PlayMode.Lan;
            SetBanner(winner, $"{Score[0]}  -  {Score[1]}{mvp}\n" + (lan ? "Press Enter to return to the menu" : "Press Enter to play again"));
            _lockPlayer = true;
            while (Keyboard.current == null || !(Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                yield return null;
            SetBanner("", "");
            if (lan) { LanSession.LeaveToTitle(); while (true) yield return null; }
        }

        /// <summary>For the dev bridge: prints the match state to the console.</summary>
        void DebugDump()
        {
            var sb = new StringBuilder();
            foreach (var c in _all) sb.Append($" {c.name}[{(c.Alive ? "up" : "down")} K{c.kills} D{c.deaths} hp{c.hp:F0}]");
            Debug.Log($"[Duel] phase={CurrentPhase} score={Score[0]}-{Score[1]} left={TimeLeft:F0}s{sb}");
        }

        // ---------------------------------------------------------------------
        // UI
        // ---------------------------------------------------------------------

        void Update()
        {
            if (_lockPlayer && _tpc != null)
            {
                _tpc.ControlLocked = true;
                _tpc.ForcedHorizontalVelocity = Vector3.zero;
            }
            bool deadNow = _player != null && !_player.Alive && CurrentPhase == Phase.Live;
            if (_tpc != null) _tpc.HardLocked = deadNow || (_lockPlayer && CurrentPhase != Phase.Live);
            if (_player != null && _player.t != null)
            {
                var anim = _player.t.GetComponent<Animator>();
                if (anim != null) anim.speed = deadNow && _fallT >= 1f ? 0f : 1f;   // the body stays where it fell
            }
            RefreshHud();
        }

        // death: the body tips over backwards, then the screen fades to black just before the respawn
        float _fallT, _deathAt, _xpPopAt = -10f;
        string _xpPopText = "";
        Text _xpPop;

        // getting hit: ember edge flash + an arrow round the crosshair pointing at the shooter
        float _hurtAt = -10f;
        bool _hurtFromValid;
        Vector3 _hurtFrom;
        Image _hurtFlash;
        RectTransform _hurtArrow;
        Text _hurtArrowText;

        // death: only the visible body tips over (the camera target stays still, so no shaking),
        // it freezes on the floor, and is stood up again on respawn
        readonly List<KeyValuePair<Transform, Quaternion>> _bodyRot = new List<KeyValuePair<Transform, Quaternion>>();
        readonly List<Vector3> _bodyPos = new List<Vector3>();

        void LateUpdate()
        {
            if (_player == null || _player.t == null) return;
            bool dead = !_player.Alive && CurrentPhase == Phase.Live;
            if (!dead)
            {
                if (_bodyRot.Count > 0)
                {
                    for (int i = 0; i < _bodyRot.Count; i++)
                        if (_bodyRot[i].Key != null) { _bodyRot[i].Key.localRotation = _bodyRot[i].Value; _bodyRot[i].Key.localPosition = _bodyPos[i]; }
                    _bodyRot.Clear(); _bodyPos.Clear();
                }
                return;
            }
            if (_bodyRot.Count == 0)
                foreach (Transform child in _player.t)
                {
                    if (child.name.Contains("Camera") || child.GetComponentInChildren<Camera>(true) != null) continue;
                    _bodyRot.Add(new KeyValuePair<Transform, Quaternion>(child, child.localRotation));
                    _bodyPos.Add(child.localPosition);
                }
            // a death fall in three beats (about 1.1 s):
            //  1) 0.00-0.30  the knees give: the body sinks and leans forward a little
            //  2) 0.30-0.85  it topples backwards, slow then fast, like a real weight falling
            //  3) 0.85-1.10  it hits the floor, bounces once and settles
            float t = Time.time - _deathAt;
            float pitch, sink;
            if (t < 0.30f) { float u = t / 0.30f; u = u * u * (3f - 2f * u); pitch = 10f * u; sink = 0.25f * u; }
            else if (t < 0.85f) { float u = (t - 0.30f) / 0.55f; pitch = Mathf.Lerp(10f, -86f, u * u); sink = Mathf.Lerp(0.25f, 0.05f, u); }
            else { float u = Mathf.Clamp01((t - 0.85f) / 0.25f); pitch = -86f + Mathf.Sin(u * Mathf.PI) * 7f * (1f - u); sink = 0.05f; }
            _fallT = t >= 1.1f ? 1f : 0f;                                    // Update freezes the pose once it lies still
            var tilt = Quaternion.Euler(pitch, 0f, 0f);                     // pivot at the feet
            float lift = Mathf.InverseLerp(0f, -86f, pitch) * 0.18f;          // the back rests on the floor, not inside it
            for (int i = 0; i < _bodyRot.Count; i++)
            {
                var tr = _bodyRot[i].Key;
                if (tr == null) continue;
                tr.localRotation = tilt * _bodyRot[i].Value;
                tr.localPosition = tilt * _bodyPos[i] + Vector3.down * sink + Vector3.up * lift;
            }
        }

        void BuildUi()
        {
            var canvas = UIFactory.CreateCanvas("DuelCanvas", 6);
            canvas.transform.SetParent(transform, false);

            var tint = new GameObject("DeathTint", typeof(RectTransform), typeof(Image));
            tint.transform.SetParent(canvas.transform, false);
            UIFactory.Stretch(UIFactory.Rect(tint));
            _deathTint = tint.GetComponent<Image>();
            _deathTint.color = new Color(0.45f, 0f, 0f, 0f);
            _deathTint.raycastTarget = false;

            _score = UIFactory.DisplayLabel(canvas.transform, "", 38, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Place(UIFactory.Rect(_score.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(1000f, 56f));
            AddOutline(_score);

            _info = UIFactory.Label(canvas.transform, "", 18, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(_info.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(1000f, 28f));
            AddOutline(_info);

            _banner = UIFactory.DisplayLabel(canvas.transform, "", 64, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_banner.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1400f, 100f));
            AddOutline(_banner);
            _banner.raycastTarget = false;

            _sub = UIFactory.Label(canvas.transform, "", 28, TextAnchor.UpperCenter, Color.white);
            UIFactory.Place(UIFactory.Rect(_sub.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1400f, 130f));
            AddOutline(_sub);
            _sub.raycastTarget = false;

            _feed = UIFactory.Label(canvas.transform, "", 19, TextAnchor.UpperRight, Color.white);
            UIFactory.Place(UIFactory.Rect(_feed.gameObject), new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(560f, 190f));
            AddOutline(_feed);
            _feed.raycastTarget = false;

            _board = UIFactory.Label(canvas.transform, "", 17, TextAnchor.UpperRight, Color.white);
            UIFactory.Place(UIFactory.Rect(_board.gameObject), new Vector2(1f, 1f), new Vector2(-30f, -240f), new Vector2(360f, 160f));
            AddOutline(_board);
            _board.raycastTarget = false;

            var flash = new GameObject("HurtFlash", typeof(RectTransform), typeof(Image));
            flash.transform.SetParent(canvas.transform, false);
            UIFactory.Stretch(UIFactory.Rect(flash));
            _hurtFlash = flash.GetComponent<Image>();
            _hurtFlash.color = new Color(0.91f, 0.46f, 0.17f, 0f);
            _hurtFlash.raycastTarget = false;
            var pivot = new GameObject("HurtArrowPivot", typeof(RectTransform));
            pivot.transform.SetParent(canvas.transform, false);
            _hurtArrow = UIFactory.Rect(pivot);
            UIFactory.Place(_hurtArrow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            _hurtArrowText = UIFactory.Label(pivot.transform, "\u25B2", 44, TextAnchor.MiddleCenter, new Color(0.91f, 0.46f, 0.17f, 0f));
            UIFactory.Place(UIFactory.Rect(_hurtArrowText.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(60f, 60f));
            _hurtArrowText.raycastTarget = false;

            _xpPop = UIFactory.DisplayLabel(canvas.transform, "", 26, TextAnchor.MiddleCenter, new Color(0.91f, 0.46f, 0.17f));
            UIFactory.Place(UIFactory.Rect(_xpPop.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(400f, 40f));
            AddOutline(_xpPop);
            _xpPop.raycastTarget = false;

            _hpText = UIFactory.DisplayLabel(canvas.transform, "", 34, TextAnchor.MiddleLeft, Color.white);
            UIFactory.Place(UIFactory.Rect(_hpText.gameObject), new Vector2(0f, 0f), new Vector2(40f, 130f), new Vector2(300f, 48f));
            AddOutline(_hpText);
            _hpText.raycastTarget = false;
        }

        static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        void SetBanner(string main, string sub)
        {
            if (_banner != null) _banner.text = main;
            if (_sub != null) _sub.text = sub;
        }

        void Feed(string line)
        {
            _feedLines.Add(new KeyValuePair<float, string>(Time.time, line));
            if (_feedLines.Count > 6) _feedLines.RemoveAt(0);
        }

        void RefreshHud()
        {
            if (_score == null) return;
            _score.text = $"<color=#ffffff>WHITE  {Score[0]}</color>   -   <color=#a99bff>{Score[1]}  BLACK</color>";
            int left = Mathf.CeilToInt(TimeLeft);
            string time = CurrentPhase == Phase.Live ? $"{left / 60}:{left % 60:00}" : "";
            _info.text = KillLimit > 0 ? $"TEAM DEATHMATCH   -   FIRST TO {KillLimit} KILLS   -   {time}" : $"TEAM DEATHMATCH   -   {time}";

            // player: hp number, death overlay with the respawn countdown
            if (_player != null)
            {
                bool dead = !_player.Alive && CurrentPhase == Phase.Live;
                _hpText.text = "";   // health, lives and XP are on the top-left HUD now
                _hpText.color = _player.hp > 60f ? Color.white : _player.hp > 30f ? new Color(1f, 0.82f, 0.4f) : new Color(1f, 0.38f, 0.34f);
                bool black = dead && (_player.Out || _player.respawnAt - Time.time < 0.6f);
                float a = Mathf.MoveTowards(_deathTint.color.a, black ? (_player.Out ? 0.7f : 1f) : dead ? 0.38f : 0f, (black ? 2.5f : 1.5f) * Time.deltaTime);
                _deathTint.color = black ? new Color(0f, 0f, 0f, a) : new Color(0.45f, 0f, 0f, a);
                if (dead && _player.Out) SetBanner("OUT OF LIVES", "Spectating until the round ends");
                else if (dead) SetBanner("ELIMINATED", $"Back in {Mathf.Max(1, Mathf.CeilToInt(_player.respawnAt - Time.time))}");
                else if (CurrentPhase == Phase.Live && (_banner.text == "ELIMINATED" || _banner.text == "OUT OF LIVES")) SetBanner("", "");
                float hurt = Mathf.Clamp01(1f - (Time.time - _hurtAt) / 0.35f);
                _hurtFlash.color = new Color(0.91f, 0.46f, 0.17f, 0.22f * hurt);
                float arrowA = _hurtFromValid ? Mathf.Clamp01(1f - (Time.time - _hurtAt) / 1.2f) : 0f;
                _hurtArrowText.color = new Color(0.91f, 0.46f, 0.17f, arrowA);
                var cam = Camera.main;
                if (arrowA > 0f && cam != null)
                {
                    Vector3 to = _hurtFrom - cam.transform.position; to.y = 0f;
                    Vector3 fwd = cam.transform.forward; fwd.y = 0f;
                    float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
                    _hurtArrow.localRotation = Quaternion.Euler(0f, 0f, -ang);
                }
                float pop = Time.time - _xpPopAt;
                _xpPop.text = pop < 1.2f ? _xpPopText : "";
                _xpPop.color = new Color(0.91f, 0.46f, 0.17f, Mathf.Clamp01(1.2f - pop) * 1.2f);
                UIFactory.Rect(_xpPop.gameObject).anchoredPosition = new Vector2(0f, -70f + pop * 30f);
            }

            // top five by kills
            var sorted = new List<Combatant>(_all);
            sorted.Sort((a, b) => b.kills != a.kills ? b.kills.CompareTo(a.kills) : a.deaths.CompareTo(b.deaths));
            var sb = new StringBuilder("<b>KILLS / DEATHS</b>\n");
            for (int i = 0; i < Mathf.Min(5, sorted.Count); i++)
                sb.AppendLine($"{Colored(sorted[i])}{(sorted[i].Out ? "  (out)" : "")}   {sorted[i].kills} / {sorted[i].deaths}");
            _board.text = sb.ToString();

            sb.Clear();
            for (int i = _feedLines.Count - 1; i >= 0; i--)
                if (Time.time - _feedLines[i].Key > 7f) _feedLines.RemoveAt(i);
            foreach (var l in _feedLines) sb.AppendLine(l.Value);
            _feed.text = sb.ToString();
        }
    }
}
