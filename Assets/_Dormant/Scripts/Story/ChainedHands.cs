using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Shackled wrists: after the Animator (LateUpdate), bends both arms with a two-bone IK so the hands meet in front of
    /// the belly, as if cuffed together. Works on any humanoid (NPC slaves and the player's slave body).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ChainedHands : MonoBehaviour
    {
        public bool chained = true;
        [Range(0f, 1f)] public float weight = 1f;
        public float forward = 0.32f, down = 0.12f, apart = 0.07f;

        Transform _root, _chest, _lu, _ll, _lh, _ru, _rl, _rh;
        float _w;

        public Vector3 WristCenter => _lh != null && _rh != null ? (_lh.position + _rh.position) * 0.5f : transform.position + Vector3.up;
        public Transform LeftHand => _lh;
        public Transform RightHand => _rh;

        public void Bind(Animator anim)
        {
            _root = anim.transform;
            _chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (_chest == null) _chest = anim.GetBoneTransform(HumanBodyBones.Spine);
            _lu = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); _ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm); _lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _ru = anim.GetBoneTransform(HumanBodyBones.RightUpperArm); _rl = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); _rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void LateUpdate()
        {
            _w = Mathf.MoveTowards(_w, chained ? weight : 0f, Time.deltaTime * 3f);
            if (_w <= 0.001f || _chest == null || _lh == null || _rh == null) return;
            Vector3 fwd = _root.forward, right = _root.right;
            Vector3 c = _chest.position + fwd * forward - Vector3.up * (down + 0.18f);
            Solve(_lu, _ll, _lh, c - right * apart, -right, fwd, _w);
            Solve(_ru, _rl, _rh, c + right * apart, right, fwd, _w);
        }

        static void Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 side, Vector3 fwd, float w)
        {
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            if (la < 1e-4f || lb < 1e-4f) return;
            Vector3 t = Vector3.Lerp(c, target, w);
            Vector3 at = t - a; float len = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = at.normalized;
            // elbows point down and out
            Vector3 pole = (side * 0.6f - Vector3.up * 0.8f - fwd * 0.2f).normalized;
            Vector3 poleP = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float cosA = Mathf.Clamp((la * la + len * len - lb * lb) / (2f * la * len), -1f, 1f);
            Vector3 elbow = a + dir * (la * cosA) + poleP * (la * Mathf.Sqrt(1f - cosA * cosA));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            c = hand.position; b = lower.position;
            lower.rotation = Quaternion.FromToRotation(c - b, (a + dir * len) - b) * lower.rotation;
        }
    }
}
