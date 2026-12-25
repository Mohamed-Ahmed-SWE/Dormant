using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// A body that has fallen stays where it fell. While the death clip plays it leans the body to the slope under it; when the clip is over it sets the
    /// body down so it lies on the ground (not in it, not over it) and then never moves again.
    /// </summary>
    [DefaultExecutionOrder(300)]
    public sealed class CorpseSettle : MonoBehaviour
    {
        const float Skin = 0.07f;            // from the bones to the skin and cloth around them
        readonly List<float> _gaps = new List<float>();
        readonly List<Transform> _bones = new List<Transform>();
        Vector3 _pin, _up = Vector3.up; Quaternion _yaw; float _t, _fall, _lift; bool _done;

        /// <param name="fall">Seconds the death clip takes.</param>
        public static CorpseSettle Attach(GameObject root, float fall)
        {
            if (root == null) return null;
            var c = root.GetComponent<CorpseSettle>(); if (c != null) return c;
            c = root.AddComponent<CorpseSettle>(); c._fall = Mathf.Max(0.3f, fall); return c;
        }

        void Start()
        {
            _pin = transform.position; _yaw = transform.rotation;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.enabled) foreach (var b in s.bones) if (b != null && !_bones.Contains(b)) _bones.Add(b);
            if (_bones.Count == 0) enabled = false;
        }

        void LateUpdate()
        {
            // somebody picked the body up (the story carries the dead to the fire): let go of it
            if ((transform.position - (_pin + Vector3.up * _lift)).sqrMagnitude > 0.0004f) { if (_t > 0f) { Destroy(this); return; } _pin = transform.position; }
            _t += Time.deltaTime;
            if (_done) return;
            float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
            Vector3 c = Vector3.zero; foreach (var b in _bones) c += b.position; c /= _bones.Count;
            _up = Vector3.Slerp(_up, Slope(c), k);
            transform.rotation = Quaternion.FromToRotation(Vector3.up, _up) * _yaw;
            // how far the lowest parts of the body are from the ground right under them
            _gaps.Clear();
            foreach (var b in _bones) _gaps.Add(b.position.y - Ground(b.position) - Skin);
            _gaps.Sort();
            // the lower third of the body carries it: one claw or tail tip under the snow must not hold the rest up in the air
            float want = _gaps[Mathf.Min(_gaps.Count - 1, Mathf.FloorToInt(_gaps.Count * 0.3f))];
            _lift = Mathf.Clamp(_lift - want * k, -1.2f, 1.2f);
            transform.position = _pin + Vector3.up * _lift;
            if (_t > _fall + 1.2f) _done = true;
        }

        Vector3 Slope(Vector3 c)
        {
            const float r = 0.75f;
            float f = Ground(c + Vector3.forward * r), b = Ground(c - Vector3.forward * r), e = Ground(c + Vector3.right * r), w = Ground(c - Vector3.right * r);
            var n = new Vector3(w - e, 2f * r, b - f).normalized;
            return Vector3.Angle(n, Vector3.up) > 38f ? Vector3.up : n;          // over a wall or a step: stay flat
        }

        float Ground(Vector3 p)
        {
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, _pin.y + 1.6f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                var c = h.collider;
                if (c is CharacterController || c.attachedRigidbody != null || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<Dormant.Combat.Health>() != null || c.GetComponentInParent<Animator>() != null) continue;
                best = Mathf.Max(best, h.point.y);
            }
            return best > float.MinValue ? best : _pin.y;
        }
    }
}
