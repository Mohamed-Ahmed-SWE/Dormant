using System.Collections.Generic;
using Dormant.Combat;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Procedural animation for the primitive creatures: breathing idle, walk / gallop, wind-up and strike,
    /// stagger and a collapse on death. It only reads EnemyBrain.State and the creature's speed, and moves the named pivots.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreatureAnimator : MonoBehaviour
    {
        EnemyBrain _brain;
        Health _health;
        readonly Dictionary<string, Transform> _t = new Dictionary<string, Transform>();
        readonly Dictionary<Transform, Quaternion> _base = new Dictionary<Transform, Quaternion>();
        Vector3 _last;
        float _time, _walk, _raise, _strike, _hurt, _dead, _phase;

        void Awake()
        {
            _brain = GetComponent<EnemyBrain>();
            _health = GetComponent<Health>();
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr == transform) continue;
                _t[tr.name] = tr;
                _base[tr] = tr.localRotation;
            }
            _last = transform.position;
            _phase = Random.value * 20f;
        }

        void LateUpdate()
        {
            if (_brain == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _time += dt;
            float t = _time + _phase;

            var d = transform.position - _last;
            d.y = 0f;
            _last = transform.position;
            var type = _brain.Type;
            float refSpeed = type == EnemyType.BellHound ? 5.5f : 2.4f;
            _walk = Mathf.Lerp(_walk, Mathf.Clamp01(d.magnitude / dt / refSpeed), 1f - Mathf.Exp(-8f * dt));

            var st = _brain.State;
            bool dead = _health != null && _health.IsDead;
            _raise = Mathf.MoveTowards(_raise, (st == EnemyState.WindUp || st == EnemyState.Attack) ? 1f : 0f, dt * 4f);
            _strike = Mathf.MoveTowards(_strike, st == EnemyState.Attack ? 1f : 0f, dt * (st == EnemyState.Attack ? 14f : 3f));
            _hurt = Mathf.MoveTowards(_hurt, st == EnemyState.Staggered ? 1f : 0f, dt * 10f);
            _dead = Mathf.MoveTowards(_dead, dead ? 1f : 0f, dt / 0.7f);
            float alive = 1f - _dead;

            Vector3 bodyPos = Vector3.zero, bodyRot = Vector3.zero;
            switch (type)
            {
                case EnemyType.BellHound: Hound(t, alive, ref bodyPos, ref bodyRot); break;
                case EnemyType.CarapaceScavenger: Scavenger(t, alive, ref bodyPos, ref bodyRot); break;
                default: Acolyte(t, alive, ref bodyPos, ref bodyRot); break;
            }

            // collapse
            float e = _dead * _dead * (3f - 2f * _dead);
            switch (type)
            {
                case EnemyType.BellHound: bodyRot += new Vector3(0f, 0f, 85f * e); bodyPos += new Vector3(0f, 0.25f * e, 0f); break;
                case EnemyType.CarapaceScavenger: bodyRot += new Vector3(0f, 0f, 175f * e); bodyPos += new Vector3(0f, 0.75f * e, 0f); break;
                default: bodyRot += new Vector3(-88f * e, 0f, 0f); bodyPos += new Vector3(0f, 0.2f * e, -0.1f * e); break;
            }
            if (_t.TryGetValue("Body", out var body))
            {
                body.localPosition = bodyPos;
                body.localRotation = _base[body] * Quaternion.Euler(bodyRot);
            }
        }

        void Rot(string name, float x, float y = 0f, float z = 0f)
        {
            if (_t.TryGetValue(name, out var tr)) tr.localRotation = _base[tr] * Quaternion.Euler(x, y, z);
        }

        // ---- Drowned Acolyte -------------------------------------------------------------
        void Acolyte(float t, float alive, ref Vector3 pos, ref Vector3 rot)
        {
            float gait = Mathf.Sin(t * 4.6f) * _walk;
            pos = new Vector3(0f, Mathf.Sin(t * 1.7f) * 0.015f + Mathf.Abs(gait) * 0.05f, _strike * 0.35f);
            rot = new Vector3(_strike * 14f - _hurt * 16f + _walk * 5f, Mathf.Sin(t * 0.5f) * 3f, gait * 3.5f);

            Rot("Head", (Mathf.Sin(t * 0.9f) * 3f + _hurt * -14f) * alive, Mathf.Sin(t * 0.6f) * 9f * alive, Mathf.Sin(t * 0.7f) * 5f * alive);
            float swing = gait * 16f;
            float idle = Mathf.Sin(t * 1.3f) * 4f;
            Rot("ArmL", (idle - swing) * alive - _hurt * 20f);
            Rot("ArmR", (idle + swing) * alive - _raise * 105f + _strike * 125f - _hurt * 20f);
        }

        // ---- Bell Hound -------------------------------------------------------------------
        void Hound(float t, float alive, ref Vector3 pos, ref Vector3 rot)
        {
            float gallop = Mathf.Sin(t * 11f) * _walk;
            pos = new Vector3(0f, Mathf.Abs(gallop) * 0.1f + Mathf.Sin(t * 2.2f) * 0.012f, _strike * 0.7f);
            rot = new Vector3(_strike * 10f - _hurt * 12f - _raise * 8f, 0f, Mathf.Sin(t * 5.5f) * 2f * _walk);

            Rot("LegFL", gallop * 42f);
            Rot("LegBR", gallop * 42f);
            Rot("LegFR", -gallop * 42f);
            Rot("LegBL", -gallop * 42f);
            Rot("Head", 8f * Mathf.Sin(t * 1.1f) * (1f - _walk) + _raise * -22f + _strike * 40f + _hurt * -18f, Mathf.Sin(t * 0.7f) * 14f * (1f - _walk) * alive);
            Rot("Tail", 0f, Mathf.Sin(t * (4f + 6f * _walk)) * 28f * alive, 0f);
        }

        // ---- Carapace Scavenger ------------------------------------------------------------
        void Scavenger(float t, float alive, ref Vector3 pos, ref Vector3 rot)
        {
            float skitter = Mathf.Sin(t * 8f) * _walk;
            pos = new Vector3(0f, Mathf.Sin(t * 1.4f) * 0.02f, _strike * 0.45f);
            rot = new Vector3(_strike * 6f - _hurt * 10f, Mathf.Sin(t * 0.4f) * 3f, Mathf.Sin(t * 4f) * 2f * _walk);

            string[] legs = { "LegL0", "LegL1", "LegL2", "LegR0", "LegR1", "LegR2" };
            for (int i = 0; i < legs.Length; i++)
            {
                float ph = (i % 2 == 0 ? 1f : -1f) * skitter;
                float twitch = Mathf.Sin(t * 2.3f + i * 1.7f) * 3f;
                Rot(legs[i], 0f, ph * 22f, twitch * alive);
            }
            float snap = Mathf.Sin(t * 2f) * 7f;
            Rot("ClawL", -_raise * 55f + _strike * 70f, snap * alive);
            Rot("ClawR", -_raise * 55f + _strike * 70f, -snap * alive);
            Rot("StalkL", Mathf.Sin(t * 1.9f) * 14f * alive, 0f, Mathf.Sin(t * 1.2f) * 9f * alive);
            Rot("StalkR", Mathf.Sin(t * 2.1f + 1f) * 14f * alive, 0f, Mathf.Sin(t * 1.4f) * 9f * alive);
            Rot("Head", _strike * 12f);
        }
    }
}
