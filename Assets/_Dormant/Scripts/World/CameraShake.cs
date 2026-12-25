using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// Tiny additive camera shake. Runs after Cinemachine has placed the camera each frame, so it never fights it.
    /// CameraShake.Shake(amplitude, seconds) from anywhere.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class CameraShake : MonoBehaviour
    {
        static CameraShake _inst;
        float _amp, _until, _dur;
        Vector3 _applied;
        bool _driven;   // a CinemachineBrain rewrites the camera every frame

        public static void Shake(float amplitude, float seconds)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (_inst == null || _inst.gameObject != cam.gameObject)
            {
                _inst = cam.GetComponent<CameraShake>();
                if (_inst == null) _inst = cam.gameObject.AddComponent<CameraShake>();
            }
            float remaining = Mathf.Clamp01((_inst._until - Time.unscaledTime) / Mathf.Max(0.01f, _inst._dur));
            _inst._amp = Mathf.Max(_inst._amp * remaining, amplitude);
            _inst._dur = seconds;
            _inst._until = Time.unscaledTime + seconds;
        }

        void Awake()
        {
            foreach (var c in GetComponents<Component>())
                if (c != null && c.GetType().Name == "CinemachineBrain") _driven = true;
        }

        void LateUpdate()
        {
            if (!_driven) transform.localPosition -= _applied;
            _applied = Vector3.zero;
            float left = _until - Time.unscaledTime;
            if (left <= 0f) return;
            float k = _amp * (left / Mathf.Max(0.01f, _dur));
            float t = Time.unscaledTime * 38f;
            _applied = transform.right * (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * k
                     + transform.up * (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * k;
            transform.localPosition += _applied;
        }
    }
}
