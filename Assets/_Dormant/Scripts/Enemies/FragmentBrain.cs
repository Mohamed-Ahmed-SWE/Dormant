using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.World;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// THE FRAGMENT as a regular mob: a ~4.3 m hexapod with one huge blade arm and a severed, glowing stump.
    /// Built by CreatureVisuals.CreateEnemy(EnemyType.Fragment, ...). EnemyBrain stays on the object for health, rank,
    /// soul reward, slow, death and despawn; with ExternalControl = true this component moves and fights.
    ///
    /// The model and its animations were authored at boss size (~16 m). Everything here is written in those "native"
    /// metres and multiplied by S (the model's world scale), so changing CreatureVisuals.FragmentScale just works.
    /// Movement: clips are played directly on the Animator; their root motion comes from FragmentMotion (sampled in the
    /// editor, because the Z-up rig breaks Unity's own extraction) and the Root bone is pinned in place every frame.
    ///
    /// Rules: every hit deals 1 or 2 (hard cap 2) and gives the player 0.35 s of invulnerability afterwards.
    /// Groups: Fragments near each other alert each other, and only one of them attacks at a time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FragmentBrain : MonoBehaviour
    {
        public const string PrefabPath = "Enemies/Fragment";
        public const string MotionPath = "Enemies/FragmentMotion";
        const float Fps = 30f;
        /// <summary>A named boss: hits harder and does not lose interest while the player lives.</summary>
        public bool Boss
        {
            get => _boss;
            set
            {
                if (value && !_boss)
                    foreach (var a in _atks)
                    {   // it answers a player who hugs its legs, and does not run out of moves
                        a.cooldown *= 0.55f;
                        if (a.name == "BladeSweep") a.minR = 3f;
                        if (a.name == "HoofQuake") a.weight = 7f;
                        if (a.name == "PlateDrag" || a.name == "TurnSweep") a.close = true;       // the tail and the turning blade reach whoever is under its belly
                    }
                _boss = value;
            }
        }
        bool _boss;
        /// <summary>Below half its health a boss stops circling and presses.</summary>
        bool Furious => _boss && _hp != null && _hp.Current * 2 < _hp.Max;
        float Breather(float min, float max) => Random.Range(min, max) * (Furious ? 0.35f : _boss ? 0.6f : 1f);
        int DamageCap => Boss ? 3 : 2;
        const float PostHitInvuln = 0.35f;

        // ---- mob tuning (world metres / seconds) ----
        const float DetectRadius = 15f, CloseNotice = 7f, ViewAngle = 75f;
        const float LoseRadius = 30f, LeashRadius = 38f, LoseTime = 5f;
        const float GroupAlertRadius = 22f, TokenRadius = 26f;
        const float AttackSpeed = 1.25f, MoveSpeed = 1.6f, Stride = 1.5f;     // a smaller body moves faster than the boss did
        const float TurnMul = 1.6f;
        float StanceBreak => _boss ? 260f : 90f;
        const float CritSeconds = 2.5f;

        enum Mode { Unaware, Alert, Stalk, Move, Turn, Attack, Charge, Stagger, Return, Dead }

        static readonly List<FragmentBrain> All = new List<FragmentBrain>();

        // ------------------------------------------------------------------ attack table (ranges in native metres)
        sealed class Atk
        {
            public string name, clip;
            public float minR, maxR, maxAngle = 75f, weight = 10f, cooldown = 3f;
            public int lockFrame = 20;
            public float trackSpeed = 60f, lateTrack = 12f;
            public bool rear, punish, close;
            public float next;
        }

        readonly List<Atk> _atks = new List<Atk>();
        void BuildTable()
        {
            _atks.Add(new Atk { name = "BladeSweep", clip = "Blade_Sweep", minR = 6, maxR = 34, maxAngle = 80, weight = 22, cooldown = 3f, lockFrame = 20, trackSpeed = 55 });
            _atks.Add(new Atk { name = "WoundLash", clip = "Wound_Lash", minR = 4, maxR = 28, maxAngle = 70, weight = 15, cooldown = 5f, lockFrame = 20, trackSpeed = 55 });
            _atks.Add(new Atk { name = "PillarDrop", clip = "Pillar_Drop", minR = 10, maxR = 36, maxAngle = 35, weight = 14, cooldown = 6f, lockFrame = 34, trackSpeed = 45, punish = true });
            _atks.Add(new Atk { name = "HoofQuake", clip = "Hoof_Quake", minR = 0, maxR = 13, maxAngle = 180, weight = 4, cooldown = 7f, lockFrame = 0, close = true });
            _atks.Add(new Atk { name = "MantisStrike", clip = "Mantis_Strike", minR = 3, maxR = 20, maxAngle = 50, weight = 8, cooldown = 10f, lockFrame = 16, trackSpeed = 70, punish = true });
            _atks.Add(new Atk { name = "PlateDrag", clip = "Plate_Drag", minR = 0, maxR = 30, maxAngle = 180, weight = 4, cooldown = 4f, lockFrame = 0, rear = true });
            _atks.Add(new Atk { name = "TurnSweep", clip = "Turn_Sweep", minR = 0, maxR = 32, maxAngle = 180, weight = 4, cooldown = 7f, lockFrame = 0, rear = true });
            _atks.Add(new Atk { name = "Charge", clip = "Charge_Start", minR = 30, maxR = 80, maxAngle = 40, weight = 12, cooldown = 9f, lockFrame = 30 });
        }

        // ------------------------------------------------------------------ references
        EnemyBrain _brain; Health _hp; LockOnTarget _lock; Animator _anim; FragmentMotion _motion; CharacterController _cc;
        Transform _model, _rootBone, _head, _spine3, _blade, _stump, _tarsusL, _tarsusR, _footL, _footR, _cog;
        readonly List<Transform> _tail = new List<Transform>();
        Vector3 _bladeTipLocal, _stumpTipLocal, _tarsusTipLocalL, _tarsusTipLocalR;
        Quaternion _rootRestRel;
        Material _fxMat;

        Health _player; CharacterController _playerCc;

        // ------------------------------------------------------------------ state
        Mode _mode = Mode.Unaware;
        string _clip; float _clipTime, _playSpeed = 1f, _strideMul = 1f; FragmentMotion.Track _track; Vector3 _lastP; float _lastY;
        float _holdLeft;
        Atk _atk; float _atkFrame; int _lastFrameInt;
        float _modeTime, _nextDecision, _nextAttackAt;
        int _strafeSign = 1;
        readonly List<string> _recent = new List<string>();
        float _stance, _lastDamaged, _critUntil, _vy; bool _grounded;
        bool _rollRead;
        float _hitStopUntil;
        Vector3 _home; float _homeYaw, _lostSince = -1f, _nextIdleTurn;
        Vector3 _fissureA, _fissureB; float _fissureUntil, _fissureNextTick, _fissureWidth;

        sealed class HB { public string id; public int dmg; public float knock; public Vector3 pa, pb; }
        readonly Dictionary<string, HB> _hit = new Dictionary<string, HB>();

        /// <summary>World size of one native (boss-size) metre.</summary>
        float S => _model != null ? _model.lossyScale.x : 0.27f;
        float SlowFactor => _brain != null ? _brain.SlowFactor : 1f;
        bool Busy => _mode == Mode.Attack || _mode == Mode.Charge;

        // ------------------------------------------------------------------ init (called by CreatureVisuals)
        public void Init(Transform model)
        {
            _model = model;
            _brain = GetComponent<EnemyBrain>();
            _hp = GetComponent<Health>(); _lock = GetComponent<LockOnTarget>(); _cc = GetComponent<CharacterController>();
            if (_brain != null) { _brain.ExternalControl = true; _brain.DestroyDelay = 6f; }
            _anim = model.GetComponent<Animator>();
            if (_anim == null) _anim = model.GetComponentInChildren<Animator>();
            _anim.applyRootMotion = false;
            _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _motion = Resources.Load<FragmentMotion>(MotionPath);
            if (_motion == null) Debug.LogWarning("[Fragment] Missing Resources/" + MotionPath + " (no root motion)");

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
            _rootBone = B("Root"); _head = B("Head"); _spine3 = B("Spine3"); _cog = B("COG");
            _blade = B("Blade.R"); _stump = B("Stump.L"); _tarsusL = B("Tarsus.L"); _tarsusR = B("Tarsus.R");
            _footL = B("Foot.L"); _footR = B("Foot.R");
            for (int i = 1; i <= 10; i++) { var t = B("Tail" + i); if (t != null) _tail.Add(t); }

            // rest-pose tips (native creature space, Blender (-x, z, -y)), placed through the model so its scale applies
            _bladeTipLocal = _blade.InverseTransformPoint(model.TransformPoint(new Vector3(15.48f, 0.09f, 36.9f)));
            _stumpTipLocal = _stump.InverseTransformPoint(model.TransformPoint(new Vector3(-8.28f, 8.82f, 7.38f)));
            if (_tarsusL != null) _tarsusTipLocalL = _tarsusL.InverseTransformPoint(model.TransformPoint(new Vector3(-5.58f, 12.06f, -6.84f)));
            if (_tarsusR != null) _tarsusTipLocalR = _tarsusR.InverseTransformPoint(model.TransformPoint(new Vector3(5.58f, 12.06f, -6.84f)));
            _rootRestRel = Quaternion.Inverse(transform.rotation) * _rootBone.rotation;

            AddHurtboxes(bones);
            var rb = _model.gameObject.GetComponent<Rigidbody>();
            if (rb == null) rb = _model.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;

            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) { smr.updateWhenOffscreen = false; if (smr.sharedMaterials.Length > 2) _fxMat = smr.materials[2]; }

            _hp.Damaged += OnDamaged;
            _hp.Died += OnDied;
            _hp.DamageFilter = FilterDamage;
            BuildTable();
            Play("Idle_Breath", 0f, Random.Range(0.85f, 1.1f));
            _clipTime = Random.Range(0f, 3f);
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Start()
        {
            _home = transform.position; _homeYaw = transform.eulerAngles.y;
            _nextIdleTurn = Time.time + Random.Range(5f, 10f);
            if (_cc != null) { _cc.slopeLimit = 50f; _cc.stepOffset = 0.45f; }
        }

        // ------------------------------------------------------------------ main loop
        void Update()
        {
            if (_anim == null) return;
            FindPlayer();
            if (Time.unscaledTime < _hitStopUntil) { _anim.speed = 0f; return; }
            float slow = SlowFactor;
            float dt = Time.deltaTime * slow;
            _modeTime += dt;

            if (_mode != Mode.Dead) Gravity();

            // holds freeze the clip (and its root motion) at the wind-up peak
            if (_holdLeft > 0f)
            {
                _holdLeft -= dt; _anim.speed = 0f;
                if (_atk != null) TrackPlayer(_atk.lateTrack * 2f * TurnMul, dt);
                if (_holdLeft <= 0f) _anim.speed = _playSpeed * slow;
                return;
            }
            _anim.speed = _playSpeed * slow;
            AdvanceClip(dt * _playSpeed);

            if (_mode == Mode.Dead) return;
            if (Time.time - _lastDamaged > 4f) _stance = Mathf.Max(0f, _stance - 15f * Time.deltaTime);
            if (_mode != Mode.Unaware && _mode != Mode.Return && CheckLeash()) return;
            switch (_mode)
            {
                case Mode.Unaware: Unaware(dt); break;
                case Mode.Alert: if (ClipDone() || _modeTime > 1.2f) EnterStalk(); else TrackPlayer(90f * TurnMul, dt); break;
                case Mode.Stalk: Stalk(dt); break;
                case Mode.Move: TickMove(dt); break;
                case Mode.Turn: if (ClipDone()) EnterStalk(); break;
                case Mode.Attack: TickAttack(dt); break;
                case Mode.Charge: TickCharge(dt); break;
                case Mode.Stagger: if (ClipDone()) EnterStalk(); break;
                case Mode.Return: TickReturn(dt); break;
            }
            Separate(dt);
            TickFissure();
        }

        void LateUpdate()
        {
            if (_rootBone == null) return;
            PinRoot();
            SweepHitboxes();
            if (_lock != null && _lock.AimPoint != null && _head != null && _spine3 != null)
            {
                bool low = _head.position.y - transform.position.y < 9f * S;
                _lock.AimPoint.position = low ? _head.position : _spine3.position;
            }
        }

        void Gravity()
        {
            if (_cc == null || !_cc.enabled) return;
            _vy = _grounded ? -2f : Mathf.Max(_vy - 20f * Time.deltaTime, -30f);
            _grounded = (_cc.Move(new Vector3(0f, _vy * Time.deltaTime, 0f)) & CollisionFlags.Below) != 0;
        }

        // ------------------------------------------------------------------ clip playback + root motion
        void Play(string clip, float fade = 0.25f, float speed = 1f, float stride = 1f)
        {
            _anim.CrossFadeInFixedTime(clip, fade, 0, 0f);
            _clip = clip; _clipTime = 0f; _playSpeed = speed; _strideMul = stride; _holdLeft = 0f;
            _track = _motion != null ? _motion.Get(clip) : null;
            if (_track != null) _track.Sample(0f, out _lastP, out _lastY); else { _lastP = Vector3.zero; _lastY = 0f; }
        }

        void PlayMove(string clip, float fade = 0.3f) => Play(clip, fade, MoveSpeed, Stride);
        void PlayAttack(string clip, float fade = 0.2f) => Play(clip, fade, AttackSpeed, 1f);

        bool ClipDone() => _track == null ? _clipTime > 1.5f : (!_track.loop && _clipTime >= _track.length - 0.02f);

        void AdvanceClip(float dt)
        {
            _clipTime += dt;
            if (_track == null) return;
            float t = _clipTime;
            if (_track.loop && t >= _track.length)
            {
                _track.Sample(_track.length, out var pe, out var ye);
                ApplyRoot(pe - _lastP, ye - _lastY);
                _clipTime -= _track.length; t = _clipTime;
                _track.Sample(0f, out _lastP, out _lastY);
            }
            _track.Sample(Mathf.Min(t, _track.length), out var p, out var y);
            ApplyRoot(p - _lastP, y - _lastY);
            _lastP = p; _lastY = y;
        }

        void ApplyRoot(Vector3 dLocal, float dYaw)
        {
            if (_mode == Mode.Dead) return;
            // the root offset is measured in the clip's starting frame: rotate by the yaw accumulated so far in the clip
            Vector3 d = transform.rotation * Quaternion.Euler(0f, -_lastY, 0f) * new Vector3(dLocal.x, 0f, dLocal.z);
            d *= S * _strideMul;
            if (_cc != null && _cc.enabled) _cc.Move(d); else transform.position += d;
            transform.rotation = Quaternion.Euler(0f, dYaw, 0f) * transform.rotation;
        }

        void PinRoot()
        {
            // keep the Root bone over the GameObject (height kept: leaps and landings are in the pose)
            Vector3 off = transform.InverseTransformPoint(_rootBone.position);
            _rootBone.position = transform.TransformPoint(new Vector3(0f, off.y, 0f));
            Quaternion rel = Quaternion.Inverse(transform.rotation) * _rootBone.rotation;
            Vector3 f = (rel * Quaternion.Inverse(_rootRestRel)) * Vector3.forward;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            _rootBone.rotation = transform.rotation * Quaternion.Euler(0f, -yaw, 0f) * rel;
        }

        // ------------------------------------------------------------------ awareness, leash, group
        float Dist => _player == null ? 999f : Flat(_player.transform.position - transform.position).magnitude;
        float NDist => Dist / Mathf.Max(0.01f, S);                         // distance in native metres (for the attack table)
        float Angle => _player == null ? 0f : Vector3.SignedAngle(transform.forward, Flat(_player.transform.position - transform.position), Vector3.up);
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        void Unaware(float dt)
        {
            if (_player != null && !_player.IsDead)
            {
                float d = Dist;
                if (d < CloseNotice || (d < DetectRadius && Mathf.Abs(Angle) < ViewAngle)) { Aggro(true); return; }
            }
            if (_clip == "Idle_Breath" && Time.time >= _nextIdleTurn)
            {   // shift its weight now and then so a group doesn't stand frozen
                _nextIdleTurn = Time.time + Random.Range(7f, 13f);
                PlayMove(Random.value < 0.5f ? "Turn_90_L" : "Turn_90_R");
            }
            else if (_clip != "Idle_Breath" && ClipDone()) Play("Idle_Breath", 0.4f, Random.Range(0.85f, 1.1f));
        }

        public void Wake() { FindPlayer(); Aggro(false); }

        void Aggro(bool alertGroup)
        {
            if (_mode != Mode.Unaware && _mode != Mode.Return) return;
            _mode = Mode.Alert; _modeTime = 0f; _lostSince = -1f;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;          // hitboxes follow the bones even off-camera
            _nextAttackAt = Time.time + Random.Range(0.6f, 1.6f);
            Play("Idle_Menace", 0.25f, MoveSpeed);
            if (!alertGroup) return;
            foreach (var o in All)
                if (o != this && o._mode == Mode.Unaware && (o.transform.position - transform.position).sqrMagnitude < GroupAlertRadius * GroupAlertRadius)
                    o.Aggro(false);
        }

        bool CheckLeash()
        {
            if (Boss && Dormant.Player.ShadowArts.Unseen) return false;
            bool lost = _player == null || _player.IsDead || (!Boss && (Dist > LoseRadius || Flat(transform.position - _home).magnitude > LeashRadius));
            if (!lost) { _lostSince = -1f; return false; }
            if (_lostSince < 0f) _lostSince = Time.time;
            if (Time.time - _lostSince < (_player == null || _player.IsDead ? 1f : LoseTime) || Busy) return false;
            _mode = Mode.Return; _modeTime = 0f; _atk = null; ClearHitboxes();
            PlayMove("Walk");
            return true;
        }

        void TickReturn(float dt)
        {
            Vector3 to = Flat(_home - transform.position);
            if (to.magnitude < 1.5f || _modeTime > 30f)
            {
                _hp.Heal(_hp.Max);
                _stance = 0f; _mode = Mode.Unaware; _modeTime = 0f;
                _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                transform.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
                Play("Idle_Breath", 0.4f);
                return;
            }
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), 120f * dt);
            if (_player != null && !_player.IsDead && Dist < CloseNotice) { _mode = Mode.Unaware; Aggro(true); }
        }

        /// <summary>Only one Fragment in a group swings at a time; the others circle and wait their turn.</summary>
        bool TokenFree()
        {
            foreach (var o in All)
                if (o != this && o.Busy && (o.transform.position - transform.position).sqrMagnitude < TokenRadius * TokenRadius) return false;
            return true;
        }

        void Separate(float dt)
        {
            if (_cc == null || !_cc.enabled) return;
            float keep = 3.2f;
            foreach (var o in All)
            {
                if (o == this || o._mode == Mode.Dead) continue;
                Vector3 away = Flat(transform.position - o.transform.position);
                float d = away.magnitude;
                if (d < keep && d > 0.01f) _cc.Move(away / d * (keep - d) * 1.5f * dt);
            }
        }

        // ------------------------------------------------------------------ decisions
        void EnterStalk()
        {
            _mode = Mode.Stalk; _modeTime = 0f; _atk = null;
            ClearHitboxes();
            _nextDecision = Time.time + Random.Range(0.25f, 0.6f);
            if (_clip != "Idle_Menace" && _clip != "Strafe_L" && _clip != "Strafe_R" && _clip != "Walk") Play("Idle_Menace", 0.3f, MoveSpeed);
        }

        void Stalk(float dt)
        {
            if (_player == null) return;
            float nd = NDist, ang = Angle;

            if (Time.time >= _nextDecision)
            {
                _nextDecision = Time.time + Random.Range(0.3f, 0.7f);
                if (Time.time >= _nextAttackAt && TokenFree())
                {
                    var a = Pick(nd, ang);
                    if (a != null) { StartAttack(a); return; }
                }
                if (Mathf.Abs(ang) > 70f)
                {
                    PlayMove(ang > 0 ? "Turn_90_R" : "Turn_90_L", 0.2f);
                    _mode = Mode.Turn; _modeTime = 0f; return;
                }
                bool waiting = !TokenFree();                                // another Fragment is attacking: hang back and circle
                if (nd > (waiting ? 34f : 24f)) { PlayMove("Walk"); _mode = Mode.Move; _modeTime = 0f; return; }
                if (nd < 8f && Random.value < 0.5f) { PlayMove("Step_Back", 0.2f); _mode = Mode.Move; _modeTime = 0f; return; }
                if (Random.value < (waiting ? 0.8f : 0.55f))
                {
                    if (Random.value < 0.3f) _strafeSign = -_strafeSign;
                    PlayMove(_strafeSign > 0 ? "Strafe_R" : "Strafe_L"); _mode = Mode.Move; _modeTime = 0f; return;
                }
            }
            TrackPlayer(18f * TurnMul, dt);
        }

        void TickMove(float dt)
        {
            TrackPlayer((_clip == "Walk" ? 22f : 14f) * TurnMul, dt);
            float dur = _clip == "Walk" ? 1.6f : 1.5f;
            if (_clip == "Step_Back") { if (ClipDone()) EnterStalk(); return; }
            if (_modeTime > dur || (_clip == "Walk" && NDist < 16f)) EnterStalk();
            else if (Time.time >= _nextAttackAt && Time.time >= _nextDecision && TokenFree())
            {
                _nextDecision = Time.time + 0.4f;
                var a = Pick(NDist, Angle);
                if (a != null && Random.value < 0.6f) StartAttack(a);
            }
        }

        void TrackPlayer(float degPerSec, float dt)
        {
            if (_player == null || degPerSec <= 0f) return;
            Vector3 to = Flat(_player.transform.position - transform.position);
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), degPerSec * dt);
        }

        Atk Pick(float nd, float ang)
        {
            float a = Mathf.Abs(ang); bool rear = a > 115f;
            float total = 0f; var opts = new List<KeyValuePair<Atk, float>>();
            foreach (var k in _atks)
            {
                if (Time.time < k.next) continue;
                if (nd < k.minR || nd > k.maxR) continue;
                if (k.rear != rear && !(k.close && nd < 12f)) continue;
                if (!k.rear && a > k.maxAngle) continue;
                if (_recent.Count >= 2 && _recent[_recent.Count - 1] == k.name && _recent[_recent.Count - 2] == k.name) continue;
                float w = k.weight;
                if (k.close && nd < 10f) w *= 5f;                       // players hugging the legs get stomped
                opts.Add(new KeyValuePair<Atk, float>(k, w)); total += w;
            }
            if (opts.Count == 0) return null;
            float r = Random.value * total;
            foreach (var o in opts) { r -= o.Value; if (r <= 0f) return o.Key; }
            return opts[opts.Count - 1].Key;
        }

        // ------------------------------------------------------------------ attacks
        void StartAttack(Atk a)
        {
            _atk = a; _atkFrame = 0f; _lastFrameInt = -1; _rollRead = false;
            a.next = Time.time + a.cooldown;
            _recent.Add(a.name); if (_recent.Count > 6) _recent.RemoveAt(0);
            PlayAttack(a.clip);
            _mode = Mode.Attack; _modeTime = 0f;
        }

        bool Cross(int f) => _lastFrameInt < f && (int)_atkFrame >= f;

        void TickAttack(float dt)
        {
            var a = _atk; if (a == null) { EnterStalk(); return; }
            _atkFrame = _clipTime * Fps;
            if ((int)_atkFrame < a.lockFrame) TrackPlayer(a.trackSpeed * TurnMul, dt); else TrackPlayer(a.lateTrack * TurnMul, dt);

            // roll reading: rolled too early during the wind-up -> keep holding until the i-frames run out
            if (a.lockFrame > 8 && !_rollRead && _player != null && _atkFrame >= a.lockFrame - 10 && _atkFrame < a.lockFrame - 3 && _player.IsInvulnerable && Random.value < 0.5f)
                _rollRead = true;

            switch (a.name)
            {
                case "BladeSweep":
                    if (Cross(20)) Hold(12);
                    if (Cross(24)) HitOn("Blade", 1, 1.5f);
                    if (Cross(34)) HitOff("Blade");
                    break;
                case "WoundLash":
                    if (Cross(20)) Hold(8);
                    if (Cross(22)) HitOn("Blade", 1, 1.5f);
                    if (Cross(31)) HitOff("Blade");
                    if (Cross(36)) Hold(10);                                // the gap that catches rhythm-rollers
                    if (Cross(39)) HitOn("Stump", 2, 2f);
                    if (Cross(44)) { HitOff("Stump"); Impact(StumpTip, 7f, 1, 2f, 0.15f); FxBurst(StumpTip, new Color(1f, 0.5f, 0.2f), 8f * S); }
                    break;
                case "PillarDrop":
                    if (Cross(26) && Random.value < 0.2f) { Feint("BladeSweep", 18f); return; }
                    if (Cross(34)) Hold(12);
                    if (Cross(40)) HitOn("Blade", 2, 2f);
                    if (Cross(45)) { HitOff("Blade"); Vector3 tip = BladeTip; Impact(tip, 6f, 1, 1.5f, 0.2f); Fissure(_blade.position, tip, 2.5f); }
                    break;
                case "HoofQuake":
                    if (Cross(28)) { Vector3 c = (_footL.position + _footR.position) * 0.5f; Impact(c, 13f, 1, 3f, 0.2f); FxRing(c, 13f * S, 0.4f, new Color(0.7f, 0.9f, 1f)); }
                    break;
                case "MantisStrike":
                    if (Cross(16)) Hold(8);
                    if (Cross(20)) { HitOn("TarsusL", 2, 1.5f); HitOn("TarsusR", 2, 1.5f); }
                    if (Cross(23)) Impact((TarsusTipL + TarsusTipR) * 0.5f, 5f, 2, 1.5f, 0.15f);
                    if (Cross(26)) { HitOff("TarsusL"); HitOff("TarsusR"); }
                    break;
                case "PlateDrag":
                    if (Cross(16)) HitOn("Tail", 1, 2.5f);
                    if (Cross(27)) HitOff("Tail");
                    break;
                case "TurnSweep":
                    if (Cross(10)) HitOn("Blade", 1, 1.5f);
                    if (Cross(60)) HitOff("Blade");
                    break;
                case "Charge":
                    if (ClipDone()) { BeginLurch(); return; }
                    break;
            }
            _lastFrameInt = (int)_atkFrame;
            if (ClipDone()) { _nextAttackAt = Time.time + Breather(0.7f, 1.4f); EnterStalk(); }
        }

        void Hold(int maxFrames)
        {
            if (maxFrames <= 0) return;
            float frames = Random.Range(0, maxFrames + 1);
            if (_rollRead && _player != null && _player.IsInvulnerable) frames = Mathf.Max(frames, maxFrames * 1.6f);
            _holdLeft = frames / Fps;
        }

        void Feint(string into, float startFrame)
        {
            var a = _atks.Find(k => k.name == into);
            if (a == null) return;
            _atk = a; _lastFrameInt = (int)startFrame - 1;
            _anim.CrossFadeInFixedTime(a.clip, 0.18f, 0, startFrame / Fps);
            _clip = a.clip; _track = _motion != null ? _motion.Get(a.clip) : null; _clipTime = startFrame / Fps;
            if (_track != null) _track.Sample(_clipTime, out _lastP, out _lastY);
        }

        // ------------------------------------------------------------------ lurching charge
        float _lurchUntil; bool _lurchCommitted;
        void BeginLurch()
        {
            Play("Lurch", 0.15f, MoveSpeed, Stride);
            _mode = Mode.Charge; _modeTime = 0f; _lurchCommitted = false;
            _lurchUntil = Time.time + 2.2f;
            HitOn("Body", 2, 3f);
        }

        void TickCharge(float dt)
        {
            if (_clip == "Lurch")
            {
                float nd = NDist;
                if (!_lurchCommitted) { TrackPlayer(60f * TurnMul, dt); if (nd < 16f) _lurchCommitted = true; }
                if (Time.time > _lurchUntil || (_lurchCommitted && _modeTime > 0.5f && nd > 20f) || nd < 5f)
                {
                    HitOff("Body");
                    Play("Charge_End", 0.15f, AttackSpeed, 1f);
                    HitOn("Blade", 1, 1.5f);
                }
            }
            else if (_clip == "Charge_End")
            {
                if (_clipTime > 0.7f) HitOff("Blade");
                if (ClipDone()) { _nextAttackAt = Time.time + Breather(1f, 1.6f); EnterStalk(); }
            }
            else EnterStalk();
        }

        // ------------------------------------------------------------------ stance, damage, death
        int FilterDamage(int amount, GameObject source)
        {
            if (_mode == Mode.Dead) return 0;
            if (Time.time < _critUntil) amount *= 2;
            return amount;
        }

        void OnDamaged(int amount, GameObject source)
        {
            _lastDamaged = Time.time;
            if (_mode == Mode.Dead) return;
            if (_mode == Mode.Unaware || _mode == Mode.Return) { _mode = Mode.Unaware; Aggro(true); }
            if (_mode == Mode.Stagger) return;
            _stance += amount;
            if (_stance >= StanceBreak)
            {   // stance broken: it drops, and the next few seconds of hits count double
                _stance = 0f; _mode = Mode.Stagger; _modeTime = 0f; _atk = null; ClearHitboxes();
                Play("Stagger_Heavy", 0.15f, 1.6f);
                _critUntil = Time.time + CritSeconds;
                CameraShake.Shake(0.08f, 0.3f);
            }
            else if (!Busy && _mode != Mode.Alert && Random.value < (_boss ? 0.04f : 0.2f))
            {   // a light flinch when caught off guard (attacks have hyper-armour)
                _mode = Mode.Stagger; _modeTime = 0f;
                Play("Stagger_Light", 0.1f, 1.4f);
            }
        }

        void OnDied()
        {
            _mode = Mode.Dead; ClearHitboxes(); StopAllCoroutines(); _holdLeft = 0f;
            Play("Death", 0.25f, 3f);
            if (_fxMat != null && _fxMat.HasProperty("_BaseColor")) StartCoroutine(FadeFx());
        }

        IEnumerator FadeFx()
        {
            float t = 0f;
            while (t < 5f) { t += Time.deltaTime; _fxMat.SetColor("_BaseColor", Color.Lerp(_fxMat.GetColor("_BaseColor"), Color.black, Time.deltaTime * 1.2f)); yield return null; }
        }

        // ------------------------------------------------------------------ hitboxes
        Vector3 BladeTip => _blade.TransformPoint(_bladeTipLocal);
        Vector3 StumpTip => _stump.TransformPoint(_stumpTipLocal);
        Vector3 TarsusTipL => _tarsusL.TransformPoint(_tarsusTipLocalL);
        Vector3 TarsusTipR => _tarsusR.TransformPoint(_tarsusTipLocalR);

        void Segment(string id, out Vector3 a, out Vector3 b, out float r)
        {
            float s = S;
            switch (id)
            {
                case "Blade": a = _blade.position; b = BladeTip; r = 1.6f * s; return;
                case "Stump": a = _stump.position; b = StumpTip + (StumpTip - _stump.position).normalized * 1.5f * s; r = 1.8f * s; return;
                case "TarsusL": a = _tarsusL.position; b = TarsusTipL; r = 1.2f * s; return;
                case "TarsusR": a = _tarsusR.position; b = TarsusTipR; r = 1.2f * s; return;
                case "Tail": a = _tail[Mathf.Min(3, _tail.Count - 1)].position; b = _tail[_tail.Count - 1].position; r = 1.8f * s; return;
                default: a = _cog.position + (transform.forward * 6f + Vector3.down * 4f) * s; b = _cog.position + (-transform.forward * 4f + Vector3.down * 4f) * s; r = 4.5f * s; return;
            }
        }

        void HitOn(string id, int dmg, float knock)
        {
            var h = new HB { id = id, dmg = Mathf.Min(DamageCap, dmg), knock = knock };
            Segment(id, out h.pa, out h.pb, out _);
            _hit[id] = h;
        }
        void HitOff(string id) => _hit.Remove(id);
        void ClearHitboxes() => _hit.Clear();

        readonly Collider[] _overlaps = new Collider[16];
        readonly List<string> _hitKeys = new List<string>();
        void SweepHitboxes()
        {
            if (_hit.Count == 0 || _player == null) return;
            _hitKeys.Clear(); _hitKeys.AddRange(_hit.Keys);
            foreach (var key in _hitKeys)
            {
                var h = _hit[key];
                Segment(h.id, out var a, out var b, out var r);
                const int steps = 4;
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 pa = Vector3.Lerp(h.pa, a, t), pb = Vector3.Lerp(h.pb, b, t);
                    int n = Physics.OverlapCapsuleNonAlloc(pa, pb, r, _overlaps, ~0, QueryTriggerInteraction.Ignore);
                    bool got = false;
                    for (int i = 0; i < n; i++)
                        if (_overlaps[i].GetComponentInParent<Health>() == _player) { got = true; break; }
                    if (got) { if (Hit(h.dmg, h.knock)) _hit.Remove(key); break; }
                }
                if (_hit.ContainsKey(key)) { h.pa = a; h.pb = b; }
            }
        }

        bool Hit(int dmg, float knock)
        {
            if (_player == null) return false;
            dmg = Mathf.Clamp(dmg, 1, DamageCap);
            if (!_player.TakeDamage(dmg, gameObject)) return false;          // roll i-frames respected
            _player.SetInvulnerable(PostHitInvuln);                          // no 3-hit chains from one string
            _hitStopUntil = Time.unscaledTime + (dmg >= 2 ? 0.07f : 0.04f);
            CameraShake.Shake(dmg >= 2 ? 0.14f : 0.08f, 0.2f);
            if (knock > 0f && _playerCc != null) StartCoroutine(Knockback(_player.transform.position - transform.position, knock));
            return true;
        }

        /// <summary>Area hit. radius is in native metres; knock in world metres.</summary>
        void Impact(Vector3 c, float nativeRadius, int dmg, float knock, float shake)
        {
            float radius = nativeRadius * S;
            if (shake > 0f) CameraShake.Shake(shake, 0.3f);
            Dormant.Audio.SceneAudioDirector.PlayImpact(c);
            FxBurst(c, new Color(0.8f, 0.92f, 1f), radius * 0.5f);
            if (_player == null) return;
            Vector3 d = _player.transform.position - c;
            if (Flat(d).magnitude <= radius && Mathf.Abs(d.y) < 2.5f) Hit(dmg, knock);
        }

        void Fissure(Vector3 a, Vector3 b, float seconds)
        {
            _fissureA = GroundAt(a); _fissureB = GroundAt(b); _fissureUntil = Time.time + seconds; _fissureNextTick = Time.time + 0.2f;
            _fissureWidth = Mathf.Max(0.5f, 1.4f * S);
            var lr = MakeLine(new Color(0.6f, 0.9f, 1f, 0.9f), _fissureWidth);
            lr.positionCount = 2; lr.SetPosition(0, _fissureA + Vector3.up * 0.1f); lr.SetPosition(1, _fissureB + Vector3.up * 0.1f);
            Destroy(lr.gameObject, seconds);
        }

        void TickFissure()
        {
            if (Time.time > _fissureUntil || _player == null || Time.time < _fissureNextTick) return;
            _fissureNextTick = Time.time + 0.6f;
            Vector3 p = _player.transform.position, ab = _fissureB - _fissureA;
            float t = Mathf.Clamp01(Vector3.Dot(p - _fissureA, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
            if (Flat(p - (_fissureA + ab * t)).magnitude < _fissureWidth * 0.6f) Hit(1, 0.5f);
        }

        IEnumerator Knockback(Vector3 dir, float metres)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = transform.forward; dir.Normalize();
            float t = 0f, dur = 0.2f;
            while (t < dur && _playerCc != null)
            {
                t += Time.deltaTime;
                if (_playerCc.enabled) _playerCc.Move(dir * (metres / dur) * Time.deltaTime);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ hurtboxes (radii in native metres)
        void AddHurtboxes(Dictionary<string, Transform> bones)
        {
            float s = S;
            var chain = new (string bone, string end, float r)[]
            {
                ("Spine1", "Spine2", 3.4f), ("Spine2", "Spine3", 3.8f), ("Spine3", "Spine4", 3.8f), ("Spine4", "Neck1", 3.0f),
                ("Neck1", "Neck2", 1.6f), ("Neck2", "Neck3", 1.5f), ("Neck3", "Neck4", 1.4f), ("Neck4", "Neck5", 1.3f), ("Neck5", "Head", 1.3f),
                ("Clav.R", "UpperArm.R", 1.6f), ("UpperArm.R", "Forearm.R", 1.5f), ("Forearm.R", "Blade.R", 1.3f),
                ("Clav.L", "Stump.L", 1.6f),
                ("Thigh.L", "Shin.L", 1.6f), ("Shin.L", "Foot.L", 1.2f), ("Thigh.R", "Shin.R", 1.6f), ("Shin.R", "Foot.R", 1.2f),
                ("Femur.L", "Tibia.L", 1.0f), ("Tibia.L", "Tarsus.L", 0.8f), ("Femur.R", "Tibia.R", 1.0f), ("Tibia.R", "Tarsus.R", 0.8f),
                ("Tail1", "Tail2", 1.6f), ("Tail2", "Tail3", 1.4f), ("Tail3", "Tail4", 1.2f), ("Tail4", "Tail5", 1.0f),
            };
            foreach (var c in chain)
                if (bones.TryGetValue(c.bone, out var b) && bones.TryGetValue(c.end, out var e)) Capsule(b, b.InverseTransformPoint(e.position), c.r * s);
            if (_head != null) Sphere(_head, 1.8f * s);
            if (_stump != null) Capsule(_stump, _stumpTipLocal, 1.4f * s);
        }

        static void Capsule(Transform bone, Vector3 endLocal, float radius)
        {
            float len = endLocal.magnitude; if (len < 1e-3f) return;
            var go = new GameObject("Hurtbox");
            go.layer = 2;
            go.transform.SetParent(bone, false);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, endLocal / len);
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true; col.direction = 1;
            float s = Mathf.Max(1e-4f, bone.lossyScale.x);
            col.radius = radius / s; col.height = len + col.radius * 2f; col.center = new Vector3(0f, len * 0.5f, 0f);
        }

        static void Sphere(Transform bone, float radius)
        {
            var go = new GameObject("Hurtbox"); go.layer = 2; go.transform.SetParent(bone, false);
            var col = go.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = radius / Mathf.Max(1e-4f, bone.lossyScale.x);
        }

        // ------------------------------------------------------------------ helpers
        void FindPlayer()
        {
            if (Dormant.Player.ShadowArts.Unseen) { _player = null; return; }
            if (_player != null) return;
            foreach (var go in GameObject.FindGameObjectsWithTag("Player"))
            {
                var h = go.GetComponent<Health>(); if (h == null) continue;
                _player = h;
                _playerCc = h.GetComponent<CharacterController>();
                if (_playerCc == null) _playerCc = h.GetComponentInParent<CharacterController>();
                return;
            }
        }

        Vector3 GroundAt(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 10f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 g = new Vector3(p.x, transform.position.y, p.z);
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (_player != null && h.collider.transform.IsChildOf(_player.transform.root)) continue;
                if (h.distance < best) { best = h.distance; g = h.point; }
            }
            return g;
        }

        static readonly Dictionary<Color, Material> _fxMats = new Dictionary<Color, Material>();
        static Material FxMaterial(Color c)
        {
            if (_fxMats.TryGetValue(c, out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            m = new Material(sh);
            if (m.HasProperty("_Surface")) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); }
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            if (m.HasProperty("_SrcBlend")) { m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f); }
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
            _fxMats[c] = m; return m;
        }

        LineRenderer MakeLine(Color c, float width)
        {
            var go = new GameObject("FragmentFxLine");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Dormant.World.ParticleMaterials.Soft(true); lr.alignment = LineAlignment.TransformZ; go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);   // lies on the ground
            lr.widthMultiplier = width; lr.positionCount = 2;
            lr.startColor = lr.endColor = c; lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lr;
        }

        void FxRing(Vector3 c, float radius, float seconds, Color col) => StartCoroutine(FxRingCo(c, radius, seconds, col));
        IEnumerator FxRingCo(Vector3 c, float radius, float seconds, Color col)
        {
            var lr = MakeLine(col, 0.25f); lr.loop = true; lr.positionCount = 48; float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime; float r = radius * Mathf.SmoothStep(0.1f, 1f, t / seconds);
                for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2f; lr.SetPosition(i, c + new Vector3(Mathf.Sin(a) * r, 0.2f, Mathf.Cos(a) * r)); }
                yield return null;
            }
            Destroy(lr.gameObject, 0.1f);
        }

        void FxBurst(Vector3 at, Color c, float size)
        {
            var go = new GameObject("FragmentFxBurst"); go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = 0.5f; main.loop = false; main.startLifetime = 0.7f; main.startSpeed = size * 2.2f;
            main.startSize = Mathf.Clamp(size * 0.18f, 0.08f, 0.6f); main.startColor = c; main.gravityModifier = 0.8f; main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 25) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = size * 0.3f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Dormant.World.ParticleMaterials.Soft(true);
            var fade = ps.sizeOverLifetime; fade.enabled = true; fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            ps.Play(); Destroy(go, 1.5f);
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_hp != null) { _hp.Damaged -= OnDamaged; _hp.Died -= OnDied; _hp.DamageFilter = null; }
        }
    }
}
