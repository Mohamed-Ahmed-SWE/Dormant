using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Combat
{
    /// <summary>
    /// Put this on anything the player can lock on to (enemies, bosses, dummies).
    /// </summary>
    public class LockOnTarget : MonoBehaviour
    {
        public static readonly List<LockOnTarget> All = new List<LockOnTarget>();

        [Tooltip("Where the camera and reticle aim, relative to the object's pivot.")]
        [SerializeField] Vector3 aimOffset = new Vector3(0f, 1.2f, 0f);

        Health _health;
        Transform _aimPoint;

        public Transform AimPoint => _aimPoint;
        public bool IsValid => this != null && isActiveAndEnabled && (_health == null || !_health.IsDead);

        void Awake()
        {
            _health = GetComponent<Health>();
            _aimPoint = new GameObject("LockOnAimPoint").transform;
            _aimPoint.SetParent(transform, false);
            _aimPoint.localPosition = aimOffset;
        }

        /// <summary>The mark sits on the chest of whatever it is, small or huge.</summary>
        void Start()
        {
            // the follow camera steers round the Default layer: a body beside the hero must not push it off him
            foreach (var c in GetComponentsInChildren<Collider>(true)) if (c.gameObject.layer == 0) c.gameObject.layer = 1;   // TransparentFX
            var cc = GetComponent<CharacterController>(); var cap = GetComponent<CapsuleCollider>();
            float h = cc != null ? cc.center.y + cc.height * 0.15f : cap != null ? cap.center.y + cap.height * 0.15f : -1f;
            if (h > 0.2f && _aimPoint != null && _aimPoint.localPosition == aimOffset) _aimPoint.localPosition = new Vector3(0f, h, 0f);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
    }
}
