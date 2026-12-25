using UnityEngine;

namespace Dormant.World
{
    /// <summary>Gives a lamp light a faint living flicker.</summary>
    public sealed class LampFlicker : MonoBehaviour
    {
        Light _l; float _base, _seed;
        void Start() { _l = GetComponent<Light>(); _base = _l.intensity; _seed = Random.value * 50f; }
        void Update() { if (_l != null) _l.intensity = _base * (0.88f + 0.12f * Mathf.PerlinNoise(Time.time * 3f, _seed)); }
    }
}
