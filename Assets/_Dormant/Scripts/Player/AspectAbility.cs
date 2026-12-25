using System.Collections;
using System.Collections.Generic;
using Dormant.Audio;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Enemies;
using Dormant.Items;
using Dormant.UI;
using Dormant.World;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.Player
{
    /// <summary>
    /// The awakened Aspect's active power on Q / RB, its HUD slot, and the Flaws that act over time.
    ///   Shade   — Shadow Step: a pool of shadow opens under you, you sink into it and rise out of a second pool
    ///             behind your target (or ahead). Your next hit deals double damage.
    ///             Flaw Light-Shy: -3 damage near a campfire or with a lantern lit.
    ///   Glacier — Frost Lance: hurl a spear of ice that hits for 8 and freezes the target to a crawl for 3 s.
    ///   Titan   — Titan's Might: a 30 s body surge, +5 Strength and +5 Dexterity. 90 s cooldown.
    ///             Flaw Endless Hunger: 45 s without landing a hit costs 1 health (never the last one).
    /// Added to the player by PlayerStats. Does nothing until the First Nightmare has awakened an Aspect.
    /// </summary>
    public class AspectAbility : MonoBehaviour
    {
        // ---- Shade ----
        const float ShadowRange = 8f;           // step distance with no target
        const float ShadowBehind = 1.7f;        // how far behind the target you rise
        const float ShadowSinkDepth = 2.1f;
        const float ShadowSinkTime = 0.1f;      // fast plunge
        const float PoolOpenTime = 0.06f;
        const float ShadowRiseTime = 0.16f;
        const float ShadowEmpowerTime = 3f;     // window for the doubled hit
        const int ShadowEmpowerBonus = 45;      // the blow out of the shadow
        const int LightPenalty = 3;
        const float LightRadius = 6f;
        static readonly Color ShadowInk = new Color(0.035f, 0.015f, 0.06f, 0.96f);

        // ---- Glacier ----
        const int LanceDamage = 65;
        const float LanceSpeed = 32f;
        const float LanceRange = 30f;
        const float LanceTurnRate = 4f;         // radians / s of homing toward the target
        const float LanceSlow = 0.3f;
        const float LanceSlowTime = 3f;

        // ---- Titan ----
        const int MightStrength = 14;
        const int MightDexterity = 8;
        const float MightDuration = 30f;
        const float HungerInterval = 45f;

        public AspectInfo Aspect { get; private set; }
        public bool MightActive => Time.time < _mightUntil;

        // ---- the three ability slots: Q = First Nightmare Aspect, E = 2nd Nightmare, R = 3rd Nightmare transformation ----
        public const int SlotCount = 3;
        public static readonly string[] SlotKeys = { "Q", "E", "R" };
        readonly AspectInfo[] _slots = new AspectInfo[SlotCount];
        readonly float[] _readyAt = new float[SlotCount];

        /// <summary>The Aspect power in this slot, or null if the player does not have it yet (its button stays hidden).</summary>
        public AspectInfo Slot(int i) => i >= 0 && i < SlotCount && _slots[i] != null && _slots[i].power != AspectPower.None && (_combat == null || _combat.enabled) ? _slots[i] : null;
        public bool HasSlot(int i) => Slot(i) != null;
        public float CooldownLeft(int i) => Mathf.Max(0f, _readyAt[i] - Time.time);
        public float CooldownFraction(int i) { var a = Slot(i); return a == null || a.cooldown <= 0f ? 0f : CooldownLeft(i) / a.cooldown; }
        public bool CanAfford(int i)
        {
            var a = Slot(i);
            if (a == null || _combat == null) return a != null;
            return (a.essenceCost <= 0f || _combat.Essence >= a.essenceCost) &&
                   (a.staminaCost <= 0f || _combat.Stamina >= a.staminaCost * 0.5f);
        }
        /// <summary>True while this slot's power is running (Titan's Might buff).</summary>
        public bool IsActive(int i) { var a = Slot(i); return a != null && a.power == AspectPower.TitansMight && MightActive; }
        public float ActiveLeft => Mathf.Max(0f, _mightUntil - Time.time);
        public float ActiveDuration => MightDuration;
        public bool Empowered => Time.time < _empoweredUntil;
        /// <summary>Shade's Flaw is weakening you right now.</summary>
        public bool InLight => _inLight;
        public int LightPenaltyAmount => LightPenalty;

        /// <summary>A press that could not go off (no essence / stamina / not ready): the bar flashes that slot.</summary>
        public event System.Action<int> SlotDenied;
        /// <summary>A power went off from this slot.</summary>
        public event System.Action<int> SlotUsed;

        AspectInfo _castInfo;
        Color CastColor => (_castInfo ?? Aspect)?.color ?? Color.white;

        PlayerCombat _combat;
        PlayerStats _stats;
        PlayerInventory _inv;
        PlayerLockOn _lockOn;
        ThirdPersonController _tpc;
        CharacterController _cc;
        Health _health;
        PlayerHUD _hud;

        bool _casting;
        int _appliedBonus;              // what this component has added to PlayerCombat.DamageBonus right now
        float _empoweredUntil;
        float _mightUntil;
        float _lastHitTime;
        Light _aura;
        ParticleSystem _mightEmbers;
        static Material _fxMat, _iceMat;
        static Texture2D _discTex, _ringTex, _dotTex;
        static Material _particleMat;

        void Start()
        {
            _combat = GetComponent<PlayerCombat>();
            _stats = GetComponent<PlayerStats>();
            _inv = GetComponent<PlayerInventory>();
            _lockOn = GetComponent<PlayerLockOn>();
            _tpc = GetComponent<ThirdPersonController>();
            _cc = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _hud = FindAnyObjectByType<PlayerHUD>();
            _lastHitTime = Time.time;

            if (_combat != null) _combat.HitLanded += OnHitLanded;
            if (_stats != null) _stats.Changed += OnStatsChanged;
            Refresh();
        }

        void OnDestroy()
        {
            if (_combat != null) _combat.HitLanded -= OnHitLanded;
            if (_stats != null) _stats.Changed -= OnStatsChanged;

        }

        /// <summary>Fired when the set of owned abilities changes (the bar shows / hides buttons).</summary>
        public event System.Action SlotsChanged;

        /// <summary>Re-reads the Aspect from the save (it changes when the First Nightmare is appraised).</summary>
        public void Refresh()
        {
            var data = GameSession.Current;
            Aspect = data != null ? AspectCatalog.Find(data.aspect) : null;
            _slots[0] = Aspect ?? AspectCatalog.Shade;       // before the appraisal names it, the shadow already answers on Q
            _slots[1] = data != null ? AspectCatalog.Find(data.aspect2) : null;
            _slots[2] = data != null ? AspectCatalog.Find(data.aspect3) : null;
            SlotsChanged?.Invoke();
        }

        // Recalculate reset DamageBonus to its base value: our additions are gone, re-apply next frame
        void OnStatsChanged()
        {
            _appliedBonus = 0;
            var data = GameSession.Current;
            if (data != null && (SlotName(0) != data.aspect || SlotName(1) != data.aspect2 || SlotName(2) != data.aspect3)) Refresh();
        }

        string SlotName(int i) => i == 0 ? (Aspect != null ? Aspect.name : "None") : _slots[i] != null ? _slots[i].name : "";

        void OnHitLanded(Vector3 point, bool crit)
        {
            _lastHitTime = Time.time;
            if (Time.time < _empoweredUntil)
            {
                _empoweredUntil = 0f;              // the doubled hit is spent
                Burst(point, ShadowInk, 40, 6f, 0.4f, 0.22f);
                Burst(point, CastColor, 20, 5f, 0.3f, 0.1f);
            }
        }


        // ------------------------------------------------------------------

        void Update()
        {
            if (_slots[0] == null && _slots[1] == null && _slots[2] == null) return;
            if (GameplayManager.IsPaused || _health == null) return;

            ApplyDamageBonus();
            if (Aspect != null) UpdateFlaws();

            if (_health.IsDead) return;
            ReadInput();
            // a press during a swing or dodge is kept for a moment and fires as soon as you are free
            if (_queuedSlot < 0 || _casting) return;
            if (Time.time - _queuedAt > QueueWindow) { _queuedSlot = -1; return; }
            if (Time.time < _queueReadyAt) return;                         // gamepad: waiting to see if the other shoulder joins
            if (_combat != null && _combat.IsBusy) return;
            int slot = _queuedSlot;
            _queuedSlot = -1;
            TryActivate(slot);
        }

        const float QueueWindow = 0.45f;
        const float ChordWindow = 0.08f;                                   // LB and RB pressed this close together = R
        int _queuedSlot = -1;
        float _queuedAt, _queueReadyAt;

        void Queue(int slot, float delay = 0f)
        {
            if (!HasSlot(slot)) return;
            _queuedSlot = slot;
            _queuedAt = Time.time;
            _queueReadyAt = Time.time + delay;
        }

        void ReadInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame) Queue(0);
                else if (kb.eKey.wasPressedThisFrame) Queue(1);
                else if (kb.rKey.wasPressedThisFrame && (_inv == null || !_inv.GunDrawn)) Queue(2);   // with the pistol out, R reloads
            }
            var gp = Gamepad.current;
            if (gp == null) return;
            bool lbDown = gp.leftShoulder.wasPressedThisFrame, rbDown = gp.rightShoulder.wasPressedThisFrame;
            if (!lbDown && !rbDown) return;
            bool chord = (lbDown && (rbDown || gp.rightShoulder.isPressed)) || (rbDown && gp.leftShoulder.isPressed);
            if (chord && HasSlot(2)) { Queue(2); return; }
            // a single shoulder waits a moment in case the other one follows (that would be R)
            float wait = HasSlot(2) ? ChordWindow : 0f;
            if (lbDown) Queue(0, wait);
            else Queue(1, wait);
        }

        void TryActivate(int slot)
        {
            var a = Slot(slot);
            if (a == null) return;
            if (a.power == AspectPower.TitansMight && MightActive) { Rune("[ Titan's Might is already surging through you. ]", 1f); return; }
            if (Time.time < _readyAt[slot]) { Rune($"[ {a.abilities[1]} is not ready. ]", 0.9f); SlotDenied?.Invoke(slot); return; }
            if (_combat != null && _combat.IsBusy) return;            // finish the swing / dodge first

            if (a.essenceCost > 0f && (_combat == null || !_combat.SpendEssence(a.essenceCost)))
            {
                Rune("[ Not enough essence. Land hits to gather it. ]", 1.4f);
                SlotDenied?.Invoke(slot);
                return;
            }
            if (a.staminaCost > 0f && (_combat == null || !_combat.SpendStamina(a.staminaCost * 0.5f, a.staminaCost)))
            {
                SlotDenied?.Invoke(slot);
                return;
            }

            _readyAt[slot] = Time.time + a.cooldown;
            _castInfo = a;
            SlotUsed?.Invoke(slot);
            switch (a.power)
            {
                case AspectPower.ShadowStep: StartCoroutine(ShadowStep()); break;
                case AspectPower.FrostLance: StartCoroutine(FrostLance()); break;
                case AspectPower.TitansMight: StartCoroutine(TitansMight()); break;
            }
        }

        // ==================================================================
        // Shade — Shadow Step
        // ==================================================================

        IEnumerator ShadowStep()
        {
            _casting = true;
            Transform target = _lockOn != null && _lockOn.Current != null ? _lockOn.Current.transform : NearestEnemyInFront(10f, 50f);
            Vector3 start = transform.position;
            Vector3 dest = FindShadowDestination(target);
            Vector3 down = Vector3.down * ShadowSinkDepth;

            _health.SetInvulnerable(ShadowSinkTime + ShadowRiseTime + 0.4f);
            Lock(true);

            // the camera stays at head height while only the body goes under
            Transform camRoot = _tpc != null && _tpc.CinemachineCameraTarget != null ? _tpc.CinemachineCameraTarget.transform : null;
            Vector3 camLocal = camRoot != null ? camRoot.localPosition : Vector3.zero;
            Vector3 camOffset = camRoot != null ? camRoot.position - transform.position : Vector3.zero;
            bool tpcWasOn = _tpc != null && _tpc.enabled;
            if (_tpc != null) _tpc.enabled = false;
            if (_cc != null) _cc.enabled = false;

            // 1. both pools snap open on the same frame you press Q
            var poolA = SpawnPool(start);
            var poolB = SpawnPool(dest);
            StartCoroutine(GrowPool(poolA, PoolOpenTime));
            StartCoroutine(GrowPool(poolB, PoolOpenTime));
            Burst(start + Vector3.up * 0.15f, ShadowInk, 26, 3f, 0.35f, 0.28f, gravity: -0.6f);
            SceneAudioDirector.PlaySlash();

            // 2. a fast plunge into the first pool
            for (float t = 0f; t < ShadowSinkTime; t += Time.deltaTime)
            {
                float k = t / ShadowSinkTime;
                transform.position = start + down * (k * k);
                if (camRoot != null) camRoot.position = start + camOffset;
                yield return null;
            }
            var hidden = SetVisible(false);

            // 3. a streak of shadow races along the ground to the second pool, and you come up out of it
            StartCoroutine(ShadowStreak(start, dest));
            transform.position = dest + down;
            if (camRoot != null) camRoot.position = dest + camOffset;
            if (target != null)
            {
                Vector3 look = target.position - dest; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            }
            SetVisible(true, hidden);
            Tendrils(dest);
            for (float t = 0f; t < ShadowRiseTime; t += Time.deltaTime)
            {
                float k = t / ShadowRiseTime;
                transform.position = dest + down * ((1f - k) * (1f - k));
                if (camRoot != null) camRoot.position = dest + camOffset;
                yield return null;
            }
            transform.position = dest;
            if (camRoot != null) camRoot.localPosition = camLocal;
            if (_cc != null) _cc.enabled = true;
            if (_tpc != null) _tpc.enabled = tpcWasOn;
            Burst(dest + Vector3.up * 1f, CastColor, 18, 3f, 0.35f, 0.1f);

            // 4. the pools close behind you
            StartCoroutine(ClosePool(poolA, 0.15f));
            StartCoroutine(ClosePool(poolB, 0.4f));

            _empoweredUntil = Time.time + ShadowEmpowerTime;
            EnsureAura(CastColor);
            StartEmpowerWisps();
            Lock(false);
            _casting = false;
        }

        /// <summary>Dark wisps racing low along the ground from one pool to the other while you travel through the shadow.</summary>
        IEnumerator ShadowStreak(Vector3 from, Vector3 to)
        {
            var ps = MakeSystem("ShadowStreak", null, new Color(0.05f, 0.02f, 0.09f, 0.9f));
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            var em = ps.emission; em.rateOverDistance = 14f; em.rateOverTime = 0f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.25f;
            ps.transform.position = from + Vector3.up * 0.15f;
            ps.Play();
            const float travel = 0.12f;
            for (float t = 0f; t < travel; t += Time.deltaTime)
            {
                ps.transform.position = Vector3.Lerp(from, to, t / travel) + Vector3.up * 0.15f;
                yield return null;
            }
            ps.transform.position = to + Vector3.up * 0.15f;
            ps.Stop();
            Destroy(ps.gameObject, 0.6f);
        }

        /// <summary>Shadow tendrils whipping up around you as you rise.</summary>
        void Tendrils(Vector3 at)
        {
            var ps = MakeSystem("Tendrils", null, new Color(0.06f, 0.025f, 0.1f, 0.95f));
            ps.transform.position = at + Vector3.up * 0.05f;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);           // cone points up
            var main = ps.main;
            main.loop = false; main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.gravityModifier = 0.8f;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 18f; shape.radius = 0.9f;
            ps.Play();
            Destroy(ps.gameObject, 1f);
        }

        ParticleSystem _empowerWisps;

        /// <summary>While the doubled hit is ready, darkness smokes off your body.</summary>
        void StartEmpowerWisps()
        {
            if (_empowerWisps == null)
            {
                _empowerWisps = MakeSystem("EmpowerWisps", transform, new Color(0.07f, 0.03f, 0.12f, 0.8f));
                _empowerWisps.transform.localPosition = Vector3.up * 0.9f;
                var main = _empowerWisps.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
                main.gravityModifier = -0.25f;
                var em = _empowerWisps.emission; em.rateOverTime = 40f;
                var shape = _empowerWisps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(0.6f, 1.6f, 0.45f);
            }
            _empowerWisps.Play();
        }

        /// <summary>A flat disc of ink on the ground with a faint violet rim and wisps rising from its edge.</summary>
        GameObject SpawnPool(Vector3 at)
        {
            Vector3 normal = Vector3.up;
            if (Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                normal = hit.normal;
            }
            var root = new GameObject("ShadowPool");
            root.transform.position = at + normal * 0.03f;
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            root.transform.localScale = Vector3.zero;

            Quad(root.transform, "Ink", DiscTexture, ShadowInk, 2.8f, 0f);
            Quad(root.transform, "Rim", RingTexture, new Color(CastColor.r, CastColor.g, CastColor.b, 0.55f), 3.1f, 0.005f);

            var wisps = MakeSystem("Wisps", root.transform, new Color(0.06f, 0.03f, 0.1f, 0.85f));
            var main = wisps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            var em = wisps.emission; em.rateOverTime = 90f;
            var shape = wisps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.25f;
            shape.radiusThickness = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);       // the circle lies flat, particles go up
            wisps.Play();
            return root;
        }

        static void Quad(Transform parent, string name, Texture2D tex, Color color, float size, float lift)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = Vector3.up * lift;
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            var mat = new Material(FxMaterial) { mainTexture = tex, color = color, renderQueue = 3001 };
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static IEnumerator GrowPool(GameObject pool, float seconds)
        {
            for (float t = 0f; t < seconds && pool != null; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                pool.transform.localScale = Vector3.one * Mathf.Lerp(0f, 1.08f, k);
                yield return null;
            }
            if (pool != null) pool.transform.localScale = Vector3.one;
        }

        static IEnumerator ClosePool(GameObject pool, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (pool == null) yield break;
            var ps = pool.GetComponentInChildren<ParticleSystem>();
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            for (float t = 0f; t < 0.3f && pool != null; t += Time.deltaTime)
            {
                pool.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t / 0.3f);
                yield return null;
            }
            if (pool != null) Destroy(pool, 0.6f);
        }

        Vector3 FindShadowDestination(Transform target)
        {
            Vector3 here = transform.position;
            var candidates = new List<Vector3>();
            if (target != null)
            {
                Vector3 away = target.position - here; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                away.Normalize();
                // behind first, then swinging round to the sides, in front only as a last resort
                foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f })
                    foreach (float dist in new[] { ShadowBehind, ShadowBehind + 0.8f })
                        candidates.Add(target.position + Quaternion.Euler(0, angle, 0) * away * dist);
                candidates.Add(target.position - away * ShadowBehind);
            }
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            for (float d = ShadowRange; d >= 2f; d -= 2f) candidates.Add(here + fwd * d);

            foreach (var c in candidates)
                if (TryGround(c, out var p)) return p;
            return here;
        }

        /// <summary>No lock-on: the closest living creature within range, inside a cone in front of the player.</summary>
        Transform NearestEnemyInFront(float range, float halfAngle)
        {
            Transform best = null;
            float bestDist = range;
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            foreach (var brain in LockOnTarget.All)
            {
                if (brain == null || !brain.IsValid) continue;
                var h = brain.GetComponent<Health>();
                if (h == null || h.IsDead) continue;
                Vector3 to = brain.transform.position - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (d > bestDist || d < 0.1f || Vector3.Angle(fwd, to) > halfAngle) continue;
                best = brain.transform; bestDist = d;
            }
            return best;
        }

        /// <summary>Finds standing room at (roughly) this spot: ground below, nothing solid where the body would be.</summary>
        bool TryGround(Vector3 spot, out Vector3 ground)
        {
            ground = spot;
            if (!Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.GetComponentInParent<Health>() != null) return false;          // not on top of a creature
            ground = hit.point + Vector3.up * 0.05f;
            float r = _cc != null ? _cc.radius : 0.3f;
            float h = _cc != null ? _cc.height : 1.8f;
            Vector3 a = ground + Vector3.up * (r + 0.1f), b = ground + Vector3.up * (h - r);
            foreach (var col in Physics.OverlapCapsule(a, b, r, ~0, QueryTriggerInteraction.Ignore))
                if (col.transform.root != transform.root) return false;
            return true;
        }

        List<Renderer> SetVisible(bool visible, List<Renderer> previouslyHidden = null)
        {
            if (visible)
            {
                if (previouslyHidden != null) foreach (var r in previouslyHidden) if (r != null) r.enabled = true;
                return null;
            }
            var list = new List<Renderer>();
            foreach (var r in transform.root.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; list.Add(r); }
            return list;
        }

        void EnsureAura(Color color)
        {
            if (_aura == null)
            {
                _aura = new GameObject("AspectAura").AddComponent<Light>();
                _aura.transform.SetParent(transform, false);
                _aura.transform.localPosition = Vector3.up * 1.1f;
                _aura.type = LightType.Point;
                _aura.range = 3.5f;
            }
            _aura.color = color;
        }

        // ==================================================================
        // Glacier — Frost Lance
        // ==================================================================

        IEnumerator FrostLance()
        {
            _casting = true;
            Lock(true);
            Transform target = _lockOn != null && _lockOn.Current != null ? _lockOn.Current.transform : NearestEnemyInFront(LanceRange, 35f);
            if (target != null)
            {
                Vector3 look = target.position - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            }
            else
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 look = cam.transform.forward; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                }
            }

            // the lance forms beside the right shoulder
            Vector3 spawn = transform.position + Vector3.up * 1.45f + transform.right * 0.45f + transform.forward * 0.4f;
            var lance = BuildLance(spawn);
            Burst(spawn, new Color(0.8f, 0.95f, 1f, 1f), 24, 1.5f, 0.3f, 0.08f);
            for (float t = 0f; t < 0.16f; t += Time.deltaTime)
            {
                lance.transform.position = transform.position + Vector3.up * 1.45f + transform.right * 0.45f + transform.forward * 0.4f;
                lance.transform.rotation = Quaternion.LookRotation(AimDirection(lance.transform.position, target));
                lance.transform.localScale = Vector3.one * Mathf.SmoothStep(0.1f, 1f, t / 0.16f);
                yield return null;
            }
            lance.transform.localScale = Vector3.one;
            SceneAudioDirector.PlaySlash();

            Lock(false);
            _casting = false;
            StartCoroutine(FlyLance(lance, AimDirection(lance.transform.position, target), target));
        }

        Vector3 AimDirection(Vector3 from, Transform target)
        {
            if (target != null) return ((target.position + Vector3.up * 1f) - from).normalized;
            var cam = Camera.main;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            dir.y = Mathf.Clamp(dir.y, -0.25f, 0.25f);                    // keep free throws roughly level
            return dir.normalized;
        }

        IEnumerator FlyLance(GameObject lance, Vector3 dir, Transform target)
        {
            float travelled = 0f;
            var hits = new RaycastHit[16];
            while (lance != null && travelled < LanceRange)
            {
                float dt = Time.deltaTime;
                if (target != null)
                {
                    var th = target.GetComponent<Health>();
                    if (th == null || th.IsDead) target = null;
                    else dir = Vector3.RotateTowards(dir, ((target.position + Vector3.up * 1f) - lance.transform.position).normalized, LanceTurnRate * dt, 0f);
                }
                float step = LanceSpeed * dt;
                Vector3 pos = lance.transform.position;

                int n = Physics.SphereCastNonAlloc(pos, 0.2f, dir, hits, step, ~0, QueryTriggerInteraction.Collide);
                RaycastHit best = default;
                float bestDist = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var c = hits[i].collider;
                    if (c == null || c.transform.root == transform.root) continue;
                    if (c.isTrigger && c.GetComponentInParent<Health>() == null) continue;     // pickups, zones...
                    if (hits[i].distance < bestDist) { bestDist = hits[i].distance; best = hits[i]; }
                }

                if (best.collider != null)
                {
                    Vector3 point = best.distance > 0f ? pos + dir * best.distance : best.collider.ClosestPoint(pos);
                    var h = best.collider.GetComponentInParent<Health>();
                    if (h != null && h != _health && !h.IsDead)
                    {
                        h.TakeDamage(LanceDamage, gameObject);
                        _lastHitTime = Time.time;
                        var brain = h.GetComponent<EnemyBrain>();
                        if (brain != null)
                        {
                            brain.ApplySlow(LanceSlow, LanceSlowTime);
                            StartCoroutine(FrostMark(brain.transform, LanceSlowTime));
                        }
                    }
                    Shatter(lance, point, dir);
                    yield break;
                }

                lance.transform.position = pos + dir * step;
                lance.transform.rotation = Quaternion.LookRotation(dir);
                travelled += step;
                yield return null;
            }
            if (lance != null) Shatter(lance, lance.transform.position, dir);
        }

        void Shatter(GameObject lance, Vector3 point, Vector3 dir)
        {
            var ice = new Color(0.78f, 0.95f, 1f, 1f);
            Burst(point, ice, 36, 6f, 0.6f, 0.12f, gravity: 1.4f);
            Burst(point, new Color(0.95f, 1f, 1f, 1f), 20, 2f, 0.5f, 0.22f);
            Ring(point, new Color(0.6f, 0.88f, 1f, 1f), 40, 5f, 0.3f, 0.12f);
            Flash(point, CastColor, 5f, 0.35f, 6f);
            SceneAudioDirector.PlayImpact(point);
            // let the trail fade instead of vanishing with the lance
            var trail = lance.GetComponentInChildren<TrailRenderer>();
            if (trail != null) { trail.transform.SetParent(null, true); trail.emitting = false; Destroy(trail.gameObject, trail.time + 0.1f); }
            foreach (var ps in lance.GetComponentsInChildren<ParticleSystem>())
            {
                if (ps.name == "Halo") continue;                       // the halo dies with the lance
                ps.transform.SetParent(null, true); ps.Stop(); Destroy(ps.gameObject, 1f);
            }
            Destroy(lance);
        }

        /// <summary>A long six-sided ice crystal pointing along +Z, with a light, a trail and drifting snow.</summary>
        static GameObject BuildLance(Vector3 at)
        {
            var go = new GameObject("FrostLance");
            go.transform.position = at;

            const int sides = 6;
            const float radius = 0.17f, front = 1.35f, back = -0.55f, ringZ = 0.25f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, ringZ);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, ringZ);
                int v = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(new Vector3(0f, 0f, front));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                v = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(new Vector3(0f, 0f, back));
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            }
            var mesh = new Mesh { name = "FrostLanceMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var body = new GameObject("Crystal");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterial = IceMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = new Color(0.55f, 0.85f, 1f);
            light.range = 5f;
            light.intensity = 4f;

            // a soft halo around the crystal so it reads from the gameplay camera
            var halo = MakeSystem("Halo", go.transform, new Color(0.6f, 0.9f, 1f, 0.45f));
            var hm = halo.main;
            hm.loop = true;
            hm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hm.startLifetime = 0.12f;
            hm.startSpeed = 0f;
            hm.startSize = 0.9f;
            var he = halo.emission; he.rateOverTime = 60f;
            var hs = halo.shape; hs.enabled = false;
            halo.Play();

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(go.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, 0f, back);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.32f), new Keyframe(1f, 0f));
            trail.material = FxMaterial;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.97f, 1f), 0f), new GradientColorKey(new Color(0.45f, 0.75f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var snow = MakeSystem("Snow", go.transform, new Color(0.9f, 0.98f, 1f, 0.9f));
            var main = snow.main;
            main.loop = true;
            main.startLifetime = 0.5f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.gravityModifier = 0.3f;
            var em = snow.emission; em.rateOverTime = 70f;
            var shape = snow.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.15f;
            snow.Play();
            return go;
        }

        /// <summary>Snow drifting off a frozen enemy while it is slowed.</summary>
        IEnumerator FrostMark(Transform enemy, float seconds)
        {
            var ps = MakeSystem("FrostMark", enemy, new Color(0.8f, 0.95f, 1f, 0.9f));
            ps.transform.localPosition = Vector3.up * 1.2f;
            var main = ps.main;
            main.loop = true; main.startLifetime = 0.9f; main.startSpeed = 0.6f; main.startSize = 0.09f;
            main.gravityModifier = 0.15f;
            var em = ps.emission; em.rateOverTime = 28f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.7f;
            ps.Play();
            float end = Time.time + seconds;
            while (enemy != null && Time.time < end) yield return null;
            if (ps != null) { ps.Stop(); Destroy(ps.gameObject, 1f); }
        }

        // ==================================================================
        // Titan — Titan's Might
        // ==================================================================

        IEnumerator TitansMight()
        {
            _casting = true;
            Lock(true);
            var ember = new Color(1f, 0.55f, 0.2f, 1f);
            Burst(transform.position + Vector3.up * 1f, ember, 30, 1.2f, 0.3f, 0.12f);     // the body tenses
            yield return new WaitForSeconds(0.25f);

            // the surge: a shockwave at your feet, embers bursting off your body
            Ring(transform.position + Vector3.up * 0.15f, ember, 120, 11f, 0.4f, 0.3f);
            Burst(transform.position + Vector3.up * 1f, ember, 60, 7f, 0.7f, 0.14f, gravity: -0.4f);
            Flash(transform.position + Vector3.up, ember, 6f, 0.5f, 8f);
            SceneAudioDirector.PlayImpact(transform.position);
            Lock(false);
            _casting = false;

            _mightUntil = Time.time + MightDuration;
            if (_stats != null)
            {
                _stats.SetTempBonus(StatType.Strength, MightStrength);
                _stats.SetTempBonus(StatType.Dexterity, MightDexterity);
            }
            Rune($"[ Titan's Might: +{MightStrength} Strength, +{MightDexterity} Dexterity for {MightDuration:0} seconds. ]", 2.5f);
            StartMightEmbers(ember);
            EnsureAura(ember);

            while (Time.time < _mightUntil) yield return null;

            if (_stats != null)
            {
                _stats.SetTempBonus(StatType.Strength, 0);
                _stats.SetTempBonus(StatType.Dexterity, 0);
            }
            if (_mightEmbers != null) { _mightEmbers.Stop(); Destroy(_mightEmbers.gameObject, 1f); _mightEmbers = null; }
            Rune("[ The surge fades. ]", 1.5f);
        }

        void StartMightEmbers(Color color)
        {
            _mightEmbers = MakeSystem("MightEmbers", transform, color);
            _mightEmbers.transform.localPosition = Vector3.up * 0.9f;
            var main = _mightEmbers.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.gravityModifier = -0.35f;                                    // embers drift up
            var em = _mightEmbers.emission; em.rateOverTime = 45f;
            var shape = _mightEmbers.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(0.6f, 1.6f, 0.45f);   // the body's volume
            _mightEmbers.Play();
        }

        // ==================================================================
        // Flaws + bonus bookkeeping
        // ==================================================================

        bool _inLight;

        void ApplyDamageBonus()
        {
            if (_combat == null) return;
            int want = 0;
            if (Time.time < _empoweredUntil) want += ShadowEmpowerBonus;
            if (Aspect != null && Aspect.name == AspectCatalog.Shade.name && _inLight) want -= LightPenalty;
            if (want != _appliedBonus)
            {
                _combat.DamageBonus += want - _appliedBonus;
                _appliedBonus = want;
            }
            if (_empowerWisps != null && _empowerWisps.isEmitting && Time.time >= _empoweredUntil) _empowerWisps.Stop();
            if (_aura != null)
            {
                bool shadow = Time.time < _empoweredUntil, might = MightActive;
                _aura.enabled = shadow || might;
                if (shadow) _aura.intensity = 2.2f + Mathf.Sin(Time.time * 12f) * 0.6f;
                else if (might) _aura.intensity = 1.6f + Mathf.Sin(Time.time * 4f) * 0.4f;
            }
        }

        void UpdateFlaws()
        {
            if (Aspect.name == AspectCatalog.Shade.name)
            {
                bool lit = _inv != null && _inv.LanternOn;
                if (!lit)
                    foreach (var fire in Campfire.All)
                        if (fire != null && (fire.transform.position - transform.position).sqrMagnitude < LightRadius * LightRadius) { lit = true; break; }
                if (lit && !_inLight) Rune("[ The light weakens your shadow. ]", 1.4f);
                _inLight = lit;
            }
            else if (Aspect.name == AspectCatalog.Titan.name)
            {
                bool resting = false;
                foreach (var fire in Campfire.All)
                    if (fire != null && (fire.transform.position - transform.position).sqrMagnitude < LightRadius * LightRadius) { resting = true; break; }
                if (resting) { _lastHitTime = Time.time; return; }        // the hunger sleeps by the fire
                if (Time.time - _lastHitTime < HungerInterval) return;
                _lastHitTime = Time.time;
                if (_health.Current > 1 && !_health.IsDead)
                {
                    _health.TakeDamage(1, gameObject);
                    Rune("[ Endless Hunger gnaws at you. Fight to feed it. ]", 2f);
                }
            }
        }

        void Lock(bool on)
        {
            if (_combat != null) _combat.ExternalLock = on;
            if (_tpc == null) return;
            _tpc.ControlLocked = on;
            _tpc.ForcedHorizontalVelocity = Vector3.zero;
        }

        void Rune(string text, float seconds)
        {
            if (_hud == null) _hud = FindAnyObjectByType<PlayerHUD>();
            if (_hud != null) _hud.ShowRune(text, seconds);
        }

        // ==================================================================
        // Effects
        // ==================================================================

        internal static Material FxMaterial
        {
            get
            {
                if (_fxMat == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    _fxMat = new Material(shader);
                }
                return _fxMat;
            }
        }

        /// <summary>Sprites/Default with a soft round dot, so particles are glowing specks instead of squares.</summary>
        static Material ParticleMaterial
        {
            get
            {
                if (_particleMat == null) _particleMat = new Material(FxMaterial) { mainTexture = DotTexture };
                return _particleMat;
            }
        }

        static Material IceMaterial
        {
            get
            {
                if (_iceMat == null)
                {
                    _iceMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    _iceMat.SetColor("_BaseColor", new Color(0.7f, 0.93f, 1f, 1f));
                }
                return _iceMat;
            }
        }

        /// <summary>Soft round blob: opaque in the middle, fading at the edge.</summary>
        internal static Texture2D DiscTexture => _discTex != null ? _discTex : (_discTex = RadialTexture(r => 1f - Edge(0.6f, 1f, r)));

        /// <summary>A thin soft ring near the edge.</summary>
        static Texture2D RingTexture => _ringTex != null ? _ringTex : (_ringTex = RadialTexture(r => Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.07f, 2f))));

        /// <summary>Soft particle dot: bright core, feathered edge.</summary>
        static Texture2D DotTexture => _dotTex != null ? _dotTex : (_dotTex = RadialTexture(r => Mathf.Pow(1f - Edge(0f, 1f, r), 1.6f)));

        /// <summary>Classic smoothstep: 0 below a, 1 above b, smooth in between.</summary>
        static float Edge(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Texture2D RadialTexture(System.Func<float, float> alpha)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(alpha(Mathf.Sqrt(dx * dx + dy * dy)));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        internal static ParticleSystem MakeSystem(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = ParticleMaterial;
            return ps;
        }

        /// <summary>A one-shot puff of particles flying outward from a point.</summary>
        internal static void Burst(Vector3 pos, Color color, int count, float speed, float life, float size, float gravity = 0f)
        {
            var ps = MakeSystem("AspectBurst", null, color);
            ps.transform.position = pos;
            var main = ps.main;
            main.loop = false; main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.gravityModifier = gravity;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.25f;
            ps.Play();
            Destroy(ps.gameObject, life + 0.3f);
        }

        /// <summary>A flat ring racing outward along the ground.</summary>
        internal static void Ring(Vector3 pos, Color color, int count, float speed, float life, float size)
        {
            var ps = MakeSystem("AspectRing", null, color);
            ps.transform.position = pos;
            ps.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var main = ps.main;
            main.loop = false; main.duration = 0.1f;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.3f; shape.radiusThickness = 0f;
            ps.Play();
            Destroy(ps.gameObject, life + 0.3f);
        }

        void Flash(Vector3 pos, Color color, float intensity, float seconds, float range) =>
            StartCoroutine(FlashRoutine(pos, color, intensity, seconds, range));

        internal static IEnumerator FlashRoutine(Vector3 pos, Color color, float intensity, float seconds, float range)
        {
            var light = new GameObject("AspectFlash").AddComponent<Light>();
            light.transform.position = pos;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                light.intensity = Mathf.Lerp(intensity, 0f, t / seconds);
                yield return null;
            }
            Destroy(light.gameObject);
        }

    }
}
