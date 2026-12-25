using System;
using System.Collections;
using System.Collections.Generic;
using Dormant.Audio;
using Dormant.Combat;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Player
{
    /// <summary>
    /// Sword combat, dodge roll and stamina.
    ///
    /// Each swing has three phases:  wind-up  ->  active (the blade can hit)  ->  recovery.
    /// You are committed until the active phase ends; after that you can roll or chain the next swing.
    /// Inputs pressed too early are buffered for a short time, so the game never feels like it ate a press.
    ///
    /// Hits come from the sword blade itself (SwordRig): the blade's path between frames is swept with capsules,
    /// so what you see is what hits.
    ///
    /// Stamina: rolls, swings and sprinting cost stamina; it regenerates after a short pause.
    /// Controls: LMB / gamepad X = attack. Tap Left Shift / gamepad B = roll. Hold Shift = sprint.
    /// </summary>
    [RequireComponent(typeof(ThirdPersonController), typeof(CharacterController), typeof(Health))]
    public class PlayerCombat : MonoBehaviour
    {
        public enum State { Idle, Attacking, Rolling }
        enum Buffered { None, Attack, Roll }

        [Serializable]
        public class Swing
        {
            public int damage = 10;
            public float duration = 0.45f;
            [Range(0, 1)] public float activeStart = 0.30f;   // normalized time the blade starts hitting
            [Range(0, 1)] public float activeEnd = 0.55f;     // after this you may roll or chain
            public float lunge = 3f;
            public float stamina = 12f;
        }

        [Header("Combo (3 swings)")]
        [SerializeField] Swing[] combo =
        {
            new Swing { damage = 10, duration = 0.46f, activeStart = 0.30f, activeEnd = 0.56f, lunge = 3.0f, stamina = 12f },
            new Swing { damage = 10, duration = 0.46f, activeStart = 0.30f, activeEnd = 0.56f, lunge = 3.0f, stamina = 12f },
            new Swing { damage = 20, duration = 0.62f, activeStart = 0.38f, activeEnd = 0.62f, lunge = 4.0f, stamina = 18f },
        };
        [SerializeField] float bladeRadius = 0.28f;
        [SerializeField] float hitStop = 0.07f;
        [SerializeField] float inputBuffer = 0.35f;

        [Header("Roll")]
        // Tap Left Shift / B = dodge (hold Shift = sprint). Plays the Mixamo "Standing Dodge Forward" clip through PlayerMoveset.
        // Deliberately NOT serialized, so older scenes that stored "false" cannot switch it off again.
        bool dodgeEnabled = true;
        [SerializeField] float rollDuration = 1f;
        [SerializeField] float rollStartSpeed = 6f;
        [SerializeField] float rollEndSpeed = 2f;
        [SerializeField] Vector2 rollIFrames = new Vector2(0.02f, 0.9f); // seconds from roll start

        /// <summary>Set by bosses that need tighter dodging (THE FRAGMENT: 0.42 s). Null = use rollIFrames.</summary>
        public static float? BossRollIFrameEnd;
        [SerializeField] float backstepDuration = 0.3f;
        [SerializeField] float backstepSpeed = 8f;
        [SerializeField] float rollStamina = 25f;
        [SerializeField] float shiftTapTime = 0.22f;

        [Header("Stamina")]
        [SerializeField] float maxStamina = 100f;
        [SerializeField] float staminaRegen = 45f;
        [SerializeField] float staminaRegenDelay = 0.55f;
        [SerializeField] float sprintDrain = 18f;

        [Header("Essence")]
        [SerializeField] float maxEssence = 100f;
        [SerializeField] float essencePerHit = 11f;

        // ---- public state (read by SwordRig, HUD, stats) ----
        public State CurrentState => _state;
        public float StateProgress => _state == State.Idle ? 0f : Mathf.Clamp01(_stateTimer / CurrentDuration);
        public int ComboIndex => _comboIndex;
        public bool IsActiveFrames => _state == State.Attacking && StateProgress >= combo[_comboIndex].activeStart && StateProgress <= combo[_comboIndex].activeEnd;
        public Vector3 RollDirection { get; private set; }
        public bool IsBackstep { get; private set; }
        public bool IsBusy => _state != State.Idle;
        /// <summary>True when the Animator has a "Roll" trigger (set up by Dormant > Setup Roll Animation).</summary>
        public bool UsesRollAnimation { get; private set; }
        public float RollDuration => rollDuration;

        /// <summary>Set by PlayerMoveset while it plays the dodge clip, so the procedural lean in SwordRig stays off.</summary>
        public bool RollClipPlaying { get; set; }

        public float Essence { get; private set; }
        public float MaxEssence => maxEssence;
        public float Stamina { get; private set; }
        public float MaxStamina => maxStamina;
        /// <summary>True after stamina hit zero, until it recovers a bit; sprinting is blocked meanwhile.</summary>
        public bool Exhausted => _exhausted;

        /// <summary>Set by PlayerStats.</summary>
        public int DamageBonus { get; set; }
        /// <summary>Set by ShadowArts (the blow that ends Vanish).</summary>
        public int ArtBonus { get; set; }
        const float SwordEdge = 1.35f;            // the blade itself, over the numbers saved in the prefabs
        public float EssenceGainMultiplier { get; set; } = 1f;
        public float AttackSpeedMultiplier { get; set; } = 1f;
        public float CritChance { get; set; }

        /// <summary>(world point, was critical)</summary>
        public event Action<Vector3, bool> HitLanded;
        public event Action StaminaFailed;

        ThirdPersonController _controller;
        StarterAssetsInputs _input;
        Health _health;
        PlayerLockOn _lockOn;
        SwordRig _rig;
        Animator _anim;
        float _rollClipLength = 1f;
        static readonly int RollHash = Animator.StringToHash("Roll");
        static readonly int RollSpeedHash = Animator.StringToHash("RollSpeed");
        Transform _cam;

        State _state;
        float _stateTimer;
        int _comboIndex;
        Buffered _buffered;
        float _bufferedAt;
        float _shiftDownTime = -1f;
        float _lastStaminaUse = -10f;
        bool _exhausted;
        readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();
        readonly Collider[] _overlaps = new Collider[32];

        float CurrentDuration => _state == State.Attacking ? combo[_comboIndex].duration
                               : _state == State.Rolling ? (IsBackstep ? backstepDuration : rollDuration) : 1f;

        // ---------------------------------------------------------------------

        void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _input = GetComponent<StarterAssetsInputs>();
            _health = GetComponent<Health>();
            _lockOn = GetComponent<PlayerLockOn>();
            _rig = GetComponent<SwordRig>();
            _anim = GetComponent<Animator>();
            DetectRollAnimation();
            _health.Damaged += (_, __) => { if (_state == State.Attacking) EndState(); };
            Stamina = maxStamina;
        }

        void DetectRollAnimation()
        {
            UsesRollAnimation = false;
            if (_anim == null || _anim.runtimeAnimatorController == null) return;
            foreach (var p in _anim.parameters)
                if (p.nameHash == RollHash && p.type == AnimatorControllerParameterType.Trigger) UsesRollAnimation = true;
            if (!UsesRollAnimation) return;
            foreach (var clip in _anim.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name.ToLowerInvariant().Contains("roll")) { _rollClipLength = clip.length; break; }
        }

        public void SetMaxEssence(float value)
        {
            maxEssence = Mathf.Max(1f, value);
            Essence = Mathf.Min(Essence, maxEssence);
        }

        public void SetMaxStamina(float value)
        {
            maxStamina = Mathf.Max(1f, value);
            Stamina = Mathf.Min(Stamina, maxStamina);
        }

        public void AddEssence(float amount) => Essence = Mathf.Clamp(Essence + amount, 0f, maxEssence);

        public bool SpendEssence(float amount)
        {
            if (Essence < amount) return false;
            Essence -= amount;
            return true;
        }

        /// <summary>Aspect abilities: spend stamina the same way rolls and swings do (fails and flashes the bar if too low).</summary>
        public bool SpendStamina(float minimum, float cost) => TrySpendStamina(minimum, cost);

        /// <summary>While an Aspect ability is moving the player, swings and rolls wait.</summary>
        public bool ExternalLock { get; set; }

        void Start() => Dormant.Enemies.BodyRoom.On(gameObject);

        void Update()
        {
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (GameplayManager.IsPaused || _health.IsDead)
            {
                if (_state != State.Idle && _health.IsDead) EndState();
                return;
            }

            ReadInput(out bool attackPressed, out bool rollPressed);
            if (rollPressed) { _buffered = Buffered.Roll; _bufferedAt = Time.time; }
            else if (attackPressed) { _buffered = Buffered.Attack; _bufferedAt = Time.time; }
            if (_buffered != Buffered.None && Time.time - _bufferedAt > inputBuffer) _buffered = Buffered.None;

            Tick();
            TryConsumeBuffer();
            UpdateStamina();
        }

        PlayerInventory _inventory;

        void ReadInput(out bool attack, out bool roll)
        {
            attack = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                     (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
            roll = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            if (_inventory == null) _inventory = GetComponent<PlayerInventory>();
            if (_inventory != null && _inventory.GunDrawn) attack = false;      // the pistol owns the attack button while it is drawn
            if (_inventory != null && !_inventory.HasWeapon) attack = false;    // nothing to swing until a sword is found and equipped

            // A quick tap of Left Shift rolls; holding it keeps the Starter Assets sprint.
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftShiftKey.wasPressedThisFrame) _shiftDownTime = Time.unscaledTime;
                if (kb.leftShiftKey.wasReleasedThisFrame && _shiftDownTime >= 0f)
                {
                    if (Time.unscaledTime - _shiftDownTime <= shiftTapTime) roll = true;
                    _shiftDownTime = -1f;
                }
            }
            if (!dodgeEnabled) roll = false;
        }

        /// <summary>Starts a buffered action as soon as the current state allows it.</summary>
        void TryConsumeBuffer()
        {
            if (_buffered == Buffered.None) return;
            if (ExternalLock) return;

            bool canAct = _state == State.Idle ||
                          (_state == State.Attacking && StateProgress >= combo[_comboIndex].activeEnd) ||
                          (_state == State.Rolling && StateProgress >= 0.8f);
            if (!canAct) return;

            if (_buffered == Buffered.Roll)
            {
                if (_state == State.Rolling) return; // no roll-chaining before the roll ends
                if (!TrySpendStamina(rollStamina * 0.5f, rollStamina)) { _buffered = Buffered.None; return; }
                _buffered = Buffered.None;
                StartRoll();
            }
            else
            {
                int next = _state == State.Attacking && _comboIndex < combo.Length - 1 ? _comboIndex + 1 : 0;
                if (!TrySpendStamina(1f, combo[next].stamina)) { _buffered = Buffered.None; return; }
                _buffered = Buffered.None;
                StartAttack(next);
            }
        }

        // ---------------------------------------------------------------------
        // Stamina
        // ---------------------------------------------------------------------

        /// <summary>Needs at least <paramref name="minimum"/> stamina; spends <paramref name="cost"/> (can hit 0).</summary>
        bool TrySpendStamina(float minimum, float cost)
        {
            if (Stamina < minimum) { StaminaFailed?.Invoke(); return false; }
            Stamina = Mathf.Max(0f, Stamina - cost);
            _lastStaminaUse = Time.time;
            return true;
        }

        void UpdateStamina()
        {
            bool moving = _input != null && _input.move.sqrMagnitude > 0.01f;
            bool sprinting = _input != null && _input.sprint && moving && _state == State.Idle;

            if (sprinting)
            {
                Stamina = Mathf.Max(0f, Stamina - Mathf.Min(sprintDrain, 9f) * Time.deltaTime);
                _lastStaminaUse = Time.time;
                if (Stamina <= 0f) { _exhausted = true; StaminaFailed?.Invoke(); }
            }
            if (_exhausted && _input != null) _input.sprint = false;     // must re-press Shift once recovered
            if (_exhausted && Stamina >= maxStamina * 0.3f) _exhausted = false;

            // Recovers while walking or fighting too - no need to stand still. Faster when not moving.
            if (!sprinting && _state != State.Rolling && Time.time - _lastStaminaUse >= Mathf.Min(staminaRegenDelay, 0.25f))
                Stamina = Mathf.Min(maxStamina, Stamina + staminaRegen * (moving ? 0.8f : 1.2f) * Time.deltaTime);
        }

        // ---------------------------------------------------------------------
        // Attack
        // ---------------------------------------------------------------------

        void StartAttack(int index)
        {
            SceneAudioDirector.PlaySlash();
            _state = State.Attacking;
            _stateTimer = 0f;
            _comboIndex = index;
            _hitThisSwing.Clear();
            FaceAttackDirection();
            _controller.ControlLocked = true;
            _controller.ForcedHorizontalVelocity = Vector3.zero;
        }

        /// <summary>How far this swing is tilted up (+) or down (-), in degrees. SwordRig bends the whole swing by it, so the blade really goes there.</summary>
        public float SwingPitch { get; private set; }
        Collider _swingAt;

        static readonly Vector3 Shoulder = new Vector3(0f, 1.3f, 0f);

        /// <summary>What the swing is meant for: the locked target, or else the nearest live creature in front that the blade could reach.</summary>
        Collider SwingTarget(Vector3 facing)
        {
            Vector3 from = transform.position + Shoulder; Collider best = null; float score = float.MaxValue;
            var locked = _lockOn != null && _lockOn.Current != null ? _lockOn.Current.GetComponentInParent<Health>() : null;
            int count = Physics.OverlapSphereNonAlloc(from, 4.2f, _overlaps, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var h = _overlaps[i].GetComponentInParent<Health>(); if (h == null || h == _health || h.IsDead) continue;
                Vector3 to = Nearest(_overlaps[i], from) - from, flat = new Vector3(to.x, 0f, to.z);
                float turn = flat.sqrMagnitude > 0.04f ? Vector3.Angle(facing, flat) : 0f;
                if (h != locked && turn > 70f) continue;
                float s = to.magnitude + turn * 0.02f - (h == locked ? 10f : 0f);
                if (s < score) { score = s; best = _overlaps[i]; }
            }
            return best;
        }

        static Vector3 Nearest(Collider c, Vector3 p) => c is MeshCollider m && !m.convex ? c.bounds.ClosestPoint(p) : c.ClosestPoint(p);

        /// <summary>Tilts the swing to the part of the target nearest the shoulder; with nothing in reach it follows the look: look up, strike up.</summary>
        void AimSwing()
        {
            float want;
            if (_swingAt != null && _swingAt.enabled)
            {
                Vector3 from = transform.position + Shoulder, to = Nearest(_swingAt, from + transform.forward * 0.4f) - from;
                float flat = Mathf.Max(0.5f, new Vector2(to.x, to.z).magnitude);
                want = Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg;
                // the player's own look has a say: he can pick the head or the legs of something tall
                want = Mathf.Lerp(want, LookPitch(), 0.3f);
            }
            else want = LookPitch();
            SwingPitch = Mathf.MoveTowards(SwingPitch, Mathf.Clamp(want, -48f, 58f), 420f * Time.deltaTime);
        }

        /// <summary>The camera hangs above the shoulder and always looks a little down: that is level for the sword.</summary>
        float LookPitch()
        {
            if (_cam == null) return 0f;
            float p = -Mathf.DeltaAngle(0f, _cam.eulerAngles.x) + 8f;
            return Mathf.Abs(p) < 6f ? 0f : p * 1.25f;
        }

        void FaceAttackDirection()
        {
            Vector3 dir = Vector3.zero;
            if (_lockOn != null && _lockOn.Current != null)
                dir = _lockOn.Current.transform.position - transform.position;
            else if (_input != null && _input.move.sqrMagnitude > 0.01f && _cam != null)
                dir = Quaternion.Euler(0f, _cam.eulerAngles.y, 0f) * new Vector3(_input.move.x, 0f, _input.move.y);
            dir.y = 0f;
            _swingAt = SwingTarget(dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward);
            if (_swingAt != null)
            {
                Vector3 to = Nearest(_swingAt, transform.position + Shoulder) - transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.09f) dir = to;                 // step into the creature itself, not past it
            }
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
            SwingPitch = 0f;
        }

        /// <summary>Sweeps the blade from last frame's position to this frame's, hitting each target once per swing.</summary>
        void SweepBlade()
        {
            if (_rig == null || !_rig.HasBlade)
            {
                // fallback: a sphere in front of the player
                SweepCapsule(transform.position + Vector3.up + transform.forward * 0.8f,
                             transform.position + Vector3.up + transform.forward * 1.6f, 0.6f);
                return;
            }
            const int samples = 4;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector3 a = Vector3.Lerp(_rig.PreviousBladeBase, _rig.BladeBase, t);
                Vector3 b = Vector3.Lerp(_rig.PreviousBladeTip, _rig.BladeTip, t);
                SweepCapsule(a, b, bladeRadius);
            }
        }

        void SweepCapsule(Vector3 a, Vector3 b, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(a, b, radius, _overlaps, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var col = _overlaps[i];
                var h = col.GetComponentInParent<Health>();
                if (h == null || h == _health || _hitThisSwing.Contains(h)) continue;
                _hitThisSwing.Add(h);

                int damage = Mathf.RoundToInt(combo[_comboIndex].damage * SwordEdge) + DamageBonus + ArtBonus;
                bool crit = UnityEngine.Random.value < CritChance;
                if (crit) damage = Mathf.RoundToInt(damage * 1.5f);
                if (h.TakeDamage(damage, gameObject))
                {
                    AddEssence(essencePerHit * EssenceGainMultiplier);
                    Vector3 point = col.ClosestPoint((a + b) * 0.5f);
                    HitLanded?.Invoke(point, crit);
                    SceneAudioDirector.PlayImpact(point);
                    if (hitStop > 0f) StartCoroutine(HitStop());
                }
            }
        }

        IEnumerator HitStop()
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(hitStop);
            if (!GameplayManager.IsPaused) Time.timeScale = 1f;
        }

        // ---------------------------------------------------------------------
        // Roll
        // ---------------------------------------------------------------------

        void StartRoll()
        {
            Vector3 dir = Vector3.zero;
            if (_input != null && _input.move.sqrMagnitude > 0.01f && _cam != null)
            {
                dir = Quaternion.Euler(0f, _cam.eulerAngles.y, 0f) * new Vector3(_input.move.x, 0f, _input.move.y);
                dir.y = 0f;
                dir.Normalize();
            }
            // The only dodge clip is a forward dodge, so with no direction held the dodge goes the way the body faces
            // (the old procedural back-hop looked wrong and is gone).
            IsBackstep = false;
            if (dir == Vector3.zero) dir = transform.forward;
            else if (_lockOn == null || _lockOn.Current == null) transform.rotation = Quaternion.LookRotation(dir);

            RollDirection = dir;
            _state = State.Rolling;
            _stateTimer = 0f;
            _controller.ControlLocked = true;
            _controller.ForcedHorizontalVelocity = dir * (IsBackstep ? backstepSpeed : rollStartSpeed);
            float iEnd = IsBackstep ? 0.18f : (BossRollIFrameEnd ?? rollIFrames.y);
            _health.SetInvulnerable(iEnd);

            if (UsesRollAnimation && !IsBackstep)
            {
                // play the clip so it lasts exactly rollDuration
                _anim.SetFloat(RollSpeedHash, _rollClipLength / Mathf.Max(0.05f, rollDuration));
                _anim.SetTrigger(RollHash);
            }
        }

        // ---------------------------------------------------------------------
        // State machine
        // ---------------------------------------------------------------------

        void Tick()
        {
            if (_state == State.Idle) return;

            if (_state == State.Attacking)
            {
                var swing = combo[_comboIndex];
                AimSwing();
                _stateTimer += Time.deltaTime * AttackSpeedMultiplier;
                float p = StateProgress;

                // a short, smooth lunge step just before the blade comes round (a bell curve, not an on/off jump,
                // so the body does not jerk; the controller makes the legs step while it lasts)
                float u = Mathf.InverseLerp(swing.activeStart - 0.22f, swing.activeStart + 0.10f, p);
                float lunge = u > 0f && u < 1f ? swing.lunge * 1.1f * Mathf.Sin(u * Mathf.PI) : 0f;
                _controller.ForcedHorizontalVelocity = transform.forward * lunge;

                if (IsActiveFrames || (Dormant.Story.StoryDirector.Active && p >= swing.activeStart &&
                    p - Time.deltaTime * AttackSpeedMultiplier / CurrentDuration < swing.activeStart))
                {
                    SweepBlade();
                    if (Dormant.Story.StoryDirector.Active)
                    {
                        Vector3 origin = transform.position + Vector3.up;
                        Vector3 way = Quaternion.AngleAxis(-SwingPitch, transform.right) * transform.forward;
                        SweepCapsule(origin + way * .45f, origin + way * 1.35f, .52f);
                    }
                }
                if (p >= 1f) EndState();
            }
            else if (_state == State.Rolling)
            {
                _stateTimer += Time.deltaTime;
                float p = StateProgress;
                float speed = IsBackstep
                    ? Mathf.Lerp(backstepSpeed, 0.5f, p)
                    : Mathf.Lerp(rollStartSpeed, rollEndSpeed, 1f - (1f - p) * (1f - p)); // fast start, eases out
                _controller.ForcedHorizontalVelocity = RollDirection * speed;
                if (p >= 1f) EndState();
            }
        }

        void EndState()
        {
            _state = State.Idle;
            _stateTimer = 0f;
            _controller.ControlLocked = false;
            _controller.ForcedHorizontalVelocity = Vector3.zero;
        }
    }
}
