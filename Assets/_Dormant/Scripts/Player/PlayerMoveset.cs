using Dormant;
using Dormant.UI;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using StarterAssets;

namespace Dormant.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public class PlayerMoveset : MonoBehaviour
    {
        enum Move { None, Dance, Special, Dodge, Reload, Hurt, Death }

        [SerializeField] float kickCooldown = 2f;
        static MovesetClips _clips;
        static float _nextKickTime;

        PlayerCombat _combat;
        PlayerInventory _inventory;
        ThirdPersonController _controller;
        StarterAssetsInputs _inputs;
        Animator _animator;
        PlayerGun _gun;
        SwordRig _rig;
        PlayableGraph _graph;
        AnimationClipPlayable _clipPlayable;
        Playable _mixer;   // a normal mixer, or a layer mixer (upper body only) for the reload
        static AvatarMask _upperBody;
        AnimatorControllerPlayable _controllerPlayable;
        AnimatorControllerParameter[] _animParams;
        bool _blended;
        float _startedAt;
        const float FadeIn = 0.10f;
        const float FadeOut = 0.28f;
        Move _move;
        float _moveEndsAt;
        bool _ownsControlLock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (_, __) => AttachAll();
            AttachAll();
        }

        static void AttachAll()
        {
            foreach (var combat in FindObjectsByType<PlayerCombat>(FindObjectsInactive.Include))
                if (combat.GetComponent<PlayerMoveset>() == null) combat.gameObject.AddComponent<PlayerMoveset>();
        }

        void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _inventory = GetComponent<PlayerInventory>();
            _rig = GetComponent<SwordRig>();
            _controller = GetComponent<ThirdPersonController>();
            _inputs = GetComponent<StarterAssetsInputs>();
            _animator = GetComponent<Animator>();
            if (_clips == null) _clips = Resources.Load<MovesetClips>("MovesetClips");
            if (_animator == null) Debug.LogWarning("[Dormant] PlayerMoveset requires an Animator.");
            if (_clips == null) Debug.LogError("[Dormant] Missing Resources/MovesetClips.asset; use Dormant > Build Moveset Asset.");
        }

        Dormant.Combat.Health _health;

        void Start()
        {
            _health = GetComponent<Dormant.Combat.Health>();
            if (_health != null) _health.Damaged += OnDamaged;
        }

        /// <summary>A short flinch on the upper body; the legs keep doing whatever they were doing.</summary>
        void OnDamaged(int amount, GameObject source)
        {
            if (_animator == null || _clips == null || _clips.hitReaction == null) return;
            if (_move == Move.Dodge || _health.Current <= 0) return;
            Play(_clips.hitReaction, Move.Hurt, 0.6f, false);
        }

        void OnDestroy()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
            BindGun(null);
            StopMove();
        }

        void Update()
        {
            if (_animator == null || _clips == null) return;
            if (_gun == null) BindGun(FindAnyObjectByType<PlayerGun>());
            UpdateBlend();

            if (GameplayManager.IsPaused || (GameplayManager.Instance != null && GameplayManager.Instance.OverlayOpen))
            {
                if (_move != Move.None) StopMove();
                return;
            }

            var hp = GetComponent<Dormant.Combat.Health>();
            if (hp != null && hp.IsDead)
            {
                // fall once and stay down until the respawn gives the health back
                if (_move != Move.Death && _clips.death != null) Play(_clips.death, Move.Death, 0f, false);
                return;
            }
            if (_move == Move.Death) StopMove();

            if (_combat.CurrentState == PlayerCombat.State.Rolling)
            {
                if (_move != Move.Dodge) Play(_clips.dodgeForward, Move.Dodge, _combat.RollDuration, false);
                return;
            }
            if (_move == Move.Dodge) StopMove();

            if (_move == Move.Dance)
            {
                if (HasMovementOrJumpInput() || WasPressed(Key.G) || _combat.IsBusy) StopMove();
                else { LoopDance(); return; }
            }
            else if (_move != Move.None)
            {
                if (_combat.IsBusy) StopMove();
                else if (Time.time < _moveEndsAt) return;
                else StopMove();
            }

            if (_combat.IsBusy || (_inventory != null && _inventory.GunDrawn)) return;

            // bare hands: left click throws a punch
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && _inventory != null && !_inventory.HasWeapon && Time.time >= _nextPunchTime)
            {
                Punch();
                return;
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.gKey.wasPressedThisFrame) Play(_clips.dance, Move.Dance, 0f, true);
            else if (kb.hKey.wasPressedThisFrame) Play(_clips.headbutt, Move.Special, 0f, true);
            else if (kb.kKey.wasPressedThisFrame && Time.time >= _nextKickTime)
            {
                _nextKickTime = Time.time + kickCooldown;
                Play(_clips.hurricaneKick, Move.Special, 0f, true);
            }
        }

        float _nextPunchTime;

        /// <summary>The stab clip played as a jab, then a short sphere in front of the fists hurts the first thing it touches.</summary>
        void Punch()
        {
            _nextPunchTime = Time.time + 0.55f;
            Play(_clips.doubleDaggerStab != null ? _clips.doubleDaggerStab : _clips.headbutt, Move.Special, 0.5f, false);
            StartCoroutine(PunchHit());
        }

        System.Collections.IEnumerator PunchHit()
        {
            yield return new WaitForSeconds(0.2f);
            Vector3 origin = transform.position + Vector3.up * 1.1f + transform.forward * 0.9f;
            foreach (var c in Physics.OverlapSphere(origin, 0.85f, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = c.GetComponentInParent<Dormant.Combat.Health>();
                if (h == null || h.IsDead || h.gameObject == gameObject) continue;
                var match = Dormant.Duel.DuelMatch.Instance;
                if (match != null) match.HitFromPlayer(h, 12f, gameObject, false);
                else h.TakeDamage(1, gameObject);
                yield break;
            }
        }

        void OnEnable() => BindGun(FindAnyObjectByType<PlayerGun>());

        void BindGun(PlayerGun gun)
        {
            if (_gun == gun) return;
            if (_gun != null) _gun.ReloadStarted -= PlayReload;
            _gun = gun;
            if (_gun != null) _gun.ReloadStarted += PlayReload;
        }

        void PlayReload(float seconds)
        {
            if (_move != Move.None || _animator == null || _clips == null) return;
            Play(_clips.reloading, Move.Reload, seconds, false);   // arms only: the legs keep walking
        }

        void Play(AnimationClip clip, Move move, float duration, bool lockMovement)
        {
            if (clip == null)
            {
                Debug.LogWarning($"[Dormant] Missing clip for {move}.");
                return;
            }
            StopMove();
            CreateGraph(clip, move == Move.Reload || move == Move.Hurt);
            _move = move;
            if (_rig != null) _rig.PinHips = move == Move.Dodge || move == Move.Special;
            if (_controller != null) _controller.LegsFollowForcedMotion = move != Move.Dodge;
            if (lockMovement && _controller != null)
            {
                _controller.ControlLocked = true;
                _ownsControlLock = true;
            }
            if (move == Move.Dodge)
            {
                if (_combat != null) _combat.RollClipPlaying = true;
                float speed = clip.length / Mathf.Max(0.1f, duration);
                _clipPlayable.SetSpeed(speed);
                _moveEndsAt = Time.time + duration;
            }
            else
            {
                float playDuration = duration > 0f ? duration : clip.length;
                if (move == Move.Death)
                {
                    _moveEndsAt = float.PositiveInfinity;   // the clip does not loop, so it holds the last pose
                }
                else if (move == Move.Dance)
                {
                    _clipPlayable.SetDuration(double.PositiveInfinity);
                    _clipPlayable.SetDone(false);
                    _moveEndsAt = float.PositiveInfinity;
                }
                else
                {
                    _clipPlayable.SetSpeed(clip.length / Mathf.Max(0.1f, playDuration));
                    _moveEndsAt = Time.time + playDuration;
                }
            }

        }

        /// <summary>
        /// Plays a clip on top of the normal Animator pose and fades it in and out, so a dodge or a special move
        /// eases out of / back into idle and walking instead of snapping the body from one pose to the other.
        /// </summary>
        static AvatarMask UpperBodyMask()
        {
            if (_upperBody != null) return _upperBody;
            _upperBody = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool lower = part == AvatarMaskBodyPart.Root || part == AvatarMaskBodyPart.LeftLeg || part == AvatarMaskBodyPart.RightLeg
                          || part == AvatarMaskBodyPart.LeftFootIK || part == AvatarMaskBodyPart.RightFootIK;
                _upperBody.SetHumanoidBodyPartActive(part, !lower);
            }
            return _upperBody;
        }

        void CreateGraph(AnimationClip clip, bool upperBodyOnly = false)
        {
            var controller = _animator.runtimeAnimatorController;
            _graph = PlayableGraph.Create("DormantMove");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(_graph, "Move", _animator);
            _clipPlayable = AnimationClipPlayable.Create(_graph, clip);
            _blended = controller != null;
            if (_blended)
            {
                if (upperBodyOnly && _animator.isHuman)
                {
                    var layers = AnimationLayerMixerPlayable.Create(_graph, 2);
                    layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
                    _mixer = layers;
                }
                else _mixer = AnimationMixerPlayable.Create(_graph, 2);
                _controllerPlayable = AnimatorControllerPlayable.Create(_graph, controller);
                _graph.Connect(_controllerPlayable, 0, _mixer, 0);
                _graph.Connect(_clipPlayable, 0, _mixer, 1);
                _mixer.SetInputWeight(0, 1f);
                _mixer.SetInputWeight(1, 0f);
                _animParams = _animator.parameters;
                output.SetSourcePlayable(_mixer);
            }
            else output.SetSourcePlayable(_clipPlayable);
            _startedAt = Time.time;
            _graph.Play();
        }

        void UpdateBlend()
        {
            if (!_blended || !_graph.IsValid()) return;

            // keep the underlying locomotion pose alive: copy the controller's parameters (speed, grounded...) every frame
            foreach (var prm in _animParams)
            {
                switch (prm.type)
                {
                    case AnimatorControllerParameterType.Float: _controllerPlayable.SetFloat(prm.nameHash, _animator.GetFloat(prm.nameHash)); break;
                    case AnimatorControllerParameterType.Int: _controllerPlayable.SetInteger(prm.nameHash, _animator.GetInteger(prm.nameHash)); break;
                    case AnimatorControllerParameterType.Bool: _controllerPlayable.SetBool(prm.nameHash, _animator.GetBool(prm.nameHash)); break;
                }
            }

            float w = Mathf.Clamp01((Time.time - _startedAt) / FadeIn);
            float remaining = _moveEndsAt - Time.time;
            if (remaining < FadeOut) w = Mathf.Min(w, Mathf.Clamp01(remaining / FadeOut));
            w = w * w * (3f - 2f * w);
            _mixer.SetInputWeight(0, _move == Move.Reload || _move == Move.Hurt ? 1f : 1f - w);   // layer mixer: base stays full, arms go on top
            _mixer.SetInputWeight(1, w);
        }

        void LoopDance()
        {
            if (!_graph.IsValid() || _clips.dance == null || _clips.dance.length <= 0f) return;
            if (_clipPlayable.GetTime() < _clips.dance.length) return;
            _clipPlayable.SetTime(_clipPlayable.GetTime() % _clips.dance.length);
            _clipPlayable.SetDone(false);
        }

        void StopMove()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_rig != null) _rig.PinHips = false;
            if (_controller != null) _controller.LegsFollowForcedMotion = true;
            if (_combat != null) _combat.RollClipPlaying = false;
            if (_ownsControlLock && _controller != null && (_combat == null || !_combat.IsBusy))
            {
                _controller.ControlLocked = false;
                _controller.ForcedHorizontalVelocity = Vector3.zero;
            }
            _ownsControlLock = false;
            _move = Move.None;
        }

        bool HasMovementOrJumpInput()
        {
            if (_inputs != null && (_inputs.move.sqrMagnitude > 0.01f || _inputs.jump)) return true;
            return WasPressed(Key.W) || WasPressed(Key.A) || WasPressed(Key.S) || WasPressed(Key.D) || WasPressed(Key.Space);
        }

        static bool WasPressed(Key key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[key].wasPressedThisFrame;
        }
    }
}
