using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Plants a four-legged creature on uneven ground: the body leans with the slope, then every leg bends so its paw really touches the rock,
    /// the snow or a step. It runs after the Animator and undoes its own work before the next frame, so any clip can play underneath.
    /// </summary>
    [DefaultExecutionOrder(-50), DisallowMultipleComponent]
    public sealed class QuadrupedFeet : MonoBehaviour
    {
        const float MaxLean = 32f;
        /// <summary>0 = leave the animation alone (a leap through the air), 1 = paws on the ground.</summary>
        public float weight = 1f;
        /// <summary>Bend the legs too. Off for a body lying on its side.</summary>
        public bool legs = true;
        /// <summary>All four paws stay down, whatever the clip does: standing still, howling.</summary>
        public bool planted;
        const float _sole = 0.055f;          // height of the paw bone above the pad
        /// <summary>No smoothing: for the film, where every frame is a finished picture.</summary>
        public bool instant;

        struct Leg { public Transform up, lo, mid, paw; }
        Transform _root; readonly Leg[] _legs = new Leg[4]; Transform[] _touched; Quaternion[] _saved; Vector3 _savedPos; bool _dirty;
        float _lean, _rise, _drop, _w; readonly float[] _shift = new float[4]; bool _first = true; Renderer _seen;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public static QuadrupedFeet Attach(GameObject creature)
        {
            var have = creature.GetComponent<QuadrupedFeet>(); if (have != null) return have;
            Transform root = null, probe = null;
            foreach (var t in creature.GetComponentsInChildren<Transform>()) { if (t.name == "Root") root = t; else if (t.name == "FPaw_L") probe = t; }
            if (root == null || probe == null) return null;
            var q = creature.AddComponent<QuadrupedFeet>(); return q.Bind(root) ? q : null;
        }

        bool Bind(Transform root)
        {
            _root = root; int n = 0; _touched = new Transform[13]; _touched[12] = root; _saved = new Quaternion[13];
            foreach (var side in new[] { "FUp_L|FLo_L|FPast_L|FPaw_L", "FUp_R|FLo_R|FPast_R|FPaw_R", "HUp_L|HLo_L|HMeta_L|HPaw_L", "HUp_R|HLo_R|HMeta_R|HPaw_R" })
            {
                var b = new Transform[4]; var names = side.Split('|');
                foreach (var t in root.GetComponentsInChildren<Transform>()) for (int i = 0; i < 4; i++) if (t.name == names[i]) b[i] = t;
                foreach (var t in b) if (t == null) { enabled = false; return false; }
                _legs[n] = new Leg { up = b[0], lo = b[1], mid = b[2], paw = b[3] }; _touched[n * 3] = b[0]; _touched[n * 3 + 1] = b[1]; _touched[n * 3 + 2] = b[2]; n++;
            }
            _seen = GetComponentInChildren<SkinnedMeshRenderer>(); return true;
        }

        void Update() => Undo();
        void OnDisable() => Undo();

        void Undo()
        {
            if (!_dirty) return; _dirty = false;
            for (int i = 0; i < _touched.Length; i++) if (_touched[i] != null) _touched[i].localRotation = _saved[i];
            if (_root != null) _root.localPosition = _savedPos;
        }

        void LateUpdate()
        {
            if (_root == null || (!instant && _seen != null && !_seen.isVisible)) return;
            Undo();
            float size = transform.lossyScale.y, floor = transform.position.y, dt = instant || _first ? 1000f : Time.deltaTime;
            bool standing = Ground(transform.position, size, out float under) && Mathf.Abs(under - floor) < 0.55f * size;
            _w = Mathf.MoveTowards(_w, standing ? weight : 0f, _first ? 1f : Time.deltaTime * 6f); _first = false;
            if (_w <= 0.001f) return;

            for (int i = 0; i < _touched.Length; i++) _saved[i] = _touched[i].localRotation;
            _savedPos = _root.localPosition; _dirty = true;

            // 1. lean the whole body with the slope between the front paws and the hind paws
            Vector3 fwd = transform.forward, front = (_legs[0].paw.position + _legs[1].paw.position) * 0.5f, hind = (_legs[2].paw.position + _legs[3].paw.position) * 0.5f;
            var lift = new float[4]; for (int i = 0; i < 4; i++) { lift[i] = _legs[i].paw.position.y - floor; if (planted) lift[i] = _sole * size; }
            float zf = Vector3.Dot(front - transform.position, fwd), zh = Vector3.Dot(hind - transform.position, fwd);
            if (zf - zh < 0.45f * size) { zf = 0.35f * size; zh = -0.6f * size; }                       // paws bunched under the body in a gallop
            float yf = Height(transform.position + fwd * zf, size, floor), yh = Height(transform.position + fwd * zh, size, floor);
            float lean = Mathf.Clamp(Mathf.Atan2(yf - yh, zf - zh) * Mathf.Rad2Deg, -MaxLean, MaxLean), rise = Mathf.Lerp(yh, yf, Mathf.InverseLerp(zh, zf, 0f)) - floor;
            // in the air the last pose is kept while it fades out
            float k = standing ? 1f - Mathf.Exp(-12f * dt) : 0f; _lean = Mathf.Lerp(_lean, lean, k); _rise = Mathf.Lerp(_rise, rise, k);
            _root.RotateAround(transform.position, transform.right, -_lean * _w); _root.position += Vector3.up * (_rise * _w);

            // 2. put each paw on the ground right below it, keeping the height the animation gave it
            if (!legs) return;
            float drop = 0f;                                                                               // a leg that cannot reach pulls the body down
            if (standing && planted) for (int i = 0; i < 4; i++)
            {
                var g = _legs[i]; var to = g.mid.position + Vector3.up * (Height(g.paw.position, size, floor + _rise) + lift[i] - g.paw.position.y); var a = g.up.position;
                float reach = ((g.lo.position - a).magnitude + (g.mid.position - g.lo.position).magnitude) * 0.985f; var flat = to - a; flat.y = 0f;
                drop = Mathf.Max(drop, a.y - to.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - flat.sqrMagnitude)));
            }
            _drop = Mathf.Lerp(_drop, Mathf.Min(drop, 0.22f * size), k); _root.position += Vector3.down * (_drop * _w);
            for (int i = 0; i < 4; i++)
            {
                var g = _legs[i]; float want = Height(g.paw.position, size, floor + _rise) + lift[i] - g.paw.position.y;
                _shift[i] = Mathf.Lerp(_shift[i], Mathf.Clamp(want, -0.38f * size, 0.38f * size), standing ? 1f - Mathf.Exp(-20f * dt) : 0f);
                Bend(g, g.mid.position + Vector3.up * (_shift[i] * _w));
            }
        }

        static void Bend(Leg g, Vector3 target)
        {
            var keep = g.mid.rotation; Vector3 a = g.up.position, b = g.lo.position, c = g.mid.position; float ab = (b - a).magnitude, bc = (c - b).magnitude;
            float at = Mathf.Clamp((target - a).magnitude, Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * 0.998f); var axis = Vector3.Cross(b - a, c - b); if (axis.sqrMagnitude < 1e-8f) return; axis.Normalize();
            float now = Vector3.Angle(b - a, c - a), then = Mathf.Acos(Mathf.Clamp((ab * ab + at * at - bc * bc) / (2f * ab * at), -1f, 1f)) * Mathf.Rad2Deg;
            float knee = Vector3.Angle(a - b, c - b), knee2 = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            g.up.rotation = Quaternion.AngleAxis(now - then, axis) * g.up.rotation; g.lo.rotation = Quaternion.AngleAxis(knee - knee2, axis) * g.lo.rotation;
            g.up.rotation = Quaternion.FromToRotation(g.mid.position - a, target - a) * g.up.rotation; g.mid.rotation = keep;
        }

        float Height(Vector3 p, float size, float otherwise) { p.y = transform.position.y; return Ground(p, size, out float y) ? y : otherwise; }

        /// <summary>The world below a point: characters and triggers do not count as ground.</summary>
        bool Ground(Vector3 p, float size, out float y)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * (0.9f * size), Vector3.down, Hits, 2.4f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); y = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider; if (Hits[i].point.y <= y || c is CharacterController || c.transform.IsChildOf(transform) || c.GetComponentInParent<Dormant.Combat.Health>() != null) continue;
                y = Hits[i].point.y;
            }
            return y > float.MinValue;
        }
    }
}
