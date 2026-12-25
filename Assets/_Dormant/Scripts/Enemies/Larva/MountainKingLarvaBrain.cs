using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.World;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Mountain King's Larva (v2): a fast quadrupedal melee predator.
    /// EnemyBrain stays on the object (health, rank, soul shards, slow, flash, death, despawn) with ExternalControl = true;
    /// this component moves and fights, the same split as PaleWardenBrain.
    ///
    /// Movement is a CharacterController (no root motion: clips are in place and play at velocity / nominal speed).
    /// Cliff safety: every step probes the ground ahead and refuses moves that would drop more than MaxDrop.
    /// Attacks are LarvaAttack assets (Resources/Enemies/LarvaAttacks); hitbox windows come from their frame data and are
    /// swept between frames. Group play goes through LarvaPack (one committed attacker, never two leaps).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed class MountainKingLarvaBrain : MonoBehaviour
    {
        public enum Mode { Dormant, Idle, Alert, Stalk, Chase, Attack, Leap, Recover, Flinch, Stagger, Dead }

        [Header("Senses")]
        public float detectRadius = 18f, loseRadius = 26f, loseTime = 5f;
        public bool startDormant;

        [Header("Movement (m/s)")]
        public float stalkSpeed = 1.0f, walkSpeed = 1.5f, chaseSpeed = 6.5f, sprintSpeed = 9f;
        public float turnRate = 300f, sprintBeyond = 9f;
        public float flankRadius = 5.5f;

        [Header("Toughness")]
        [Range(0f, 1f)] public float staggerResist = 0.35f;
        public int poiseHits = 3;

        // ---- nominal clip speeds (MountainKingLarva_Events.json)
        const float WalkNominal = 1.5f, RunNominal = 5f, SprintNominal = 9f, StalkNominal = 1f;
        const float MaxDrop = 1.4f, GravityAccel = 28f;

        // ---- references
        EnemyBrain _brain; Health _health; CharacterController _cc; Animator _anim; Transform _model;
        Health _player; Transform _playerT; CharacterController _playerCc; Animator _playerAnim;
        Transform _head, _jaw, _chest, _handL, _handR, _tipL, _tipR, _tail2, _tail5, _tail10;
        LarvaAttack[] _attacks;
        readonly List<(Collider col, float mult, string region)> _hurt = new List<(Collider, float, string)>();
        Collider _mouthHurt;

        // ---- state
        public Mode State { get; private set; } = Mode.Idle;
        public bool IsDead => State == Mode.Dead;
        float _modeTime, _vy, _lastSeen = -99f, _speed;
        Vector3 _spawn; int _flankSign = 1; float _nextFlankFlip;
        string _animState = ""; float _animRate = 1f;
        readonly Dictionary<LarvaAttack, float> _ready = new Dictionary<LarvaAttack, float>();
        LarvaAttack _last;
        float _stuckTime; Vector3 _lastPos;
        int _poise; float _poiseReset;

        // ---- current attack
        LarvaAttack _atk; float _atkFrame; Vector3 _atkDir; bool _connected, _committed;
        Vector3 _leapFrom, _leapTo; float _leapT; bool _leapAir;
        readonly Dictionary<string, (Vector3 a, Vector3 b)> _prevHit = new Dictionary<string, (Vector3, Vector3)>();
        bool _mouthOpen;
        float _hitStopUntil;
        static readonly Collider[] Overlaps = new Collider[24];
        static readonly RaycastHit[] RayHits = new RaycastHit[16];

        // ================================================================================================= setup
        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
            _cc = GetComponent<CharacterController>();
            _anim = GetComponentInChildren<Animator>();
            _model = _anim != null ? _anim.transform : transform;
            if (_brain != null) _brain.ExternalControl = true;
            _anim.applyRootMotion = false;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in _model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
            _head = B("Head"); _jaw = B("Jaw"); _chest = B("Chest"); _handL = B("Hand.L"); _handR = B("Hand.R");
            _tipL = B("Finger2_2.L"); _tipR = B("Finger2_2.R"); _tail2 = B("Tail02"); _tail5 = B("Tail05"); _tail10 = B("Tail10");
            AddHurtboxes(B);

            var ev = _anim.GetComponent<LarvaAnimEvents>() ?? _anim.gameObject.AddComponent<LarvaAnimEvents>();
            ev.brain = this;

            _attacks = Resources.LoadAll<LarvaAttack>("Enemies/LarvaAttacks");
            _health.DamageFilter = FilterDamage;
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            _spawn = transform.position; _lastPos = transform.position;
            State = startDormant ? Mode.Dormant : Mode.Idle;
            LarvaPack.All.Add(this);
        }

        void OnDestroy() { LarvaPack.All.Remove(this); LarvaPack.Release(this, true); }
        void OnDisable() { if (_atk != null) EndAttack(); LarvaPack.Release(this, false); }   // a despawned / pooled larva never keeps the attack token

        void FindPlayer()
        {
            if (_player != null) return;
            GameObject go = null;                                   // more than one object can carry the tag: take the one with Health
            foreach (var g in GameObject.FindGameObjectsWithTag("Player")) if (g.GetComponent<Health>() != null) { go = g; break; }
            if (go == null) return;
            _player = go.GetComponent<Health>(); _playerT = go.transform; _playerCc = go.GetComponent<CharacterController>();
            _playerAnim = go.GetComponentInChildren<Animator>();
        }

        // hurtboxes: simplified capsules / spheres on the bones (never the render mesh)
        void AddHurtboxes(System.Func<string, Transform> B)
        {
            Capsule("Torso", B("Spine2"), B("Spine1"), B("Chest"), 0.30f, 1.0f, Vector3.zero);
            Capsule("Underside", B("Pelvis"), B("Pelvis"), B("Spine2"), 0.17f, 1.3f, new Vector3(0f, -0.22f, 0f));
            Capsule("Spine", B("Spine3"), B("Spine1"), B("Neck1"), 0.16f, 0.6f, new Vector3(0f, 0.24f, 0f));
            Sphere("Head", B("Head"), 0.20f, 1.4f, 0.12f);
            _mouthHurt = Sphere("Mouth", B("Jaw"), 0.16f, 1.75f, 0.18f); _mouthHurt.enabled = false;
            foreach (var s in new[] { ".L", ".R" })
            {
                Capsule("Forelimb", B("UpperArm" + s), B("UpperArm" + s), B("Forearm" + s), 0.12f, 0.9f, Vector3.zero);
                Capsule("Forelimb", B("Forearm" + s), B("Forearm" + s), B("Hand" + s), 0.11f, 0.9f, Vector3.zero);
                Capsule("Hindlimb", B("Thigh" + s), B("Thigh" + s), B("Foot" + s), 0.13f, 1.0f, Vector3.zero);
            }
            Capsule("Tail", B("Tail02"), B("Tail01"), B("Tail04"), 0.13f, 0.5f, Vector3.zero);
            Capsule("Tail", B("Tail05"), B("Tail04"), B("Tail07"), 0.10f, 0.5f, Vector3.zero);
            Capsule("Tail", B("Tail08"), B("Tail07"), B("Tail10"), 0.07f, 0.5f, Vector3.zero);
        }

        Collider Capsule(string region, Transform parent, Transform a, Transform b, float r, float mult, Vector3 worldOffset)
        {
            if (parent == null || a == null || b == null) return null;
            var go = new GameObject("Hurt_" + region); go.transform.SetParent(parent, false);
            Vector3 pa = a.position + worldOffset, pb = b.position + worldOffset;
            go.transform.position = (pa + pb) * 0.5f; go.transform.up = (pb - pa).normalized;
            var c = go.AddComponent<CapsuleCollider>(); c.isTrigger = true; c.direction = 1; c.radius = r; c.height = (pb - pa).magnitude + 2f * r;
            _hurt.Add((c, mult, region));
            return c;
        }

        Collider Sphere(string region, Transform bone, float r, float mult, float forward)
        {
            if (bone == null) return null;
            var go = new GameObject("Hurt_" + region); go.transform.SetParent(bone, false);
            go.transform.position = bone.position + transform.forward * forward;
            var c = go.AddComponent<SphereCollider>(); c.isTrigger = true; c.radius = r;
            _hurt.Add((c, mult, region));
            return c;
        }

        // the player's sword is a volume overlap; the hurtbox nearest its strike point decides the multiplier
        int FilterDamage(int amount, GameObject src)
        {
            if (src == null || _hurt.Count == 0) return amount;
            Vector3 strike = src.transform.position + Vector3.up * 1.1f + src.transform.forward * 1.3f;
            float best = float.MaxValue, mult = 1f;
            foreach (var h in _hurt)
            {
                if (h.col == null || !h.col.enabled) continue;
                float d = (h.col.ClosestPoint(strike) - strike).sqrMagnitude;
                if (d < best) { best = d; mult = h.mult; }
            }
            return Mathf.Max(1, Mathf.RoundToInt(amount * mult));
        }

        // ================================================================================================= update
        void Update()
        {
            if (State == Mode.Dead) return;
            FindPlayer();
            float dt = Time.deltaTime * (_brain != null ? _brain.SlowFactor : 1f);
            if (Time.unscaledTime < _hitStopUntil) { _anim.speed = 0f; return; }
            _modeTime += dt;
            if (Time.time > _poiseReset) _poise = 0;

            float dist = _playerT != null ? Flat(_playerT.position - transform.position).magnitude : 999f;
            bool sees = _player != null && !_player.IsDead && dist < detectRadius && LineOfSight();
            if (sees) _lastSeen = Time.time;

            switch (State)
            {
                case Mode.Dormant: Play("Idle", 1f); if (sees && dist < detectRadius * 0.6f) Enter(Mode.Alert); Gravity(dt); break;
                case Mode.Idle: TickIdle(dt, sees); break;
                case Mode.Alert: Play("Stagger", 1f); FaceTowards(_playerT.position, turnRate, dt); Gravity(dt); if (_modeTime > 0.55f) Enter(Mode.Chase); break;
                case Mode.Chase:
                case Mode.Stalk: TickHunt(dt, dist); break;
                case Mode.Attack: TickAttack(dt); break;
                case Mode.Leap: TickLeap(dt); break;
                case Mode.Recover: Play("Idle", 1f); Gravity(dt); if (_modeTime > _recoverFor) Enter(Mode.Chase); break;
                case Mode.Flinch: Gravity(dt); if (_modeTime > 0.33f) Enter(Mode.Chase); break;
                case Mode.Stagger: Gravity(dt); if (_modeTime > 0.8f) Enter(Mode.Chase); break;
            }
            if (_anim.speed != _animRate) _anim.speed = _animRate;
        }

        float _recoverFor;

        void Enter(Mode m)
        {
            if (State == Mode.Attack || State == Mode.Leap) EndAttack();
            State = m; _modeTime = 0f;
            switch (m)
            {
                case Mode.Flinch: Play(Random.value < 0.5f ? "HitL" : "HitR", 1f, 0.05f); break;
                case Mode.Stagger: Play("Stagger", 1f, 0.05f); break;
            }
        }

        void TickIdle(float dt, bool sees)
        {
            Gravity(dt);
            Play("Idle", 1f);
            if (sees) Enter(Mode.Alert);
        }

        // ------------------------------------------------------------------------------------------------- hunting
        void TickHunt(float dt, float dist)
        {
            if (_player == null || _player.IsDead || Time.time - _lastSeen > loseTime && dist > loseRadius) { Enter(Mode.Idle); return; }
            Vector3 toP = Flat(_playerT.position - transform.position); Vector3 dir = toP.normalized;
            float angle = Vector3.SignedAngle(transform.forward, dir, Vector3.up);

            // the pack's primary attacker presses; the others flank and only punish a player who steps behind them
            bool primary = LarvaPack.IsPrimary(this, _playerT.position);
            var atk = ChooseAttack(dist, angle, primary);
            if (atk != null && LarvaPack.TryCommit(this, atk.kind == LarvaAttack.Kind.Leap)) { StartAttack(atk); return; }

            bool waiting = !primary || LarvaPack.CommittedCount > 0;
            Vector3 goal; float speed;
            if (waiting && dist < 8f)
            {
                if (Time.time > _nextFlankFlip) { _flankSign = Random.value < 0.5f ? -1 : 1; _nextFlankFlip = Time.time + Random.Range(2f, 4f); }
                Vector3 side = Vector3.Cross(Vector3.up, dir) * _flankSign;
                goal = _playerT.position - dir * flankRadius + side * 2.5f; speed = dist < flankRadius - 1f ? walkSpeed : stalkSpeed * 1.4f;
                State = Mode.Stalk;
            }
            else
            {
                goal = _playerT.position - dir * 1.7f;
                speed = dist > sprintBeyond ? sprintSpeed : dist > 4f ? chaseSpeed : walkSpeed;
                State = Mode.Chase;
            }
            Vector3 want = Flat(goal - transform.position);
            if (want.magnitude < 0.3f) speed = 0f;

            // big angle and slow: turn in place first (no instant spins)
            if (Mathf.Abs(angle) > 70f && dist < 6f)
            {
                FaceTowards(_playerT.position, 150f, dt); Gravity(dt);
                Play(angle > 0 ? "TurnR" : "TurnL", 1f); _speed = 0f; return;
            }
            MoveSteered(want.normalized, speed, dt);
            FaceMove(want.sqrMagnitude > 0.01f ? want.normalized : dir, dt);
        }

        LarvaAttack ChooseAttack(float dist, float angle, bool primary)
        {
            if (_attacks == null || _attacks.Length == 0 || _player == null) return null;
            float rearAngle = 180f - Mathf.Abs(angle);
            float total = 0f; var pick = new List<(LarvaAttack a, float w)>();
            foreach (var a in _attacks)
            {
                if (_ready.TryGetValue(a, out var t) && Time.time < t) continue;
                if (!primary && a.zone != LarvaAttack.Zone.Rear) continue;
                if (dist < a.minRange || dist > a.maxRange) continue;
                if (a.zone == LarvaAttack.Zone.Front && Mathf.Abs(angle) > a.maxAngle) continue;
                if (a.zone == LarvaAttack.Zone.Rear && rearAngle > a.maxAngle) continue;
                if (a.kind == LarvaAttack.Kind.Leap && !LandingOk(_playerT.position, out _)) continue;
                float w = a.weight * (a == _last ? 0.35f : 1f);       // avoid repeating the same attack
                pick.Add((a, w)); total += w;
            }
            if (pick.Count == 0) return null;
            float r = Random.value * total;
            foreach (var p in pick) { r -= p.w; if (r <= 0f) return p.a; }
            return pick[pick.Count - 1].a;
        }

        // ------------------------------------------------------------------------------------------------- attacks
        void StartAttack(LarvaAttack a)
        {
            _atk = a; _atkFrame = 0f; _connected = false; _committed = false; _prevHit.Clear();
            // a rear attack (tail sweep) keeps the body where it is; front attacks aim at the player
            _atkDir = a.zone == LarvaAttack.Zone.Rear ? transform.forward : Flat(_playerT.position - transform.position).normalized;
            _ready[a] = Time.time + a.cooldown; _last = a;
            State = a.kind == LarvaAttack.Kind.Leap ? Mode.Leap : Mode.Attack; _modeTime = 0f;
            _leapAir = false;
            Play(a.kind == LarvaAttack.Kind.Leap ? "LeapWindup" : a.state, 1f, 0.06f);
            if (a.mouthVulnerableInTelegraph) SetMouthOpen(true);
        }

        void EndAttack()
        {
            if (_atk != null) LarvaPack.Release(this, _atk.kind == LarvaAttack.Kind.Leap);
            SetMouthOpen(false);
            _atk = null;
        }

        void TickAttack(float dt)
        {
            var a = _atk; _atkFrame += dt * 30f;
            int f = Mathf.FloorToInt(_atkFrame);
            if (f < a.commitFrame && _playerT != null && a.zone == LarvaAttack.Zone.Front)
            {
                Vector3 want = Flat(_playerT.position - transform.position).normalized;
                _atkDir = Vector3.RotateTowards(_atkDir, want, a.trackSpeed * Mathf.Deg2Rad * dt, 0f);
            }
            else if (!_committed) { _committed = true; if (a.mouthVulnerableInTelegraph) SetMouthOpen(false); }
            else if (a.lockedTurn > 0f && _playerT != null && a.zone == LarvaAttack.Zone.Front)
                _atkDir = Vector3.RotateTowards(_atkDir, Flat(_playerT.position - transform.position).normalized, a.lockedTurn * Mathf.Deg2Rad * dt, 0f);
            FaceDir(_atkDir, 900f, dt);

            if (a.moveDistance > 0f && f >= a.moveStart && f < a.moveEnd)
                MoveSafe(_atkDir * (a.moveDistance / Mathf.Max(1, a.moveEnd - a.moveStart) * 30f * dt));
            Gravity(dt);
            if (f >= a.activeStart && f < a.activeEnd) CheckHits(a);
            if (f >= a.totalFrames) { _recoverFor = _connected ? 0.15f : 0.35f; EndAttack(); State = Mode.Recover; _modeTime = 0f; }
        }

        // the leap: windup (target fixed at launch), validated landing, a ballistic arc with no mid-air tracking
        void TickLeap(float dt)
        {
            var a = _atk;
            if (!_leapAir)
            {
                _atkFrame += dt * 30f;
                if (_atkFrame < a.commitFrame && _playerT != null) { _atkDir = Flat(_playerT.position - transform.position).normalized; FaceDir(_atkDir, a.trackSpeed, dt); }
                Gravity(dt);
                if (_atkFrame >= 21f)
                {
                    if (_playerT == null || !LandingOk(_playerT.position, out var land)) { EndAttack(); Enter(Mode.Chase); return; }
                    _leapFrom = transform.position; _leapTo = land; _leapT = 0f; _leapAir = true;
                    _atkDir = Flat(_leapTo - _leapFrom).normalized;
                    Play("LeapAir", 1f, 0.03f);
                }
                return;
            }
            _leapT += dt / Mathf.Max(0.1f, a.airTime);
            float t = Mathf.Clamp01(_leapT);
            Vector3 p = Vector3.Lerp(_leapFrom, _leapTo, t) + Vector3.up * (4f * a.arcHeight * t * (1f - t));
            MoveTo(p);
            FaceDir(_atkDir, 0f, dt);
            CheckHits(a);
            if (t >= 1f || (_cc.isGrounded && t > 0.5f))
            {
                Play("LeapLand", 1f, 0.03f);
                _recoverFor = 0.6f + (_connected ? 0f : a.missRecovery);
                EndAttack(); State = Mode.Recover; _modeTime = 0f;
                CameraShake.Shake(0.05f, 0.15f);
            }
        }

        /// <summary>The landing must be solid, walkable, not a drop off the map, and reachable without a wall in the way.</summary>
        bool LandingOk(Vector3 target, out Vector3 land)
        {
            land = target;
            Vector3 from = transform.position;
            float d = Flat(target - from).magnitude;
            if (!Physics.Raycast(target + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.7f || Mathf.Abs(hit.point.y - from.y) > 1.6f) return false;
            land = hit.point - Flat(target - from).normalized * Mathf.Min(1.2f, d * 0.2f);      // stop short of the player
            if (!Physics.Raycast(land + Vector3.up * 3f, Vector3.down, out var h2, 8f, ~0, QueryTriggerInteraction.Ignore)) return false;
            land = h2.point;
            for (int i = 0; i < 8; i++)                                                            // no cliff right next to it
            {
                Vector3 o = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 1.2f;
                if (!Physics.Raycast(land + o + Vector3.up * 2f, Vector3.down, out var h3, 5f, ~0, QueryTriggerInteraction.Ignore) || land.y - h3.point.y > MaxDrop) return false;
            }
            Vector3 c = from + Vector3.up * 1.0f, e = land + Vector3.up * 1.0f;                     // no wall between
            if (Physics.SphereCast(c, 0.4f, (e - c).normalized, out var wall, (e - c).magnitude - 0.5f, ~0, QueryTriggerInteraction.Ignore) && !IsMineOrPlayer(wall.collider)) return false;
            return true;
        }

        // ------------------------------------------------------------------------------------------------- hits
        void CheckHits(LarvaAttack a)
        {
            if (_connected || _player == null) return;
            foreach (var id in a.hitboxes)
            {
                if (!HitVolume(id, out var p0, out var p1, out var r)) continue;
                // swept: this frame's volume plus the path its tip travelled since the last frame
                bool hit = Touches(p0, p1, r);
                if (!hit && _prevHit.TryGetValue(id, out var prev)) hit = Touches(prev.b, p1, r);
                _prevHit[id] = (p0, p1);
                if (hit) { DealDamage(a); return; }
            }
        }

        bool HitVolume(string id, out Vector3 a, out Vector3 b, out float r)
        {
            a = b = Vector3.zero; r = 0.2f;
            switch (id)
            {
                case "ClawL": if (_handL == null) return false; a = _handL.position; b = Tip(_handL, _tipL); r = 0.22f; return true;
                case "ClawR": if (_handR == null) return false; a = _handR.position; b = Tip(_handR, _tipR); r = 0.22f; return true;
                case "Jaw": if (_head == null) return false; a = _head.position; b = _head.position + transform.forward * 0.45f - Vector3.up * 0.15f; r = 0.32f; return true;
                case "Tail": if (_tail2 == null || _tail10 == null) return false; a = _tail5.position; b = _tail10.position; r = 0.24f; return true;
                case "Leap": if (_chest == null) return false; a = _chest.position; b = _chest.position + transform.forward * 0.5f; r = 0.7f; return true;
            }
            return false;
        }

        static Vector3 Tip(Transform hand, Transform finger) => finger == null ? hand.position : finger.position + (finger.position - hand.position).normalized * 0.15f;

        bool Touches(Vector3 a, Vector3 b, float r)
        {
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, Overlaps, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) if (Overlaps[i].GetComponentInParent<Health>() == _player) return true;
            return false;
        }

        void DealDamage(LarvaAttack a)
        {
            if (!_player.TakeDamage(a.damage, gameObject)) return;       // roll i-frames are respected by Health
            _connected = true;
            _hitStopUntil = Time.unscaledTime + a.hitStopMs / 1000f;
            if (a.cameraShake > 0f) CameraShake.Shake(a.cameraShake, 0.2f);
            if (a.knockback > 0f) StartCoroutine(Knockback(_playerT.position - transform.position, a.knockback));
        }

        IEnumerator Knockback(Vector3 dir, float metres)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = transform.forward; dir.Normalize();
            float t = 0f, dur = 0.18f;
            while (t < dur && _playerCc != null) { float dt = Time.deltaTime; t += dt; if (_playerCc.enabled) _playerCc.Move(dir * (metres / dur) * dt); yield return null; }
        }

        // ------------------------------------------------------------------------------------------------- damage taken
        void OnDamaged(int amount, GameObject src)
        {
            if (State == Mode.Dead || _health.IsDead) return;
            if (State == Mode.Dormant || State == Mode.Idle) { Enter(Mode.Alert); return; }
            _poise++; _poiseReset = Time.time + 2f;
            bool committedActive = (State == Mode.Attack && _committed) || (State == Mode.Leap && _leapAir);
            if (committedActive) return;                                  // no flinch out of a committed strike
            if (_poise >= poiseHits) { _poise = 0; Enter(Mode.Stagger); return; }
            if (Random.value >= staggerResist) Enter(Mode.Flinch);
        }

        void OnDied()
        {
            EndAttack();
            State = Mode.Dead; _animRate = 1f; _anim.speed = 1f;
            Play("DeathSide", 1f, 0.08f);
            foreach (var h in _hurt) if (h.col != null) h.col.enabled = false;
            LarvaPack.All.Remove(this);
        }

        // ------------------------------------------------------------------------------------------------- events (feedback)
        public void OnFootstep(string limb) { }
        public void OnVocal(string kind) { }
        public void OnLandEvent() { }
        public void SetMouthOpen(bool open) { _mouthOpen = open; if (_mouthHurt != null) _mouthHurt.enabled = open; }

        // ================================================================================================= movement
        void MoveSteered(Vector3 dir, float speed, float dt)
        {
            if (speed <= 0.01f) { Gravity(dt); _speed = 0f; LocoAnim(0f); return; }
            // walls: slide along them; cliffs: refuse the step
            Vector3 c = transform.position + Vector3.up * 0.9f;
            if (Physics.SphereCast(c, 0.5f, dir, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && !IsMineOrPlayer(hit.collider)
                && hit.normal.y < 0.5f)                                                       // a slope or a stair ramp is not a wall
                dir = Vector3.ProjectOnPlane(dir, Flat(hit.normal).normalized).normalized;
            if (!GroundAhead(dir, 1.0f)) { dir = Vector3.Cross(Vector3.up, dir) * _flankSign; if (!GroundAhead(dir, 1.0f)) { dir = Vector3.zero; _flankSign = -_flankSign; } }
            Vector3 v = dir * speed;
            _speed = Mathf.MoveTowards(_speed, v.magnitude, 18f * dt);
            MoveSafe(dir * _speed * dt);
            Gravity(dt);
            LocoAnim(_speed);
            // stuck: pick the other flank
            if ((transform.position - _lastPos).sqrMagnitude < 0.0004f && speed > 0.5f) { _stuckTime += dt; if (_stuckTime > 1.2f) { _flankSign = -_flankSign; _stuckTime = 0f; } }
            else _stuckTime = 0f;
            _lastPos = transform.position;
        }

        bool GroundAhead(Vector3 dir, float dist)
        {
            if (dir.sqrMagnitude < 1e-4f) return true;
            Vector3 p = transform.position + dir.normalized * dist + Vector3.up * 1.5f;
            return Physics.Raycast(p, Vector3.down, out var h, 1.5f + MaxDrop, ~0, QueryTriggerInteraction.Ignore) && h.normal.y > 0.55f;
        }

        void MoveSafe(Vector3 delta)
        {
            Vector3 d = Flat(delta);
            if (d.sqrMagnitude > 1e-8f && !GroundAhead(d.normalized, 0.8f)) return;   // never walk or lunge off an edge
            _cc.Move(d);
        }

        void MoveTo(Vector3 p)
        {
            Vector3 d = p - transform.position;
            _cc.Move(d);
        }

        void Gravity(float dt)
        {
            if (_cc.isGrounded) _vy = -2f; else _vy = Mathf.Max(_vy - GravityAccel * dt, -30f);
            _cc.Move(new Vector3(0f, _vy * dt, 0f));
        }

        void LocoAnim(float v)
        {
            if (v < 0.15f) Play("Idle", 1f);
            else if (State == Mode.Stalk && v < 1.6f) Play("Stalk", Mathf.Clamp(v / StalkNominal, 0.6f, 1.6f));
            else if (v < 2.6f) Play("Walk", Mathf.Clamp(v / WalkNominal, 0.6f, 1.6f));
            else if (v < 7.2f) Play("Run", Mathf.Clamp(v / RunNominal, 0.6f, 1.5f));
            else Play("Sprint", Mathf.Clamp(v / SprintNominal, 0.7f, 1.3f));
        }

        void FaceMove(Vector3 dir, float dt) => FaceDir(dir, turnRate, dt);

        void FaceTowards(Vector3 p, float rate, float dt) => FaceDir(Flat(p - transform.position).normalized, rate, dt);

        void FaceDir(Vector3 dir, float rate, float dt)
        {
            dir = Flat(dir); if (dir.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = rate <= 0f ? transform.rotation : Quaternion.RotateTowards(transform.rotation, target, rate * dt);
        }

        bool LineOfSight()
        {
            if (_head == null || _playerT == null) return true;
            Vector3 a = _head.position, b = _playerT.position + Vector3.up * 1.2f;
            // other larvae and characters never block the view: only the world does
            int n = Physics.RaycastNonAlloc(a, (b - a).normalized, RayHits, (b - a).magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = RayHits[i].collider;
                if (IsMineOrPlayer(c) || c.GetComponentInParent<MountainKingLarvaBrain>() != null || c.GetComponentInParent<Health>() != null) continue;
                return false;
            }
            return true;
        }

        bool IsMineOrPlayer(Collider c) => c.transform.IsChildOf(transform) || (_player != null && c.GetComponentInParent<Health>() == _player);

        void Play(string state, float rate, float fade = 0.15f)
        {
            _animRate = rate;
            if (_animState == state) return;
            _animState = state;
            _anim.CrossFadeInFixedTime(state, fade);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            foreach (var id in new[] { "ClawL", "ClawR", "Jaw", "Tail", "Leap" })
                if (Application.isPlaying && HitVolume(id, out var a, out var b, out var r)) { Gizmos.DrawWireSphere(a, r); Gizmos.DrawWireSphere(b, r); }
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, detectRadius);
            if (_leapAir) { Gizmos.color = Color.cyan; Gizmos.DrawLine(_leapFrom, _leapTo); }
        }
#endif
    }
}
