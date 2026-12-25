using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Companion follow for the climb (Acts 4-7): trails the player in a loose file, snapping to the ground, catching up
    /// faster when left behind and popping back next to him if he gets very far ahead (a cliff he jumped, a respawn).
    /// No NavMesh: the paths are open slopes. <see cref="hold"/> pins the actor for scripted moments.
    /// </summary>
    [RequireComponent(typeof(StoryActor))]
    public sealed class StoryFollower : MonoBehaviour
    {
        public Transform target;
        public int slot;                    // 0 = closest
        public float speed = 3.4f;
        public bool hold;
        public float lag = 1f;              // >1 = this one falls behind (fever, a limp)

        StoryActor _a;

        void Awake() => _a = GetComponent<StoryActor>();

        public static StoryFollower Follow(StoryActor a, Transform target, int slot)
        {
            if (a == null) return null;
            var f = a.GetComponent<StoryFollower>() ?? a.gameObject.AddComponent<StoryFollower>();
            f.target = target; f.slot = slot; f.hold = false;
            return f;
        }

        void Update()
        {
            if (hold || target == null || _a == null || _a.Dead) return;
            Vector3 fwd = target.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 want = target.position - fwd * (1.2f + slot * 1.4f) * lag + right * (slot % 2 == 0 ? 1.7f : -1.7f);     // to the side: never between the camera and the player
            Vector3 to = want - transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d > 28f) { transform.position = StoryStage.Ground(want); return; }
            if (d < 0.5f)
            {
                Vector3 look = target.position - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.5f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 2f);
                return;
            }
            float sp = (d > 6f ? speed * 1.6f : speed * Mathf.Clamp(d / 2.5f, 0.35f, 1f)) / lag;
            Vector3 next = transform.position + to.normalized * Mathf.Min(d, sp * Time.deltaTime);
            next = StoryStage.Ground(next);
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 7f);
        }
    }
}
