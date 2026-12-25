using Dormant.Combat;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Player
{
    /// <summary>
    /// Middle mouse / Tab / right-stick click toggles lock-on to the best target in front of the camera.
    /// While locked, ThirdPersonController keeps the camera and the character facing the target.
    /// </summary>
    [RequireComponent(typeof(ThirdPersonController))]
    public class PlayerLockOn : MonoBehaviour
    {
        [SerializeField] float acquireRange = 18f;
        [SerializeField] float breakRange = 24f;
        [SerializeField, Range(0f, 1f)] float minViewDot = 0.35f;

        public LockOnTarget Current { get; private set; }

        ThirdPersonController _controller;
        Transform _cam;

        void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
        }

        void Update()
        {
            if (GameplayManager.IsPaused) return;
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;

            bool toggle =
                (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame) ||
                (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.rightStickButton.wasPressedThisFrame);

            if (toggle)
            {
                if (Current != null) Release();
                else Acquire();
            }

            if (Current != null)
            {
                bool tooFar = (Current.transform.position - transform.position).sqrMagnitude > breakRange * breakRange;
                if (!Current.IsValid || tooFar) Release();
            }
        }

        public void Acquire()
        {
            if (_cam == null) return;
            LockOnTarget best = null;
            float bestScore = float.MaxValue;
            foreach (var t in LockOnTarget.All)
            {
                if (t == null || !t.IsValid) continue;
                Vector3 toTarget = t.AimPoint.position - _cam.position;
                float dist = (t.transform.position - transform.position).magnitude;
                if (dist > acquireRange) continue;
                float dot = Vector3.Dot(_cam.forward, toTarget.normalized);
                if (dot < minViewDot) continue;
                float score = (1f - dot) * 20f + dist; // prefer targets near the screen centre, then close ones
                if (score < bestScore) { bestScore = score; best = t; }
            }
            Current = best;
            _controller.LockTarget = best != null ? best.AimPoint : null;
        }

        public void Release()
        {
            Current = null;
            _controller.LockTarget = null;
        }
    }
}
