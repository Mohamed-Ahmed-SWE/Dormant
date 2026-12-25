using System.Collections.Generic;
using Dormant.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.Enemies
{
    /// <summary>Nobody stands on anybody: a body that lands on another creature (or on the player) slides off to the side.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class BodyRoom : MonoBehaviour
    {
        CharacterController _cc; Health _own; Vector3 _push; float _until;

        public static void On(GameObject g)
        {
            if (g != null && g.GetComponent<CharacterController>() != null && g.GetComponent<BodyRoom>() == null) g.AddComponent<BodyRoom>();
        }

        void Awake() { _cc = GetComponent<CharacterController>(); _own = GetComponent<Health>(); }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y < 0.35f || hit.moveDirection.y > -0.3f) return;
            var other = hit.collider.GetComponentInParent<Health>();
            if (other == null || other == _own || other.IsDead) return;
            Vector3 away = transform.position - other.transform.position; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -other.transform.forward;
            _push = away.normalized; _until = Time.time + 0.2f;
        }

        void LateUpdate()
        {
            if (Time.time < _until && _cc.enabled) _cc.Move((_push * 5.5f + Vector3.down * 2f) * Time.deltaTime);
        }
    }

    /// <summary>A creature that comes between the lens and the hero, or right up against the lens, is not drawn (its shadow stays), so fur never fills the screen.</summary>
    public sealed class LensRoom : MonoBehaviour
    {
        readonly Dictionary<LockOnTarget, Renderer[]> _hidden = new Dictionary<LockOnTarget, Renderer[]>();
        readonly List<LockOnTarget> _back = new List<LockOnTarget>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { var g = new GameObject("LensRoom"); DontDestroyOnLoad(g); g.AddComponent<LensRoom>(); }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            Vector3 lens = cam.transform.position;
            foreach (var t in LockOnTarget.All)
            {
                if (t == null || _hidden.ContainsKey(t) || !Near(t, lens, 0.7f)) continue;
                var rs = new List<Renderer>();
                foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && r.shadowCastingMode == ShadowCastingMode.On) { r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; rs.Add(r); }
                _hidden[t] = rs.ToArray();
            }
            _back.Clear();
            foreach (var kv in _hidden) if (kv.Key == null || !Near(kv.Key, lens, 1f)) _back.Add(kv.Key);
            foreach (var t in _back) { foreach (var r in _hidden[t]) if (r != null) r.shadowCastingMode = ShadowCastingMode.On; _hidden.Remove(t); }
        }

        static bool Near(LockOnTarget t, Vector3 lens, float gap)
        {
            var cc = t.GetComponent<CharacterController>(); if (cc == null) return false;
            float s = t.transform.lossyScale.x, half = Mathf.Max(0f, cc.height * 0.5f - cc.radius) * s, rad = cc.radius * s;
            if (cc.height * s > 2.6f) gap = -0.25f;                                     // a giant must stay in sight: only when the lens is right inside it
            Vector3 mid = t.transform.TransformPoint(cc.center), d = lens - mid;
            d.y = Mathf.Max(0f, Mathf.Abs(d.y) - half);
            float reach = (gap < 0f ? rad : Mathf.Max(rad, half * 0.6f)) + gap;
            return d.sqrMagnitude < reach * reach;
        }
    }
}
