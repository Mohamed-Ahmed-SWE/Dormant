using System;
using Dormant.Combat;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Sound, for a hunter that is blind (Act 7). Anything can Emit a noise: a position, a radius it carries, a loudness.
    /// The player's own noises come from <see cref="PlayerNoise"/> (running, rolling, swinging, getting hit); thrown stones
    /// and the bell are louder still. Each noise draws a faint ring on the ground so the player learns what is loud.
    /// </summary>
    public static class NoiseSystem
    {
        public struct Noise { public Vector3 pos; public float radius; public float time; public bool fromPlayer; }

        public static event Action<Noise> Heard;
        public static Noise Last;
        public static bool ShowRings = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Heard = null; Last = default; }

        public static void Emit(Vector3 pos, float radius, bool fromPlayer)
        {
            var n = new Noise { pos = pos, radius = radius, time = Time.time, fromPlayer = fromPlayer };
            Last = n;
            Heard?.Invoke(n);
            if (ShowRings && radius >= 4f) NoiseRing.Spawn(pos, radius);
        }
    }

    /// <summary>The ring a noise leaves on the ground: grows to a fraction of its reach and fades.</summary>
    public sealed class NoiseRing : MonoBehaviour
    {
        LineRenderer _lr; float _t, _r;
        static Material _mat;

        public static void Spawn(Vector3 at, float radius)
        {
            var go = new GameObject("NoiseRing");
            go.transform.position = at + Vector3.up * 0.08f;
            var r = go.AddComponent<NoiseRing>();
            r._r = Mathf.Clamp(radius * 0.35f, 1.2f, 9f);
            r._lr = go.AddComponent<LineRenderer>();
            r._lr.loop = true; r._lr.positionCount = 36; r._lr.useWorldSpace = false; r._lr.widthMultiplier = 0.05f;
            if (_mat == null) _mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            r._lr.sharedMaterial = _mat;
        }

        void Update()
        {
            _t += Time.deltaTime / 0.9f;
            if (_t >= 1f) { Destroy(gameObject); return; }
            float rad = Mathf.Lerp(0.3f, _r, 1f - (1f - _t) * (1f - _t));
            for (int i = 0; i < 36; i++) { float a = i / 36f * Mathf.PI * 2f; _lr.SetPosition(i, new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad)); }
            var c = new Color(0.85f, 0.82f, 1f, 0.55f * (1f - _t));
            _lr.startColor = c; _lr.endColor = c;
        }
    }

    /// <summary>
    /// Makes the player audible: sprinting carries far, walking a little, moving slowly not at all. Swinging, rolling and
    /// being hit are loud. Added to the player for Act 7.
    /// </summary>
    public sealed class PlayerNoise : MonoBehaviour
    {
        Vector3 _last; float _next; Dormant.Player.PlayerCombat _combat; Health _hp;
        Dormant.Player.PlayerCombat.State _lastState;
        public float Speed { get; private set; }

        void OnEnable()
        {
            _last = transform.position;
            _combat = GetComponent<Dormant.Player.PlayerCombat>();
            _hp = GetComponent<Health>();
            if (_hp != null) _hp.Damaged += OnHurt;
        }

        void OnDisable() { if (_hp != null) _hp.Damaged -= OnHurt; }

        void OnHurt(int amount, GameObject src) => NoiseSystem.Emit(transform.position, 16f, true);

        void Update()
        {
            Vector3 d = transform.position - _last; d.y = 0f; _last = transform.position;
            float v = Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f;
            Speed = Mathf.Lerp(Speed, v, Time.deltaTime * 8f);
            if (_combat != null && _combat.enabled)
            {
                var st = _combat.CurrentState;
                if (st != _lastState && st != Dormant.Player.PlayerCombat.State.Idle)
                    NoiseSystem.Emit(transform.position, st == Dormant.Player.PlayerCombat.State.Rolling ? 11f : 13f, true);
                _lastState = st;
            }
            if (Time.time < _next) return;
            // walking pace (the controller's move speed) is quiet - it carries a few metres; running carries far
            var tpc = StoryDirector.Instance != null ? StoryDirector.Instance.Tpc : null;
            float walk = tpc != null ? tpc.MoveSpeed : 2f;
            if (Speed > walk + 0.8f) { NoiseSystem.Emit(transform.position, 17f, true); _next = Time.time + 0.45f; }
            else if (Speed > 0.6f) { NoiseSystem.Emit(transform.position, 2.5f, true); _next = Time.time + 0.8f; }
        }
    }
}
