using System.Collections;
using System.Collections.Generic;
using Dormant.Audio;
using Dormant.Combat;
using Dormant.Enemies;
using Dormant.UI;
using Dormant.World;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Player
{
    public enum Art { Blink, Vanish, Flight, Blades, Nightfall }

    /// <summary>
    /// The shadow that follows the hero from the moment his chains come off. Five arts, each on its own key, all fed by essence:
    ///   X  Blink      appear where you look, up to 14 m away; the arrival strikes what stands there
    ///   Z  Vanish     nothing can see you for 8 s; the blow that ends it is a killing one
    ///   V  Flight     7 s in the air (Space up, Ctrl down); left click dives and breaks the ground
    ///   T  Blades     seven blades of shadow that hunt by themselves
    ///   R  Nightfall  the ground opens round you and throws up spikes
    /// The Aspect's own power stays on Q (AspectAbility).
    /// </summary>
    [DefaultExecutionOrder(400)]
    public sealed class ShadowArts : MonoBehaviour
    {
        public sealed class Info { public Art art; public string key, name; public float cost, cooldown; }
        public static readonly Info[] All =
        {
            new Info { art = Art.Blink,     key = "X", name = "Blink",         cost = 10f, cooldown = 2f  },
            new Info { art = Art.Vanish,    key = "Z", name = "Vanish",        cost = 25f, cooldown = 14f },
            new Info { art = Art.Flight,    key = "V", name = "Shadow Flight", cost = 25f, cooldown = 12f },
            new Info { art = Art.Blades,    key = "T", name = "Shadow Blades", cost = 20f, cooldown = 5f  },
            new Info { art = Art.Nightfall, key = "R", name = "Nightfall",     cost = 50f, cooldown = 22f },
        };

        const float BlinkRange = 14f, VanishTime = 8f, FlightTime = 7f, FlySpeed = 9f, Ceiling = 7f, NightRadius = 9f, EssencePerSecond = 6f;
        const int BlinkDamage = 25, VanishBonus = 70, DiveDamage = 70, BladeDamage = 16, BladeCount = 7, NightDamage = 90;
        static readonly Color Ink = new Color(0.035f, 0.015f, 0.06f, 0.96f), Violet = new Color(0.55f, 0.32f, 1f, 1f);

        /// <summary>The hero cannot be seen: creatures lose him.</summary>
        public static bool Unseen { get; private set; }

        public bool Unlocked => _combat != null && _combat.enabled && !PlayerInventory.IsDuelScene;
        public float CooldownLeft(int i) => Mathf.Max(0f, _ready[i] - Time.time);
        public bool CanAfford(int i) => _combat != null && _combat.Essence >= All[i].cost;
        /// <summary>Seconds left of an art that is running (Vanish, Flight), else 0.</summary>
        public float ActiveLeft(int i) => All[i].art == Art.Vanish && Unseen ? Mathf.Max(0f, _seenAt - Time.time) : All[i].art == Art.Flight && Flying ? Mathf.Max(0f, _landAt - Time.time) : 0f;
        public float ActiveTime(int i) => All[i].art == Art.Vanish ? VanishTime : FlightTime;
        public bool Flying { get; private set; }
        public event System.Action UnlockedChanged;
        public event System.Action<int> Denied, Used;

        readonly float[] _ready = new float[All.Length];
        PlayerCombat _combat; PlayerInventory _inv; PlayerLockOn _lock; ThirdPersonController _tpc; CharacterController _cc; Health _hp; PlayerHUD _hud;
        bool _was, _busy, _dive; float _seenAt, _landAt, _pitch; Vector3 _safe;
        readonly List<KeyValuePair<Renderer, Material[]>> _worn = new List<KeyValuePair<Renderer, Material[]>>();
        ParticleSystem _trail; static Material _ghost, _dark; static Mesh _shard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { Unseen = false; }

        void Start()
        {
            _combat = GetComponent<PlayerCombat>(); _inv = GetComponent<PlayerInventory>(); _lock = GetComponent<PlayerLockOn>();
            _tpc = GetComponent<ThirdPersonController>(); _cc = GetComponent<CharacterController>(); _hp = GetComponent<Health>(); _safe = transform.position;
            if (_combat != null) _combat.HitLanded += OnHit;
        }
        void OnDestroy() { if (_combat != null) _combat.HitLanded -= OnHit; Unseen = false; }
        void OnDisable() { Appear(false); StopFlight(); _busy = false; }

        void Update()
        {
            if (_combat == null || _tpc == null || _hp == null) return;
            if (Unlocked != _was)
            {
                _was = Unlocked; UnlockedChanged?.Invoke();
                if (_was) { _combat.AddEssence(60f); Rune("[ Your shadow has woken.   Q   X   Z   V   T   R ]", 5f); }
                else { Appear(false); StopFlight(); }
            }
            if (!_was || GameplayManager.IsPaused) return;
            if (_hp.IsDead) { Appear(false); StopFlight(); return; }
            if (_tpc.Grounded && !Flying && !_busy) _safe = transform.position;
            _combat.AddEssence(EssencePerSecond * Time.deltaTime);
            if (Unseen && Time.time >= _seenAt) Appear(true);

            var story = Dormant.Story.StoryDirector.Instance;
            bool held = story != null && story.ControlHeld;
            if (Flying) { if (held) StopFlight(); else Fly(); }
            var kb = Keyboard.current; if (kb == null || held || _busy) return;
            if (kb.xKey.wasPressedThisFrame) Use(Art.Blink);
            else if (kb.zKey.wasPressedThisFrame) Use(Art.Vanish);
            else if (kb.vKey.wasPressedThisFrame) Use(Art.Flight);
            else if (kb.tKey.wasPressedThisFrame) Use(Art.Blades);
            else if (kb.rKey.wasPressedThisFrame && (_inv == null || !_inv.GunDrawn)) Use(Art.Nightfall);
        }

        /// <summary>Uses an art if it is ready and paid for.</summary>
        public bool Use(Art art)
        {
            int i = (int)art; var a = All[i];
            if (!Unlocked || _hp.IsDead || _busy) return false;
            if (art == Art.Flight && Flying) { StopFlight(); return true; }
            if (art == Art.Vanish && Unseen) { Appear(true); return true; }
            if (_combat.ExternalLock && !Flying || _combat.CurrentState == PlayerCombat.State.Rolling) return false;
            if (Time.time < _ready[i]) { Denied?.Invoke(i); return false; }
            Vector3 to = Vector3.zero;
            if (art == Art.Blink && !BlinkSpot(out to)) { Denied?.Invoke(i); return false; }
            if (!_combat.SpendEssence(a.cost)) { Denied?.Invoke(i); Rune("[ Not enough essence. Strike to gather it. ]", 1.2f); return false; }
            _ready[i] = Time.time + a.cooldown; Used?.Invoke(i);
            switch (art)
            {
                case Art.Blink: StartCoroutine(Blink(to)); break;
                case Art.Vanish: Vanish(); break;
                case Art.Flight: TakeOff(); break;
                case Art.Blades: StartCoroutine(Blades()); break;
                case Art.Nightfall: StartCoroutine(Nightfall()); break;
            }
            return true;
        }

        // ------------------------------------------------------------------ blink
        /// <summary>Standing room along the view: never through a wall, never over a drop.</summary>
        bool BlinkSpot(out Vector3 spot)
        {
            spot = transform.position; var cam = Camera.main; if (cam == null) return false;
            float r = _cc.radius, h = _cc.height; Vector3 dir = cam.transform.forward;
            if (Flying)
            {
                spot = transform.position + dir * Free(transform.position + Vector3.up * h * 0.5f, dir, BlinkRange, r);
                return true;
            }
            float reach = BlinkRange;
            if (_lock != null && _lock.Current != null)
            {
                Vector3 to = _lock.Current.transform.position - transform.position; to.y = 0f;
                if (to.magnitude < BlinkRange + 6f) { dir = to.normalized; reach = Mathf.Max(1f, to.magnitude - 1.9f); }
            }
            dir.y = 0f; dir.Normalize();
            // over low steps and slopes: follow the ground in short strides
            Vector3 at = transform.position, best = at;
            for (float went = 0f; went < reach; went += 0.5f)
            {
                Vector3 chest = at + Vector3.up * (h * 0.5f + 0.35f);
                if (Free(chest, dir, 0.5f, r * 0.9f) < 0.45f) break;
                at += dir * 0.5f;
                if (!Floor(at + Vector3.up * 1.4f, 4.5f, out var g)) { if (went > reach - 1f) break; continue; }     // a gap: look for the far side
                if (g.y > at.y + 1.1f) break;
                at.y = g.y; best = at;
            }
            spot = best + Vector3.up * 0.05f; return (best - transform.position).sqrMagnitude > 1f;
        }

        float Free(Vector3 from, Vector3 dir, float far, float radius)
        {
            float d = far;
            foreach (var h in Physics.SphereCastAll(from, radius, dir, far, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform.root) && h.collider.GetComponentInParent<Health>() == null && h.distance > 0f) d = Mathf.Min(d, Mathf.Max(0f, h.distance - 0.1f));
            return d;
        }

        bool Floor(Vector3 from, float down, out Vector3 at)
        {
            at = from; float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, down, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance < best && h.normal.y > 0.55f && !h.collider.transform.IsChildOf(transform.root) && h.collider.GetComponentInParent<Health>() == null) { best = h.distance; at = h.point; }
            return best < float.MaxValue;
        }

        IEnumerator Blink(Vector3 to)
        {
            _busy = true; _hp.SetInvulnerable(0.7f); Vector3 from = transform.position, mid = Vector3.up * 0.9f;
            Smoke(from + mid, 46); AspectAbility.Ring(from + Vector3.up * 0.1f, Violet, 40, 5f, 0.3f, 0.14f); SceneAudioDirector.PlaySlash();
            var worn = new List<Renderer>();
            foreach (var r in Body()) { r.enabled = false; worn.Add(r); }
            var streak = Streak(from + mid); _cc.enabled = false; bool tpc = _tpc.enabled; _tpc.enabled = false;
            // the eye runs after him instead of jumping
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.13f)
            { transform.position = Vector3.Lerp(from, to, t * t * (3f - 2f * t)); streak.transform.position = transform.position + mid; yield return null; }
            transform.position = to; _cc.enabled = true; _tpc.enabled = tpc; streak.transform.position = to + mid; streak.Stop(); Destroy(streak.gameObject, 1f);
            foreach (var r in worn) if (r != null) r.enabled = true;
            FaceView(); Smoke(to + mid, 60);
            AspectAbility.Ring(to + Vector3.up * 0.1f, Violet, 70, 8f, 0.32f, 0.2f); StartCoroutine(AspectAbility.FlashRoutine(to + mid, Violet, 5f, 0.35f, 7f));
            if (Hurt(to + mid, 2.7f, BlinkDamage, 0.4f, 1.2f) > 0) SceneAudioDirector.PlayImpact(to);
            _busy = false;
        }

        // ------------------------------------------------------------------ vanish
        void Vanish()
        {
            Smoke(transform.position + Vector3.up * 0.9f, 70); SceneAudioDirector.PlaySlash();
            if (_ghost == null) _ghost = new Material(AspectAbility.FxMaterial) { color = new Color(0.30f, 0.20f, 0.55f, 0.22f) };
            foreach (var r in Body())
            {
                var was = r.sharedMaterials; _worn.Add(new KeyValuePair<Renderer, Material[]>(r, was));
                var g = new Material[was.Length]; for (int i = 0; i < g.Length; i++) g[i] = _ghost;
                r.sharedMaterials = g;
            }
            Unseen = true; _seenAt = Time.time + VanishTime; _combat.ArtBonus = VanishBonus;
        }

        void Appear(bool show)
        {
            if (!Unseen && _worn.Count == 0) return;
            Unseen = false; if (_combat != null) _combat.ArtBonus = 0;
            foreach (var kv in _worn) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            _worn.Clear(); if (show) Smoke(transform.position + Vector3.up * 0.9f, 40);
        }

        void OnHit(Vector3 point, bool crit)
        {
            if (!Unseen) return;
            Appear(true); AspectAbility.Burst(point, Ink, 60, 8f, 0.5f, 0.3f); AspectAbility.Burst(point, Violet, 40, 7f, 0.4f, 0.12f); CameraShake.Shake(0.25f, 0.25f);
        }

        // ------------------------------------------------------------------ flight
        void TakeOff()
        {
            Flying = true; _dive = false; _landAt = Time.time + FlightTime; _combat.ExternalLock = true; _tpc.LegsFollowForcedMotion = false;
            Smoke(transform.position + Vector3.up * 0.3f, 60); AspectAbility.Ring(transform.position + Vector3.up * 0.1f, Violet, 60, 7f, 0.35f, 0.2f); SceneAudioDirector.PlaySlash();
            _trail = AspectAbility.MakeSystem("FlightTrail", transform, new Color(0.10f, 0.04f, 0.20f, 0.75f)); _trail.transform.localPosition = Vector3.up * 1.1f;
            var m = _trail.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); m.startSpeed = 0.4f; m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            var e = _trail.emission; e.rateOverTime = 45f; e.rateOverDistance = 7f; var s = _trail.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.35f; _trail.Play();
        }

        void Fly()
        {
            _tpc.ControlLocked = true; var cam = Camera.main; var kb = Keyboard.current; var mouse = Mouse.current;
            if (_dive) { Dive(); return; }
            if (Time.time >= _landAt) { StopFlight(); return; }
            float left = FlightTime - (_landAt - Time.time);
            if (left > 0.35f && mouse != null && mouse.leftButton.wasPressedThisFrame) { StartDive(); return; }
            Vector2 mv = Vector2.zero; float up = left < 0.45f ? 7f : 0f;
            if (kb != null)
            {
                mv = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
                if (kb.spaceKey.isPressed) up = 5.5f; else if (kb.leftCtrlKey.isPressed && left > 0.45f) up = -6f;
            }
            Vector3 f = cam != null ? cam.transform.forward : transform.forward; f.y = 0f; f.Normalize(); Vector3 go = Vector3.ClampMagnitude(f * mv.y + Vector3.Cross(Vector3.up, f) * mv.x, 1f);
            // only so high over the ground under him; over a drop he keeps the height he left it with
            float floor = Floor(transform.position + Vector3.up, 60f, out var g) ? Mathf.Max(g.y, _safe.y - 6f) : _safe.y;
            if (up > 0f && transform.position.y > floor + Ceiling) up = 0f;
            else if (up == 0f) up = Mathf.Sin(Time.time * 2.4f) * 0.35f;
            _tpc.Levitate = up; _tpc.ForcedHorizontalVelocity = Vector3.MoveTowards(_tpc.ForcedHorizontalVelocity, go * FlySpeed, 26f * Time.deltaTime);
            Vector3 v = _tpc.ForcedHorizontalVelocity;
            if (v.sqrMagnitude > 1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v), 1f - Mathf.Exp(-8f * Time.deltaTime));
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp01(v.magnitude / FlySpeed) * 52f, 1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        Vector3 _diveAt; float _diveEnds;
        /// <summary>Out of the sky onto the point he looks at.</summary>
        public void StartDive()
        {
            if (!Flying || _dive) return;
            var cam = Camera.main; _diveAt = transform.position + transform.forward * 3f;
            if (_lock != null && _lock.Current != null) _diveAt = _lock.Current.transform.position;
            else if (cam != null)
            {
                float best = 40f;
                foreach (var h in Physics.RaycastAll(cam.transform.position, cam.transform.forward, 40f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance < best && !h.collider.transform.IsChildOf(transform.root)) { best = h.distance; _diveAt = h.point; }
            }
            Vector3 flat = _diveAt - transform.position; flat.y = 0f; flat = Vector3.ClampMagnitude(flat, 14f); _diveAt = transform.position + flat;
            _dive = true; _diveEnds = Time.time + 1.4f; _hp.SetInvulnerable(1.9f); SceneAudioDirector.PlaySlash();
        }

        void Dive()
        {
            Vector3 to = _diveAt - transform.position; to.y = 0f; _pitch = Mathf.Lerp(_pitch, 100f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            _tpc.Levitate = -27f; _tpc.ForcedHorizontalVelocity = Vector3.ClampMagnitude(to * 7f, 24f);
            if (!_tpc.Grounded && !_cc.isGrounded && Time.time < _diveEnds) return;
            bool ground = _tpc.Grounded || _cc.isGrounded; Vector3 at = transform.position; StopFlight(); if (!ground) return;
            AspectAbility.Ring(at + Vector3.up * 0.15f, Violet, 140, 15f, 0.4f, 0.35f); Smoke(at + Vector3.up * 0.3f, 110);
            StartCoroutine(AspectAbility.FlashRoutine(at + Vector3.up, Violet, 9f, 0.5f, 12f)); CameraShake.Shake(0.45f, 0.4f); SceneAudioDirector.PlayImpact(at);
            for (int i = 0; i < 9; i++) StartCoroutine(Spike(at + Quaternion.Euler(0f, i * 40f + Random.Range(-9f, 9f), 0f) * Vector3.forward * Random.Range(1.9f, 3.1f), at, Random.Range(0.8f, 1.5f), 0f));
            Hurt(at + Vector3.up * 0.6f, 5f, DiveDamage, 0.35f, 2f);
        }

        void StopFlight()
        {
            if (!Flying) return;
            Flying = _dive = false; _tpc.Levitate = null; _tpc.LegsFollowForcedMotion = true; _tpc.ForcedHorizontalVelocity = Vector3.zero;
            var story = Dormant.Story.StoryDirector.Instance; if (story == null || !story.ControlHeld) _tpc.ControlLocked = false;
            _combat.ExternalLock = false; if (_trail != null) { _trail.Stop(); Destroy(_trail.gameObject, 1.2f); _trail = null; }
            // nothing under his feet: the shadow carries him back to where he last stood
            if (isActiveAndEnabled && !_hp.IsDead && !Floor(transform.position + Vector3.up, 22f, out _)) StartCoroutine(Blink(_safe + Vector3.up * 0.05f));
        }

        void LateUpdate()
        {
            if (!Flying) _pitch = Mathf.Lerp(_pitch, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (_pitch < 0.5f) return;
            var slave = Dormant.Story.PlayerSlaveVisual.Instance; var an = slave != null && slave.Body != null ? slave.Body.GetComponent<Animator>() : GetComponent<Animator>();
            var hips = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Hips) : null; if (hips == null) return;
            hips.rotation = Quaternion.AngleAxis(_pitch, transform.right) * hips.rotation;
            var head = an.GetBoneTransform(HumanBodyBones.Head); if (head != null) head.rotation = Quaternion.AngleAxis(-_pitch * 0.55f, transform.right) * head.rotation;
        }

        // ------------------------------------------------------------------ blades
        IEnumerator Blades()
        {
            var set = new List<Transform>(); SceneAudioDirector.PlaySlash();
            for (int i = 0; i < BladeCount; i++) { var b = Shard("ShadowBlade", new Vector3(0.09f, 0.09f, 1.05f)); set.Add(b); }
            // they fan out behind his shoulders ...
            for (float t = 0f; t < 0.38f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                for (int i = 0; i < set.Count; i++) { set[i].position = Fan(i, k); set[i].rotation = Quaternion.LookRotation(Aim(set[i].position)); }
                yield return null;
            }
            // ... and leave one after another, each for the creature with the fewest blades in it
            var foes = Foes(transform.position, 26f); foes.Sort((a, b) => Score(a).CompareTo(Score(b)));
            for (int i = 0; i < set.Count; i++)
            {
                StartCoroutine(Hunt(set[i], foes.Count > 0 ? foes[i % Mathf.Min(foes.Count, 4)] : null));
                for (float t = 0f; t < 0.06f; t += Time.deltaTime) { for (int j = i + 1; j < set.Count; j++) set[j].position = Fan(j, 1f); yield return null; }
            }
        }
        float Score(Health h)
        {
            var cam = Camera.main; Vector3 to = h.transform.position - transform.position; if (_lock != null && _lock.Current != null && _lock.Current.GetComponentInParent<Health>() == h) return -100f;
            return to.magnitude + (cam != null ? Vector3.Angle(cam.transform.forward, to) * 0.15f : 0f);
        }
        Vector3 Fan(int i, float k) { float a = (i - (BladeCount - 1) * 0.5f) * 26f; return transform.position + Vector3.up * 1.35f - transform.forward * 0.45f + transform.rotation * Quaternion.Euler(0f, 0f, -a) * Vector3.up * (1.25f * k); }
        Vector3 Aim(Vector3 from)
        {
            if (_lock != null && _lock.Current != null) return _lock.Current.AimPoint.position - from;
            var cam = Camera.main; return cam != null ? cam.transform.position + cam.transform.forward * 22f - from : transform.forward;
        }

        IEnumerator Hunt(Transform b, Health foe)
        {
            Vector3 dir = Aim(b.position).normalized; var tr = b.gameObject.AddComponent<TrailRenderer>(); tr.time = 0.22f; tr.startWidth = 0.13f; tr.endWidth = 0f; tr.sharedMaterial = AspectAbility.FxMaterial;
            tr.startColor = new Color(0.55f, 0.32f, 1f, 0.8f); tr.endColor = new Color(0.1f, 0.02f, 0.2f, 0f); SceneAudioDirector.PlaySlash();
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                if (foe != null && !foe.IsDead) dir = Vector3.RotateTowards(dir, (Heart(foe) - b.position).normalized, (4f + t * 22f) * Time.deltaTime, 0f);
                float step = 27f * Time.deltaTime; Health hit = null; bool wall = false; Vector3 at = b.position; float near = float.MaxValue;
                foreach (var h in Physics.SphereCastAll(b.position - dir * 0.2f, 0.22f, dir, step + 0.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.transform.IsChildOf(transform.root) || h.distance > near) continue;
                    var hp = h.collider.GetComponentInParent<Health>(); if (hp != null && (hp == _hp || hp.IsDead || hp.GetComponent<LockOnTarget>() == null)) continue;
                    if (h.collider.GetComponentInParent<Dormant.Story.StoryActor>() != null && hp == null) continue;
                    near = h.distance; hit = hp; wall = hp == null; at = h.distance > 0f ? h.point : b.position;
                }
                if (hit != null || wall)
                {
                    if (hit != null) { hit.TakeDamage(BladeDamage, gameObject); SceneAudioDirector.PlayImpact(at); }
                    AspectAbility.Burst(at, Violet, 14, 4f, 0.3f, 0.1f); AspectAbility.Burst(at, Ink, 14, 3f, 0.4f, 0.2f); break;
                }
                b.position += dir * step; b.rotation = Quaternion.LookRotation(dir); yield return null;
            }
            Destroy(b.gameObject);
        }

        // ------------------------------------------------------------------ nightfall
        IEnumerator Nightfall()
        {
            _busy = true; bool fly = Flying; if (!fly) { _combat.ExternalLock = true; _tpc.ControlLocked = true; _tpc.ForcedHorizontalVelocity = Vector3.zero; }
            _hp.SetInvulnerable(1.3f); Vector3 c = transform.position; if (Floor(c + Vector3.up, 30f, out var g)) c = g;
            var pool = Pool(c); GameAudio.PlayAt("Roar_0", c, 0.55f, 60f, 0.5f); CameraShake.Shake(0.12f, 0.5f);
            for (float t = 0f; t < 0.42f; t += Time.deltaTime) { pool.localScale = Vector3.one * (NightRadius * 2.1f * Mathf.SmoothStep(0f, 1f, t / 0.38f)); yield return null; }
            SceneAudioDirector.PlayImpact(c); CameraShake.Shake(0.5f, 0.45f); StartCoroutine(AspectAbility.FlashRoutine(c + Vector3.up * 1.5f, Violet, 11f, 0.7f, 16f));
            AspectAbility.Ring(c + Vector3.up * 0.2f, Violet, 160, 20f, 0.45f, 0.4f);
            for (int ring = 0; ring < 3; ring++)
            {
                float r = 2.4f + ring * 2.7f; int n = 7 + ring * 5; float turn = Random.Range(0f, 90f);
                for (int i = 0; i < n; i++)
                    StartCoroutine(Spike(c + Quaternion.Euler(0f, turn + i * 360f / n + Random.Range(-8f, 8f), 0f) * Vector3.forward * (r + Random.Range(-0.6f, 0.6f)), c, Random.Range(1.5f, 2.9f), ring * 0.07f));
            }
            foreach (var h in Foes(c, NightRadius)) StartCoroutine(Spike(h.transform.position, c, 2.8f, 0.05f));
            Hurt(c + Vector3.up * 0.8f, NightRadius, NightDamage, 0.25f, 3f);
            if (!fly) { _combat.ExternalLock = false; var story = Dormant.Story.StoryDirector.Instance; if (story == null || !story.ControlHeld) _tpc.ControlLocked = false; }
            _busy = false; yield return new WaitForSeconds(1.2f);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.5f) { pool.localScale = Vector3.one * (NightRadius * 2.1f * t); yield return null; }
            Destroy(pool.gameObject);
        }

        IEnumerator Spike(Vector3 at, Vector3 from, float tall, float wait)
        {
            if (wait > 0f) yield return new WaitForSeconds(wait);
            if (!Floor(at + Vector3.up * 2.5f, 6f, out var g)) yield break;
            var cam = Camera.main; if (cam != null) { Vector3 eye = cam.transform.position - g; eye.y = 0f; if (eye.magnitude < 3.2f) tall *= 0.3f; }      // nothing grows into the lens
            Vector3 lean = g - from; lean.y = 0f; var s = Shard("ShadowSpike", new Vector3(0.24f, 0.24f, 1f) * tall); s.rotation = Quaternion.LookRotation(Vector3.up * 1.5f + lean.normalized * 0.55f + Random.insideUnitSphere * 0.2f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.09f) { s.position = g + s.forward * (tall * (t * 0.85f - 0.55f)); yield return null; }
            yield return new WaitForSeconds(Random.Range(0.8f, 1.2f));
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.35f) { s.position = g + s.forward * (tall * (t * 0.85f - 0.55f)); yield return null; }
            Destroy(s.gameObject);
        }

        // ------------------------------------------------------------------ helpers
        static Vector3 Heart(Health h) { var l = h.GetComponent<LockOnTarget>(); return l != null && l.AimPoint != null ? l.AimPoint.position : h.transform.position + Vector3.up; }

        /// <summary>Everything hostile and alive whose body reaches into the circle.</summary>
        List<Health> Foes(Vector3 at, float radius)
        {
            var list = new List<Health>();
            foreach (var t in LockOnTarget.All)
            {
                if (t == null || !t.IsValid) continue; var h = t.GetComponent<Health>(); if (h == null || h == _hp || h.IsDead) continue;
                float body = 0.5f; var cc = t.GetComponent<CharacterController>(); if (cc != null) body = cc.radius * t.transform.lossyScale.x;
                Vector3 d = t.transform.position - at; float dy = Mathf.Abs(d.y); d.y = 0f;
                if (d.magnitude < radius + body && dy < radius) list.Add(h);
            }
            return list;
        }

        int Hurt(Vector3 at, float radius, int damage, float slow, float seconds)
        {
            int n = 0;
            foreach (var h in Foes(at, radius))
            {
                if (!h.TakeDamage(damage, gameObject)) continue; n++; Vector3 p = Heart(h);
                AspectAbility.Burst(p, Violet, 22, 6f, 0.4f, 0.13f); AspectAbility.Burst(p, Ink, 22, 4f, 0.5f, 0.28f);
                var b = h.GetComponent<EnemyBrain>(); if (b != null && !h.IsDead) b.ApplySlow(slow, seconds);
            }
            return n;
        }

        List<Renderer> Body()
        {
            var list = new List<Renderer>();
            foreach (var r in transform.root.GetComponentsInChildren<Renderer>()) if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) list.Add(r);
            return list;
        }

        void FaceView()
        {
            Vector3 f = _lock != null && _lock.Current != null ? _lock.Current.transform.position - transform.position : Camera.main != null ? Camera.main.transform.forward : transform.forward;
            f.y = 0f; if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
        }

        static void Smoke(Vector3 at, int count) { AspectAbility.Burst(at, Ink, count, 3.2f, 0.7f, 0.5f, -0.15f); AspectAbility.Burst(at, new Color(0.55f, 0.32f, 1f, 0.7f), count / 3, 3.5f, 0.5f, 0.1f, -0.2f); }

        static ParticleSystem Streak(Vector3 at)
        {
            var ps = AspectAbility.MakeSystem("BlinkStreak", null, new Color(0.07f, 0.03f, 0.13f, 0.9f)); ps.transform.position = at;
            var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f); m.startSpeed = 0.5f; m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            var e = ps.emission; e.rateOverTime = 0f; e.rateOverDistance = 12f; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.3f; ps.Play(); return ps;
        }

        static Transform Pool(Vector3 at)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "NightPool"; Destroy(q.GetComponent<Collider>()); q.transform.position = at + Vector3.up * 0.08f; q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var r = q.GetComponent<Renderer>(); r.material = new Material(AspectAbility.FxMaterial) { mainTexture = AspectAbility.DiscTexture, color = new Color(0.03f, 0.01f, 0.06f, 0.88f) };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; q.transform.localScale = Vector3.zero; return q.transform;
        }

        /// <summary>A long four-sided splinter of black glass with a violet heart, pointing along +Z.</summary>
        static Transform Shard(string name, Vector3 size)
        {
            if (_shard == null)
            {
                Vector3 a = new Vector3(0f, 0f, 0.62f), z = new Vector3(0f, 0f, -0.38f); Vector3[] r = { new Vector3(0.5f, 0f, -0.1f), new Vector3(0f, 0.5f, -0.1f), new Vector3(-0.5f, 0f, -0.1f), new Vector3(0f, -0.5f, -0.1f) };
                var v = new List<Vector3>(); for (int i = 0; i < 4; i++) { var p = r[i]; var q = r[(i + 1) % 4]; v.Add(a); v.Add(p); v.Add(q); v.Add(z); v.Add(q); v.Add(p); }
                var tri = new int[v.Count]; for (int i = 0; i < tri.Length; i++) tri[i] = i;
                _shard = new Mesh { name = "ShadowShard", vertices = v.ToArray(), triangles = tri }; _shard.RecalculateNormals(); _shard.RecalculateBounds();
            }
            if (_dark == null)
            {
                _dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.03f, 0.018f, 0.05f) }; _dark.SetFloat("_Smoothness", 0.85f); _dark.SetFloat("_Cull", 0f);
                _dark.EnableKeyword("_EMISSION"); _dark.SetColor("_EmissionColor", new Color(0.035f, 0.012f, 0.09f));
            }
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = _shard; g.AddComponent<MeshRenderer>().sharedMaterial = _dark; g.transform.localScale = size; return g.transform;
        }

        void Rune(string text, float seconds) { if (_hud == null) _hud = FindAnyObjectByType<PlayerHUD>(); if (_hud != null) _hud.ShowRune(text, seconds); }
    }
}
