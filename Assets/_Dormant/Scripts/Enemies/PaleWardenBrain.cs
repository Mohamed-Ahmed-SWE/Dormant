using System.Collections.Generic;
using Dormant.Combat;
using Dormant.World;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// The Pale Warden's own behaviour: a stalking ambush predator instead of a beeline chaser.
    /// EnemyBrain stays on the object for health, rank, soul reward, slow (Frost Lance), death and despawn,
    /// but with ExternalControl = true it no longer moves or attacks; this component does.
    ///
    /// Distance bands (2.75 m Warden): unaware > 14 m | alert once | stalk 6-14 m (circles, pauses, closes slowly)
    /// | close-in 3.5-6 m (bounding burst or lunge) | melee < 3.5 m (attacks or repositions) | rear < 3 m (tail sweep / pivot).
    ///
    /// Animation Events it listens to (via WardenAnimEvents on the model):
    ///   HitboxOn/HitboxOff(ClawL|ClawR|ClawL,ClawR|Tail)  TrailOn/TrailOff(L|R|LR|Tail)  Glint(L|R|LR)
    ///   Impact(Lunge|Overhead|TailSweep)  Footstep(limb)  Hiss
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PaleWardenBrain : MonoBehaviour
    {
        enum Mode { Unaware, Alert, Stalk, Burst, Brake, Melee, Attack, Backstep, Stagger, Dead }

        // ---- tuning (sizes are for the 2.75 m Warden) ----
        const float DetectRadius = 14f, LoseRadius = 22f, LoseTime = 5f;
        const float StalkMin = 6f, CloseIn = 6f, MeleeRange = 3.5f, RearRange = 3f;
        const float StrafeSpeed = 1.2f, PatrolSpeed = 0.8f, BurstSpeed = 5f, MeleeShuffleSpeed = 1.3f;
        const float MoveTurnRate = 170f, TurnInPlaceRate = 170f, PivotRate = 300f, TurnInPlaceAbove = 60f;
        const float StaggerResist = 0.7f;
        const float NativeProwl = 1.0f, NativeBurst = 4.5f, NativeStrafe = 1.2f, NativeTurn = 120f;
        const int AlertFrames = 24, BrakeFrames = 9, BackstepFrames = 15, StaggerFrames = 30;

        static readonly int MoveXHash = Animator.StringToHash("MoveX"), MoveZHash = Animator.StringToHash("MoveZ");
        static readonly int LocoRateHash = Animator.StringToHash("LocoRate"), TurnHash = Animator.StringToHash("Turn");
        static readonly int TurnRateHash = Animator.StringToHash("TurnRate"), ActionHash = Animator.StringToHash("Action");
        static readonly int ActionIdHash = Animator.StringToHash("ActionId"), AttackHash = Animator.StringToHash("Attack");
        static readonly int AttackIdHash = Animator.StringToHash("AttackId"), AttackRateHash = Animator.StringToHash("AttackRate");
        static readonly int HitHash = Animator.StringToHash("Hit"), FlinchHash = Animator.StringToHash("Flinch");

        // ---- references ----
        EnemyBrain _brain; Health _health; CharacterController _cc; Animator _anim;
        Transform _model, _head, _neck1, _spine1, _fingersL, _fingersR, _handL, _handR, _tail3, _tail4, _tail5;
        Vector3 _headFwdLocal, _neckFwdLocal, _fingersBaseScaleL = Vector3.one, _fingersBaseScaleR = Vector3.one;
        public WardenFx Fx { get; private set; }
        WardenAttack[] _attacks;
        Health _player; CharacterController _playerCc; Animator _playerAnim; Renderer[] _playerRenderers;

        // ---- state ----
        Mode _mode = Mode.Unaware;
        float _modeTime;           // seconds in mode (slow-scaled)
        float _vy;
        Vector3 _spawn, _patrolTarget; float _patrolWaitUntil;
        bool _alerted; float _lastSeen = -99f;
        int _strafeSign = 1; float _stalkRadius = 9f, _nextMeasure, _measureUntil;
        float _burstSpeed;
        float _nextAttackTime; int _attacksInRow, _playerHitsInRow;
        readonly List<WardenAttack> _recent = new List<WardenAttack>();
        float _resetUntil;         // strafe-reset after a combo
        float _yawRate, _lean;
        Vector3 _lastPos; float _stuckTime;
        bool _turning; int _turnDir;

        // attack instance
        WardenAttack _atk; float _atkFrame; Vector3 _atkDir; float _atkMoveDist; bool _atkConnected, _gapShort, _thirdPending, _chained;
        bool _vulnerable;
        float _commitAt, _holdLeft, _holdFrame, _rollHold;
        bool _rollChecked, _rollRead, _feintChecked, _chainChecked, _lungeAfterBackstep;
        int _chainCount;
        Dormant.Player.PlayerCombat _playerCombat;
        float _hitStopUntil;       // unscaled
        float _flashUntil;
        float _smearUntil;
        readonly List<Hitbox> _hitboxes = new List<Hitbox>();
        bool _hitThisSwipe;
        static readonly Collider[] Overlaps = new Collider[16];

        sealed class Hitbox { public string id; public Vector3 a0, b0; public float r; }

        float SlowFactor => _brain != null ? _brain.SlowFactor : 1f;
        bool HitStopped => Time.unscaledTime < _hitStopUntil;
        float Hp01 => _health != null ? _health.Current / (float)Mathf.Max(1, _health.Max) : 1f;

        // =====================================================================================================
        // setup (called by CreatureVisuals right after the model is instantiated, before it animates)
        // =====================================================================================================
        public void Init(Transform model)
        {
            _model = model;
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
            _cc = GetComponent<CharacterController>();
            _anim = model.GetComponentInChildren<Animator>();
            if (_brain != null) _brain.ExternalControl = true;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
            _head = B("Head"); _neck1 = B("Neck1"); _spine1 = B("Spine1");
            _fingersL = B("Fingers.L"); _fingersR = B("Fingers.R"); _handL = B("Hand.L"); _handR = B("Hand.R");
            _tail3 = B("Tail3"); _tail4 = B("Tail4"); _tail5 = B("Tail5");
            if (_fingersL != null) { _fingersBaseScaleL = _fingersL.localScale; _fingersBaseScaleR = _fingersR.localScale; }

            // claw tips: exact, from the mesh bind pose (Blender rest positions, converted: Unity = (-x, z, -y))
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            Vector3[] tipsL = TipsLocal(smr, _fingersL, BlenderTipsL);
            Vector3[] tipsR = TipsLocal(smr, _fingersR, BlenderTipsR);
            _headFwdLocal = BindDir(smr, _head, Vector3.forward);
            _neckFwdLocal = BindDir(smr, _neck1, Vector3.forward);

            var limbs = new Dictionary<string, Transform>
            { { "UpperArm.L", _fingersL }, { "UpperArm.R", _fingersR }, { "Thigh.L", B("Foot.L") }, { "Thigh.R", B("Foot.R") } };
            Fx = new WardenFx(model, _fingersL, _fingersR, _handL, _handR, tipsL, tipsR, _tail5, limbs);

            AddHurtboxes(bones, smr);

            var ev = _anim.gameObject.GetComponent<WardenAnimEvents>();
            if (ev == null) ev = _anim.gameObject.AddComponent<WardenAnimEvents>();
            ev.brain = this;

            _attacks = Resources.LoadAll<WardenAttack>("Enemies/PaleWardenAttacks");
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        // Blender world-space claw tips (rest pose) of the v3 redesign (PaleWarden_v2.blend, V3 claws)
        static readonly Vector3[] BlenderTipsL =
        { new Vector3(1.425f, -2.876f, 0.050f), new Vector3(1.780f, -2.977f, -0.080f), new Vector3(2.179f, -2.978f, -0.080f), new Vector3(2.541f, -2.882f, 0.060f) };
        static readonly Vector3[] BlenderTipsR =
        { new Vector3(-1.426f, -2.876f, 0.050f), new Vector3(-1.756f, -3.045f, 0.125f), new Vector3(-2.178f, -2.976f, -0.080f), new Vector3(-2.541f, -2.882f, 0.060f) };

        static int BoneIndex(SkinnedMeshRenderer smr, Transform bone)
        {
            if (smr == null || bone == null) return -1;
            var bones = smr.bones;
            for (int i = 0; i < bones.Length; i++) if (bones[i] == bone) return i;
            return -1;
        }
        static Vector3[] TipsLocal(SkinnedMeshRenderer smr, Transform bone, Vector3[] blender)
        {
            var res = new Vector3[blender.Length];
            int i = BoneIndex(smr, bone);
            for (int k = 0; k < blender.Length; k++)
            {
                var b = blender[k];
                var meshPt = new Vector3(-b.x, b.z, -b.y);
                res[k] = i >= 0 ? smr.sharedMesh.bindposes[i].MultiplyPoint3x4(meshPt) : Vector3.zero;
            }
            return res;
        }
        static Vector3 BindDir(SkinnedMeshRenderer smr, Transform bone, Vector3 meshDir)
        {
            int i = BoneIndex(smr, bone);
            return i >= 0 ? smr.sharedMesh.bindposes[i].MultiplyVector(meshDir).normalized : Vector3.forward;
        }

        void Start()
        {
            _spawn = transform.position; _lastPos = transform.position;
            _patrolTarget = _spawn;
            var lockOn = GetComponent<LockOnTarget>();
            if (lockOn != null && lockOn.AimPoint != null) lockOn.AimPoint.localPosition = new Vector3(0f, 1.75f, 0.45f);   // chest, not feet
            _cc.slopeLimit = 50f; _cc.stepOffset = 0.45f;
        }

        void OnDestroy()
        {
            if (_health != null) { _health.Damaged -= OnDamaged; _health.Died -= OnDied; }
            RestorePlayerAnim();
        }

        // =====================================================================================================
        // per-frame
        // =====================================================================================================
        void Update()
        {
            if (_anim == null || _mode == Mode.Dead) return;
            FindPlayer();

            if (HitStopped) { _anim.speed = 0f; return; }
            RestorePlayerAnim();
            float slow = SlowFactor;
            _anim.speed = slow;
            float dt = Time.deltaTime * slow;
            _modeTime += dt;

            Vector3 velocity = Vector3.zero; Vector3 face = transform.forward; bool allowTurnInPlace = true; float turnRate = MoveTurnRate;
            Think(dt, ref velocity, ref face, ref allowTurnInPlace, ref turnRate);

            // --- steering, turning, movement ---
            if (velocity.sqrMagnitude > 0.01f && _mode != Mode.Attack && _mode != Mode.Backstep)
                velocity = Steer(velocity);
            Turn(face, dt, allowTurnInPlace && velocity.sqrMagnitude < 0.04f, turnRate);
            Vector3 motion = velocity * dt;
            if (_cc.isGrounded && _vy < 0f) _vy = -2f; else _vy -= 20f * Time.deltaTime;
            motion.y = _vy * Time.deltaTime;
            if (_cc.enabled) _cc.Move(motion);
            DriveLocomotion(velocity, dt);
            TrackStuck(velocity);
        }

        void LateUpdate()
        {
            if (_anim == null || Fx == null || _mode == Mode.Dead) return;
            SweepHitboxes();
            HeadLook();
            Lean();
            if (_fingersL != null)
            {   // 2-frame smear on the strike (absolute: the clips don't key scale, so never multiply)
                float k = Time.time < _smearUntil ? 1.25f : 1f;
                _fingersL.localScale = _fingersBaseScaleL * k; _fingersR.localScale = _fingersBaseScaleR * k;
            }
            Fx.SetEyeFlare(_mode == Mode.Attack && _atk != null && _atkFrame < _atk.telegraphFrames ? 1f : 0f, Time.deltaTime);
            Fx.ApplyEyeFlare();
            if (_flashUntil > 0f && Time.unscaledTime > _flashUntil) EndPlayerFlash();
        }

        // =====================================================================================================
        // decisions
        // =====================================================================================================
        void Think(float dt, ref Vector3 vel, ref Vector3 face, ref bool turnInPlace, ref float turnRate)
        {
            Vector3 toP = Vector3.zero; float dist = 999f; float angle = 0f; bool sees = false;
            if (_player != null && !_player.IsDead)
            {
                toP = _player.transform.position - transform.position; toP.y = 0f;
                dist = toP.magnitude;
                angle = Vector3.Angle(transform.forward, toP);
                sees = dist < LoseRadius && LineOfSight();
                if (sees) _lastSeen = Time.time;
            }
            Vector3 dirP = dist > 0.01f ? toP / dist : transform.forward;

            switch (_mode)
            {
                case Mode.Unaware:
                    Patrol(dt, ref vel, ref face);
                    if (_player != null && !_player.IsDead && sees && dist < DetectRadius && (angle < 80f || dist < 5f))
                    {
                        if (!_alerted) { Enter(Mode.Alert); _alerted = true; Action(1); Fx.Hiss(); }
                        else Enter(Mode.Stalk);
                    }
                    return;

                case Mode.Alert:
                    face = dirP; turnRate = PivotRate;
                    if (_modeTime >= AlertFrames / 30f) { Enter(Mode.Stalk); _stalkRadius = Mathf.Max(StalkMin, dist); }
                    return;

                case Mode.Attack: TickAttack(dt, dirP, dist, ref face, ref turnRate); turnInPlace = false; return;
                case Mode.Backstep: TickBackstep(dt, dirP, ref vel, ref face); turnInPlace = false; return;
                case Mode.Stagger: if (_modeTime >= StaggerFrames / 30f) Enter(Mode.Stalk); return;
                case Mode.Brake:
                    face = dirP; vel = transform.forward * Mathf.Lerp(_burstSpeed, 0f, Mathf.Clamp01(_modeTime / (BrakeFrames / 30f)));
                    if (_modeTime >= BrakeFrames / 30f) Enter(dist < MeleeRange + 0.3f ? Mode.Melee : Mode.Stalk);
                    turnInPlace = false;
                    return;
            }

            // ---- engaged: lose the player? ----
            if (_player == null || _player.IsDead || dist > LoseRadius || Time.time - _lastSeen > LoseTime)
            { Enter(Mode.Unaware); if (_player == null || _player.IsDead || dist > LoseRadius * 1.5f) _alerted = false; return; }

            // ---- player behind it, close ----
            if (dist < RearRange && angle > 120f && _mode != Mode.Burst)
            {
                var tail = Pick(dist, angle, rear: true);
                if (tail != null && Time.time >= _nextAttackTime) { StartAttack(tail); return; }
                face = dirP; turnRate = PivotRate; return;   // fast pivot
            }

            switch (_mode)
            {
                case Mode.Stalk: Stalk(dt, dist, dirP, angle, ref vel, ref face); break;
                case Mode.Burst: TickBurst(dt, dist, dirP, ref vel, ref face); turnInPlace = false; break;
                case Mode.Melee: Melee(dt, dist, dirP, angle, ref vel, ref face); break;
            }
        }

        void Patrol(float dt, ref Vector3 vel, ref Vector3 face)
        {
            Vector3 to = _patrolTarget - transform.position; to.y = 0f;
            if (Time.time < _patrolWaitUntil) return;   // stand and sniff (idle clip + head sweep)
            if (to.magnitude < 0.8f)
            {
                _patrolWaitUntil = Time.time + Random.Range(1.5f, 3.2f);
                Vector2 r = Random.insideUnitCircle * 6f;
                _patrolTarget = _spawn + new Vector3(r.x, 0f, r.y);
                return;
            }
            vel = to.normalized * PatrolSpeed; face = to.normalized;
        }

        void Stalk(float dt, float dist, Vector3 dirP, float angle, ref Vector3 vel, ref Vector3 face)
        {
            face = dirP;
            bool resetting = Time.time < _resetUntil;
            float minR = resetting ? 4f : StalkMin * 0.9f;
            _stalkRadius = Mathf.Max(minR, _stalkRadius - 0.9f * dt);       // tightens the circle quickly

            if (!resetting)
            {
                if (dist <= MeleeRange) { Enter(Mode.Melee); return; }
                // it only reads the player for a moment, then commits (sooner when hurt)
                if (dist < CloseIn + 1f || Time.time >= _commitAt) { DecideCloseIn(dist, angle); return; }
            }

            if (Time.time >= _nextMeasure && Time.time > _measureUntil)
            {   // short pause to "measure" the player, then maybe switch direction
                _measureUntil = Time.time + Random.Range(0.25f, 0.6f);
                _nextMeasure = _measureUntil + Random.Range(1.5f, 3f);
                if (Random.value < 0.4f) _strafeSign = -_strafeSign;
            }
            if (Time.time < _measureUntil) return;

            Vector3 tangent = Vector3.Cross(Vector3.up, dirP) * _strafeSign;
            float radial = Mathf.Clamp((dist - _stalkRadius) * 1.0f, -0.8f, 1.1f);
            vel = tangent * StrafeSpeed + dirP * radial;
        }

        void DecideCloseIn(float dist, float angle)
        {
            var lunge = Find("Lunge");
            bool lungeOk = lunge != null && Time.time >= _nextAttackTime - 0.3f && dist >= lunge.minRange && dist <= lunge.maxRange
                           && angle <= lunge.maxAngle && !RepeatedTooMuch(lunge);
            if (lungeOk && Random.value < 0.55f) { StartAttack(lunge); return; }
            Enter(Mode.Burst); _burstSpeed = 0f;
        }

        void TickBurst(float dt, float dist, Vector3 dirP, ref Vector3 vel, ref Vector3 face)
        {
            _burstSpeed = Mathf.MoveTowards(_burstSpeed, BurstSpeed, BurstSpeed / 0.3f * dt);   // ~0.3 s to full speed
            face = dirP; vel = dirP * _burstSpeed;
            float angle = Vector3.Angle(transform.forward, dirP);
            if (dist < 3.0f)
            {   // running strike: no braking, a shortened wind-up straight out of the sprint
                if (Time.time >= _nextAttackTime - 0.4f && angle < 45f)
                {
                    var a = Find(Random.value < 0.6f ? (Random.value < 0.5f ? "Rake_L" : "Rake_R") : "DoubleRake");
                    if (a != null) { StartAttack(a, chained: true); return; }
                }
                Enter(Mode.Brake); Action(2); return;
            }
            if (_modeTime > 1.4f) { Enter(Mode.Brake); Action(2); }
        }

        bool PlayerAttacking => _playerCombat != null && _playerCombat.CurrentState == Dormant.Player.PlayerCombat.State.Attacking;

        void Melee(float dt, float dist, Vector3 dirP, float angle, ref Vector3 vel, ref Vector3 face)
        {
            face = dirP;
            if (dist > MeleeRange + 1.2f) { Enter(Mode.Stalk); _stalkRadius = Mathf.Max(4f, dist); _commitAt = Time.time + 0.4f; return; }

            // punish greed: swinging at it up close gets answered with a fast claw
            if (PlayerAttacking && dist < 3.2f && angle < 50f && Time.time >= _nextAttackTime - 0.35f && Random.value < 0.7f)
            {
                var c = Find(Random.value < 0.5f ? "Rake_L" : "Rake_R");
                if (c != null) { StartAttack(c, chained: true); return; }
            }
            if (Time.time >= _nextAttackTime && angle < 45f)
            {
                if (_attacksInRow >= 3 && Random.value < 0.35f) { Reposition(); return; }
                var atk = Pick(dist, angle, rear: false);
                if (atk != null) { StartAttack(atk); return; }
            }
            // never stand still in front of the player: shuffle and press in to ~2.4 m
            Vector3 tangent = Vector3.Cross(Vector3.up, dirP) * _strafeSign;
            float radial = Mathf.Clamp((dist - 2.4f) * 1.4f, -1.0f, 1.0f);
            vel = tangent * MeleeShuffleSpeed + dirP * radial;
        }

        void Reposition()
        {
            _attacksInRow = 0;
            bool spaceBehind = !Physics.SphereCast(transform.position + Vector3.up * 0.9f, 0.45f, -transform.forward, out var hit, 1.8f, ~0, QueryTriggerInteraction.Ignore)
                               || hit.collider.GetComponent<TerrainCollider>() != null;
            if (spaceBehind && Random.value < 0.7f) { Enter(Mode.Backstep); Action(3); _lungeAfterBackstep = Random.value < 0.65f; return; }
            _resetUntil = Time.time + 0.9f; _stalkRadius = 4f; _strafeSign = Random.value < 0.5f ? -1 : 1;
            Enter(Mode.Stalk);
        }

        void TickBackstep(float dt, Vector3 dirP, ref Vector3 vel, ref Vector3 face)
        {
            face = dirP;
            float f = _modeTime * 30f;
            if (f >= 3f && f <= 11f) vel = -transform.forward * (1.5f / (8f / 30f));
            if (f >= BackstepFrames)
            {   // the hop back is usually bait for a lunge
                var lunge = Find("Lunge");
                float dist = _player != null ? Vector3.Distance(Flat(transform.position), Flat(_player.transform.position)) : 99f;
                if (_lungeAfterBackstep && lunge != null && dist >= lunge.minRange - 0.5f && dist <= lunge.maxRange) { StartAttack(lunge); return; }
                Enter(Mode.Stalk); _stalkRadius = 4f; _resetUntil = Time.time + 0.6f;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // =====================================================================================================
        // attacks
        // =====================================================================================================
        WardenAttack Find(string state)
        {
            if (_attacks == null) return null;
            foreach (var a in _attacks) if (a != null && a.clipState == state) return a;
            return null;
        }

        bool RepeatedTooMuch(WardenAttack a) => _recent.Count >= 2 && _recent[_recent.Count - 1] == a && _recent[_recent.Count - 2] == a;

        WardenAttack Pick(float dist, float angle, bool rear)
        {
            if (_attacks == null) return null;
            float total = 0f; var options = new List<KeyValuePair<WardenAttack, float>>();
            bool overheadCondition = _playerHitsInRow >= 2 || Hp01 < 0.5f;
            foreach (var a in _attacks)
            {
                if (a == null) continue;
                if ((a.zone == WardenAttack.Zone.Rear) != rear) continue;
                float ang = rear ? 180f - angle : angle;
                if (dist < a.minRange || dist > a.maxRange || ang > a.maxAngle) continue;
                if (RepeatedTooMuch(a)) continue;
                float w = a.clipState == "OverheadCrush" && overheadCondition && a.conditionalWeight > 0f ? a.conditionalWeight : a.weight;
                if (w <= 0f) continue;
                options.Add(new KeyValuePair<WardenAttack, float>(a, w)); total += w;
            }
            if (options.Count == 0) return null;
            float r = Random.value * total;
            foreach (var o in options) { r -= o.Value; if (r <= 0f) return o.Key; }
            return options[options.Count - 1].Key;
        }

        /// <param name="chained">starts part-way into the wind-up (combo follow-ups, running strikes, counters)</param>
        void StartAttack(WardenAttack a, bool chained = false)
        {
            Enter(Mode.Attack);
            _atk = a; _atkFrame = chained ? a.telegraphFrames * 0.45f : 0f;
            _chained = chained;
            if (!chained) _chainCount = 0;
            _atkConnected = false; _hitThisSwipe = false; _vulnerable = false;
            _feintChecked = false; _chainChecked = false; _rollChecked = false; _rollRead = false; _rollHold = 0f;
            Vector3 toP = _player != null ? _player.transform.position - transform.position : transform.forward; toP.y = 0f;
            _atkDir = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
            _atkMoveDist = a.moveDistance;
            _gapShort = a.variableGap && Random.value < 0.5f;
            _thirdPending = a.canExtendToThird && Random.value < (Hp01 < 0.5f ? 0.75f : 0.4f);
            // a third of wind-ups freeze for a beat at the last moment, so rolling on rhythm gets punished
            _holdFrame = a.telegraphFrames - 5;      // freeze in the cocked pose; ~5 frames + the swing remain after release, so it can be reacted to
            _holdLeft = !chained && a.zone == WardenAttack.Zone.Front && Random.value < 0.35f ? Random.Range(6f, 14f) / 30f : 0f;
            _anim.SetInteger(AttackIdHash, a.animatorId);
            if (chained) _anim.CrossFadeInFixedTime(a.clipState, 0.06f, 0, _atkFrame / 30f);
            else _anim.SetTrigger(AttackHash);
            _recent.Add(a); if (_recent.Count > 4) _recent.RemoveAt(0);
            _attacksInRow++;
            if (a.clipState == "OverheadCrush") Fx.Inhale();
        }

        void TickAttack(float dt, Vector3 dirP, float dist, ref Vector3 face, ref float turnRate)
        {
            var a = _atk;
            int activeEnd = a.telegraphFrames + a.activeFrames;
            float rate = 1f;
            if (_atkFrame < a.telegraphFrames && Hp01 < 0.5f) rate *= 1f / 0.85f;               // aggression ramp
            if (a.variableGap && _gapShort && _atkFrame >= a.gapStartFrame && _atkFrame < a.gapEndFrame) rate *= 2.5f;  // 10-frame gap -> 4

            // reading the dodge: an EARLY roll (more than 4 frames before the strike) gets waited out and punished.
            // A well-timed late roll is never read, so good timing always works.
            if (!_rollChecked && _player != null && _atkFrame >= a.telegraphFrames - 10 && _atkFrame < a.telegraphFrames - 4 && _player.IsInvulnerable)
            { _rollChecked = true; _rollRead = Random.value < 0.65f; }
            bool holding = false;
            if (_atkFrame >= _holdFrame && _atkFrame < a.telegraphFrames)
            {
                if (_rollRead && _player != null && _player.IsInvulnerable && _rollHold < 0.55f) { holding = true; _rollHold += dt; _holdLeft = Mathf.Max(_holdLeft, 0.1f); }
                else if (_holdLeft > 0f) { holding = true; _holdLeft -= dt; }
            }
            if (holding) rate = 0f;
            _anim.SetFloat(AttackRateHash, rate);
            float prev = _atkFrame;
            _atkFrame += dt * 30f * rate;

            // tracking: through the wind-up (and any hold), then a slower turn that follows the player through the swing
            if (_player != null && (holding || _atkFrame < a.trackUntilFrame))
            {
                face = dirP; turnRate = holding ? 360f : a.trackSpeed; _atkDir = transform.forward;
                if (a.moveScalesToTarget) _atkMoveDist = Mathf.Clamp(dist - 1.2f, 1.5f, a.moveDistance);
            }
            else if (_player != null && _atkFrame < activeEnd && a.activeTrackSpeed > 0f)
            { face = dirP; turnRate = a.activeTrackSpeed; _atkDir = transform.forward; }
            else face = _atkDir;

            // feint: the overhead sometimes aborts into a fast claw
            if (a.clipState == "OverheadCrush" && !_feintChecked && _atkFrame >= 12f)
            {
                _feintChecked = true;
                if (Random.value < 0.3f)
                {
                    var r = Find(Random.value < 0.5f ? "Rake_L" : "Rake_R");
                    if (r != null) { int c = _chainCount; FinishAttack(false); StartAttack(r, chained: true); _chainCount = c + 1; return; }
                }
            }

            // scripted displacement (lunge leap, rake steps)
            if (_atkMoveDist > 0f && a.moveEndFrame > a.moveStartFrame)
            {
                float f0 = Mathf.Clamp(prev, a.moveStartFrame, a.moveEndFrame), f1 = Mathf.Clamp(_atkFrame, a.moveStartFrame, a.moveEndFrame);
                if (f1 > f0)
                {
                    float d = _atkMoveDist * (Ease(f1, a) - Ease(f0, a));
                    if (_cc.enabled) _cc.Move(_atkDir * d);
                }
            }

            if (prev < activeEnd && _atkFrame >= activeEnd && a.whiffStaggers && !_atkConnected) _vulnerable = true;   // the reward for dodging

            if (_thirdPending && _atkFrame >= activeEnd + 2)
            {   // the double rake can roll into a third swipe
                _thirdPending = false; int c = _chainCount; FinishAttack(false);
                var third = Find("Rake_L"); if (third != null) { StartAttack(third, chained: true); _chainCount = c + 1; return; }
            }

            // single rakes can chain into the other hand while the player is still in reach
            if (!_chainChecked && (a.clipState == "Rake_L" || a.clipState == "Rake_R") && _atkFrame >= activeEnd + 3)
            {
                _chainChecked = true;
                float ang = Vector3.Angle(transform.forward, dirP);
                if (_chainCount < 2 && dist < 2.9f && ang < 60f && Random.value < (Hp01 < 0.5f ? 0.6f : 0.45f))
                {
                    var next = Find(a.clipState == "Rake_L" ? "Rake_R" : "Rake_L");
                    if (next != null) { int c = _chainCount; FinishAttack(false); StartAttack(next, chained: true); _chainCount = c + 1; return; }
                }
            }
            if (_atkFrame >= a.TotalFrames) FinishAttack(true);
        }

        static float Ease(float frame, WardenAttack a)
        {
            float t = Mathf.InverseLerp(a.moveStartFrame, a.moveEndFrame, frame);
            return t * t * (3f - 2f * t);
        }

        void FinishAttack(bool backToMovement)
        {
            var a = _atk;
            ClearHitboxes();
            Fx.AllTrailsOff();
            _anim.SetFloat(AttackRateHash, 1f);
            if (a != null)
            {
                _nextAttackTime = Time.time + 0.25f + a.cooldown * 0.6f;
                if (_atkConnected) _playerHitsInRow++; else _playerHitsInRow = 0;
            }
            _vulnerable = false;
            if (backToMovement) Enter(Mode.Melee);
        }

        // ---- hitboxes (events) ----
        public void OnHitboxOn(string ids)
        {
            if (_mode != Mode.Attack) return;
            _hitThisSwipe = false;   // each swipe of a combo may hit once
            foreach (var raw in ids.Split(','))
            {
                string id = raw.Trim();
                GetCapsule(id, out var a, out var b, out var r);
                _hitboxes.RemoveAll(h => h.id == id);
                _hitboxes.Add(new Hitbox { id = id, a0 = a, b0 = b, r = r });
                if (id == "ClawL") Fx.Shards("L");
                if (id == "ClawR") Fx.Shards("R");
            }
            _smearUntil = Time.time + 2f / 30f;
            Dormant.Audio.SceneAudioDirector.PlaySlash();
        }

        public void OnHitboxOff(string ids)
        {
            foreach (var raw in ids.Split(','))
            {
                string id = raw.Trim();
                var hb = _hitboxes.Find(h => h.id == id);
                _hitboxes.RemoveAll(h => h.id == id);
                if (hb == null || (id != "ClawL" && id != "ClawR")) continue;
                // claws that end the swipe near the snow leave three furrows
                GetCapsule(id, out var a, out var b, out _);
                if (Physics.Raycast(b + Vector3.up * 0.3f, Vector3.down, out var g, 0.9f, ~0, QueryTriggerInteraction.Ignore) && !IsSelf(g.collider))
                {
                    Vector3 dir = b - hb.b0; dir.y = 0f;
                    Fx.Furrows(g.point, dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward);
                }
            }
        }

        void ClearHitboxes() => _hitboxes.Clear();

        void GetCapsule(string id, out Vector3 a, out Vector3 b, out float r)
        {
            if (id == "Tail" && _tail3 != null)
            {
                a = _tail3.position; b = _tail5.position + (_tail5.position - _tail4.position); r = 0.4f; return;
            }
            var hand = id == "ClawL" ? _handL : _handR;
            var tips = Fx.Tips(id == "ClawL" ? "L" : "R");
            Vector3 c = Vector3.zero; foreach (var t in tips) c += t.position; c /= tips.Length;
            a = hand.position; b = c + (c - hand.position).normalized * 0.12f; r = 0.35f;
        }

        void SweepHitboxes()
        {
            if (_hitboxes.Count == 0 || _player == null || _mode != Mode.Attack) { _hitboxes.Clear(); return; }
            foreach (var hb in _hitboxes)
            {
                GetCapsule(hb.id, out var a, out var b, out var r);
                if (!_hitThisSwipe)
                {
                    for (int s = 1; s <= 4 && !_hitThisSwipe; s++)
                    {   // sweep from last frame's capsule to this one so fast swipes can't skip through the player
                        float t = s / 4f;
                        Vector3 pa = Vector3.Lerp(hb.a0, a, t), pb = Vector3.Lerp(hb.b0, b, t);
                        int n = Physics.OverlapCapsuleNonAlloc(pa, pb, r, Overlaps, ~0, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < n; i++)
                        {
                            var h = Overlaps[i].GetComponentInParent<Health>();
                            if (h != _player) continue;
                            Vector3 swipe = (b - hb.b0);
                            Connect(Overlaps[i].ClosestPoint(pb), swipe, hb.id);
                            break;
                        }
                    }
                }
                hb.a0 = a; hb.b0 = b;
            }
        }

        void Connect(Vector3 point, Vector3 swipeDir, string id)
        {
            _hitThisSwipe = true;
            if (_atk == null || !_player.TakeDamage(_atk.damage, gameObject)) return;   // dodge i-frames respected
            _atkConnected = true;
            Fx.HitGash(point, swipeDir);
            HitStop(_atk.hitStopMs / 1000f);
            if (_atk.cameraShake > 0f) CameraShake.Shake(_atk.cameraShake, 0.2f);
            if (_atk.knockback > 0f) StartCoroutine(Knockback(_player.transform.position - transform.position, _atk.knockback));
            PlayerFlash();
        }

        public void OnImpact(string kind)
        {
            if (_mode != Mode.Attack) return;
            Vector3 hands = (_fingersL.position + _fingersR.position) * 0.5f;
            if (kind == "Lunge")
            {
                Fx.FrostRing(hands, 1.2f); Fx.SnowPlume(hands, 14, 2.5f);
                Fx.Furrows(_fingersL.position, Quaternion.AngleAxis(-30f, Vector3.up) * transform.forward);
                Fx.Furrows(_fingersR.position, Quaternion.AngleAxis(30f, Vector3.up) * transform.forward);
                CameraShake.Shake(0.06f, 0.15f);
                Dormant.Audio.SceneAudioDirector.PlayImpact(hands);
            }
            else if (kind == "Overhead")
            {
                Fx.Crack(hands, 2.4f); Fx.FrostRing(hands, _atk != null ? _atk.shockwaveRadius : 1.5f); Fx.SnowPlume(hands, 22, 3.2f);
                CameraShake.Shake(0.1f, 0.2f);
                Dormant.Audio.SceneAudioDirector.PlayImpact(hands);
                if (_atk != null && _atk.shockwaveDamage > 0 && !_atkConnected && _player != null)
                {   // the ring stops the player hugging its feet
                    Vector3 d = _player.transform.position - hands; d.y = 0f;
                    if (d.magnitude <= _atk.shockwaveRadius && _player.TakeDamage(_atk.shockwaveDamage, gameObject))
                    { _atkConnected = true; HitStop(0.07f); PlayerFlash(); }
                }
            }
            else if (kind == "TailSweep" && _tail5 != null)
                Fx.SnowPlume(_tail5.position, 8, 2f);
        }

        public void OnHiss() => Fx.Hiss();

        // =====================================================================================================
        // reactions
        // =====================================================================================================
        void OnDamaged(int amount, GameObject source)
        {
            if (_mode == Mode.Dead || _health.IsDead) return;
            if (_mode == Mode.Unaware) { _lastSeen = Time.time; if (!_alerted) { _alerted = true; } Enter(Mode.Stalk); }
            bool stagger = _vulnerable || Random.value >= StaggerResist;
            if (!stagger) { _anim.SetTrigger(FlinchHash); return; }    // shrugs it off; the attack keeps going
            if (_mode == Mode.Attack) FinishAttack(false);
            ClearHitboxes(); Fx.AllTrailsOff();
            Enter(Mode.Stagger);
            _anim.SetTrigger(HitHash);
        }

        void OnDied()
        {
            Enter(Mode.Dead);
            ClearHitboxes(); Fx.AllTrailsOff();
            RestorePlayerAnim();
        }

        // =====================================================================================================
        // movement helpers
        // =====================================================================================================
        void Enter(Mode m)
        {
            _mode = m; _modeTime = 0f;
            if (m == Mode.Stalk) _commitAt = Time.time + Random.Range(1.2f, 3f) * (Hp01 < 0.5f ? 0.6f : 1f);
        }

        void Action(int id) { _anim.SetInteger(ActionIdHash, id); _anim.SetTrigger(ActionHash); }

        Vector3 Steer(Vector3 vel)
        {
            float speed = vel.magnitude; Vector3 dir = vel / speed;
            float look = Mathf.Max(1.2f, speed * 0.6f);
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            float[] tries = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 110f, -110f };
            foreach (float t in tries)
            {
                Vector3 d = Quaternion.AngleAxis(t, Vector3.up) * dir;
                if (!Physics.SphereCast(origin, 0.45f, d, out var hit, look, ~0, QueryTriggerInteraction.Ignore) || IgnorableObstacle(hit.collider))
                    return d * speed;
            }
            _strafeSign = -_strafeSign;   // boxed in: try the other way next frame
            return Vector3.zero;
        }

        bool IgnorableObstacle(Collider c) =>
            c is TerrainCollider || IsSelf(c) || (_player != null && c.GetComponentInParent<Health>() == _player);

        // =====================================================================================================
        // hurtboxes: the CharacterController capsule only covers the torso core, so sword swings at the head,
        // arms, legs or tail used to pass through nothing. Trigger capsules ride the bones (Ignore Raycast layer,
        // and every Warden query uses QueryTriggerInteraction.Ignore, so they never block its own logic).
        // =====================================================================================================
        void AddHurtboxes(Dictionary<string, Transform> bones, SkinnedMeshRenderer smr)
        {
            // one kinematic body so the bone-driven triggers move as a compound collider
            var host = smr != null ? smr.transform.parent : null;
            if (host != null && host.GetComponent<Rigidbody>() == null)
            {
                var rb = host.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true; rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            // bone -> (end bone, radius in model units; the model is scaled by PaleWardenScale)
            var chain = new (string bone, string end, float r)[]
            {
                ("Hips", "Spine", 0.65f), ("Spine", "Spine1", 0.7f), ("Spine1", "Chest", 0.75f), ("Chest", "Neck", 0.7f),
                ("Neck", "Neck1", 0.5f), ("Neck1", "Head", 0.45f),
                ("UpperArm.L", "Forearm.L", 0.42f), ("Forearm.L", "Hand.L", 0.36f), ("Hand.L", "Fingers.L", 0.3f),
                ("UpperArm.R", "Forearm.R", 0.42f), ("Forearm.R", "Hand.R", 0.36f), ("Hand.R", "Fingers.R", 0.3f),
                ("Thigh.L", "Shin.L", 0.42f), ("Shin.L", "Foot.L", 0.32f), ("Thigh.R", "Shin.R", 0.42f), ("Shin.R", "Foot.R", 0.32f),
                ("Tail1", "Tail2", 0.32f), ("Tail2", "Tail3", 0.26f), ("Tail3", "Tail4", 0.2f),
            };
            foreach (var c in chain)
            {
                if (!bones.TryGetValue(c.bone, out var b) || !bones.TryGetValue(c.end, out var e)) continue;
                MakeHurtbox(b, b.InverseTransformPoint(e.position), c.r);
            }
            // skull and mandible have no end bone: use the bind-pose forward of the model (snout direction)
            if (_head != null) MakeHurtbox(_head, BindDir(smr, _head, Vector3.forward) * 1.45f, 0.38f);
            if (bones.TryGetValue("Jaw", out var jaw)) MakeHurtbox(jaw, BindDir(smr, jaw, (Vector3.forward + Vector3.down * 0.3f).normalized) * 1.15f, 0.26f);
            if (bones.TryGetValue("Fingers.L", out var fl)) MakeHurtbox(fl, BindDir(smr, fl, Vector3.forward) * 0.9f, 0.3f);
            if (bones.TryGetValue("Fingers.R", out var fr)) MakeHurtbox(fr, BindDir(smr, fr, Vector3.forward) * 0.9f, 0.3f);
        }

        static void MakeHurtbox(Transform bone, Vector3 endLocal, float radius)
        {
            float len = endLocal.magnitude;
            if (len < 1e-4f) return;
            var go = new GameObject("Hurtbox");
            go.layer = 2;   // Ignore Raycast
            go.transform.SetParent(bone, false);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, endLocal / len);
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.direction = 1;
            col.radius = radius;
            col.height = len + radius * 2f;
            col.center = new Vector3(0f, len * 0.5f, 0f);
        }

        bool IsSelf(Collider c) => c != null && c.transform.IsChildOf(transform);

        void TrackStuck(Vector3 vel)
        {
            Vector3 moved = transform.position - _lastPos; moved.y = 0f; _lastPos = transform.position;
            float expected = vel.magnitude * Time.deltaTime * SlowFactor;
            if (expected > 0.004f && moved.magnitude < expected * 0.25f) _stuckTime += Time.deltaTime; else _stuckTime = 0f;
            if (_stuckTime > 0.6f)
            {
                _stuckTime = 0f; _strafeSign = -_strafeSign;
                if (_mode == Mode.Burst) { Enter(Mode.Stalk); }
                if (_mode == Mode.Unaware) _patrolTarget = _spawn;
            }
        }

        void Turn(Vector3 face, float dt, bool inPlaceAllowed, float maxRate)
        {
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) { SetTurn(0, 0f); _yawRate = 0f; return; }
            float err = Vector3.SignedAngle(transform.forward, face, Vector3.up);
            bool inPlace = inPlaceAllowed && (Mathf.Abs(err) > TurnInPlaceAbove || (_turning && Mathf.Abs(err) > 12f));
            float rate = inPlace ? Mathf.Max(TurnInPlaceRate, maxRate == PivotRate ? PivotRate : 0f) : maxRate;
            float step = Mathf.Clamp(err, -rate * dt, rate * dt);
            transform.rotation = Quaternion.AngleAxis(step, Vector3.up) * transform.rotation;
            _yawRate = dt > 0f ? step / dt : 0f;
            _turning = inPlace;
            if (inPlace) SetTurn(err < 0f ? 1 : 2, rate); else SetTurn(0, 0f);
        }

        void SetTurn(int dir, float rate)
        {
            _anim.SetInteger(TurnHash, dir);
            _anim.SetFloat(TurnRateHash, dir == 0 ? 1f : rate / NativeTurn);
        }

        void DriveLocomotion(Vector3 vel, float dt)
        {
            Vector3 local = transform.InverseTransformDirection(vel); local.y = 0f;
            float speed = local.magnitude;
            float mx = 0f, mz = 0f, rateMul = 1f;
            if (speed > 0.05f && _mode != Mode.Attack && _mode != Mode.Backstep)
            {
                if (local.z > 2.2f) { mz = NativeBurst; rateMul = local.z / NativeBurst; }
                else if (Mathf.Abs(local.x) > Mathf.Abs(local.z)) { mx = Mathf.Sign(local.x) * NativeStrafe; rateMul = Mathf.Max(0.35f, Mathf.Abs(local.x) / NativeStrafe); }
                else { mz = NativeProwl; rateMul = local.z / NativeProwl; if (Mathf.Abs(rateMul) < 0.35f) rateMul = 0.35f * Mathf.Sign(rateMul == 0f ? 1f : rateMul); }
            }
            _anim.SetFloat(MoveXHash, mx, 0.12f, Time.deltaTime);
            _anim.SetFloat(MoveZHash, mz, 0.12f, Time.deltaTime);
            _anim.SetFloat(LocoRateHash, rateMul);
        }

        void Lean()
        {
            if (_spine1 == null) return;
            float target = -Mathf.Clamp(_yawRate / 150f, -1f, 1f) * 8f;
            if (_mode == Mode.Attack || _turning) target = 0f;
            _lean = Mathf.MoveTowards(_lean, target, 40f * Time.deltaTime);
            _spine1.rotation = Quaternion.AngleAxis(_lean, transform.forward) * _spine1.rotation;
        }

        float _lookW;
        void HeadLook()
        {
            if (_head == null || _player == null) return;
            bool active = _mode == Mode.Attack && _atk != null && _atkFrame >= _atk.telegraphFrames - 2 && _atkFrame < _atk.telegraphFrames + _atk.activeFrames + 2;
            float target = _mode == Mode.Unaware || _mode == Mode.Stagger || active ? 0f : 1f;
            _lookW = Mathf.MoveTowards(_lookW, target, Time.deltaTime * (target > _lookW ? 3f : 8f));
            if (_lookW <= 0.001f) return;
            Vector3 aim = _player.transform.position + Vector3.up * 1.3f;
            Aim(_neck1, _neckFwdLocal, aim, 0.3f * _lookW);
            Aim(_head, _headFwdLocal, aim, 0.7f * _lookW);
        }

        void Aim(Transform bone, Vector3 fwdLocal, Vector3 aim, float w)
        {
            if (bone == null || w <= 0f) return;
            Vector3 fwd = bone.TransformDirection(fwdLocal);
            Vector3 want = (aim - bone.position).normalized;
            // clamp to +-70 yaw / +-35 pitch around the body's forward
            Vector3 flat = Vector3.ProjectOnPlane(want, Vector3.up);
            float yaw = Vector3.SignedAngle(transform.forward, flat, Vector3.up);
            float pitch = Vector3.SignedAngle(flat, want, Vector3.Cross(Vector3.up, flat).normalized);
            yaw = Mathf.Clamp(yaw, -70f, 70f); pitch = Mathf.Clamp(pitch, -35f, 35f);
            Vector3 clamped = Quaternion.AngleAxis(yaw, Vector3.up) * transform.forward;
            clamped = Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, clamped).normalized) * clamped;
            Quaternion q = Quaternion.FromToRotation(fwd, clamped);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, q, w) * bone.rotation;
        }

        // =====================================================================================================
        // player-side feel: hit-stop, knockback, flash
        // =====================================================================================================
        void FindPlayer()
        {
            if (_player != null) return;
            foreach (var go in GameObject.FindGameObjectsWithTag("Player"))
            {
                var h = go.GetComponent<Health>();
                if (h == null) continue;
                _player = h;
                _playerCc = h.GetComponent<CharacterController>();
                if (_playerCc == null) _playerCc = h.GetComponentInParent<CharacterController>();
                _playerAnim = h.GetComponentInChildren<Animator>();
                if (_playerAnim == null) _playerAnim = h.GetComponentInParent<Animator>();
                _playerRenderers = h.GetComponentsInChildren<Renderer>();
                _playerCombat = h.GetComponentInParent<Dormant.Player.PlayerCombat>();
                if (_playerCombat == null) _playerCombat = h.GetComponentInChildren<Dormant.Player.PlayerCombat>();
                return;
            }
        }

        bool LineOfSight()
        {
            Vector3 eye = _head != null ? _head.position : transform.position + Vector3.up * 2f;
            Vector3 target = _player.transform.position + Vector3.up * 1.2f;
            Vector3 d = target - eye;
            if (!Physics.Raycast(eye, d.normalized, out var hit, d.magnitude, ~0, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.GetComponentInParent<Health>() == _player || IsSelf(hit.collider) || hit.distance > d.magnitude - 0.6f;
        }

        void HitStop(float seconds)
        {
            _hitStopUntil = Mathf.Max(_hitStopUntil, Time.unscaledTime + seconds);
            _anim.speed = 0f;
            if (_playerAnim != null) _playerAnim.speed = 0f;
        }

        void RestorePlayerAnim()
        {
            if (_playerAnim != null && _playerAnim.speed == 0f && !HitStopped) _playerAnim.speed = 1f;
        }

        System.Collections.IEnumerator Knockback(Vector3 dir, float metres)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = transform.forward; dir.Normalize();
            float t = 0f, dur = 0.18f;
            while (t < dur && _playerCc != null)
            {
                float dt = Time.deltaTime; t += dt;
                if (_playerCc.enabled) _playerCc.Move(dir * (metres / dur) * dt);
                yield return null;
            }
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        readonly List<MaterialPropertyBlock> _savedBlocks = new List<MaterialPropertyBlock>();
        void PlayerFlash()
        {
            if (_playerRenderers == null || _flashUntil > 0f) return;
            _savedBlocks.Clear();
            foreach (var r in _playerRenderers)
            {
                var saved = new MaterialPropertyBlock();
                if (r != null) r.GetPropertyBlock(saved);
                _savedBlocks.Add(saved);
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b);
                b.SetColor(BaseColorId, new Color(2.4f, 2.4f, 2.6f, 1f));
                r.SetPropertyBlock(b);
            }
            _flashUntil = Time.unscaledTime + 0.07f;
        }

        void EndPlayerFlash()
        {
            _flashUntil = 0f;
            if (_playerRenderers == null) return;
            for (int i = 0; i < _playerRenderers.Length && i < _savedBlocks.Count; i++)
                if (_playerRenderers[i] != null) _playerRenderers[i].SetPropertyBlock(_savedBlocks[i]);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.65f, 0.5f, 0.8f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, MeleeRange);
            Gizmos.DrawWireSphere(transform.position, CloseIn);
            Gizmos.DrawWireSphere(transform.position, DetectRadius);
        }
    }
}
