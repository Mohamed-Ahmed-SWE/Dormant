using Dormant.Combat;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>Drives a real rigged creature model (Animator with Idle/Walk/Run/Attack/Hit/Death states) from EnemyBrain's state.</summary>
    [DisallowMultipleComponent]
    public sealed class ModelCreatureAnimator : MonoBehaviour
    {
        BeastMoves _moves; int _stamp = -1;
        EnemyBrain _brain; Health _health; Animator _anim;
        QuadrupedFeet _feet; Vector3 _last; string _cur = ""; float _speed;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
            _anim = GetComponentInChildren<Animator>();
            _last = transform.position;
            if (_anim != null) { _anim.applyRootMotion = false; _anim.fireEvents = false; }   // the clips carry footstep events nobody listens to
            _feet = QuadrupedFeet.Attach(gameObject);                                                // null for creatures on two legs
        }

        void LateUpdate()
        {
            if (_brain == null || _anim == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var d = transform.position - _last; d.y = 0f; _last = transform.position;
            _speed = Mathf.Lerp(_speed, d.magnitude / dt, 1f - Mathf.Exp(-10f * dt));

            string want;
            var st = _brain.State;
            if (_moves == null) _moves = GetComponent<BeastMoves>();
            if (_health != null && _health.IsDead) want = "Death";
            else if (st == EnemyState.Staggered) want = "Hit";
            else if (_moves != null && _moves.Busy)
            {   // a move of its own says exactly what to show
                _anim.speed = Mathf.Max(0.2f, _brain.SlowFactor) * _moves.ClipSpeed;
                if (_stamp == _moves.ClipStamp) return;
                _stamp = _moves.ClipStamp; string clip = _moves.Clip;
                if (_feet != null) { _feet.legs = true; _feet.planted = clip == "Howl" || clip == "Idle"; }
                CreatureVoice.Say(gameObject, _brain, clip == "Idle" || clip == "Walk" || clip == "Run" || clip == "Howl" ? clip : "Attack");
                _cur = "*"; _anim.CrossFadeInFixedTime(clip, 0.1f, 0, _moves.ClipFrom); return;
            }
            else if (st == EnemyState.WindUp || st == EnemyState.Attack) want = "Attack";
            else if (_speed > 3.2f) want = "Run";
            else if (_speed > 0.25f) want = "Walk";
            else want = "Idle";

            _anim.speed = Mathf.Max(0.2f, _brain.SlowFactor);
            if (want == _cur) return;
            _cur = want;
            if (_feet != null) { _feet.legs = want != "Death"; _feet.planted = want == "Idle"; }
            CreatureVoice.Say(gameObject, _brain, want);
            _anim.CrossFadeInFixedTime(want, want == "Death" ? 0.05f : 0.12f);
        }
    }
}
