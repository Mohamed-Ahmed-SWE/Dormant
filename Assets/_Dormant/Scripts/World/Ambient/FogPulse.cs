using UnityEngine;

namespace Dormant.World
{
    /// <summary>Breathes the active scene's fog density around its starting value.</summary>
    [DisallowMultipleComponent]
    public sealed class FogPulse : MonoBehaviour
    {
        [SerializeField, Min(0f)] float speed = 0.22f;

        float _startingDensity;

        void Awake()
        {
            _startingDensity = RenderSettings.fogDensity;
        }

        void Update()
        {
            RenderSettings.fogDensity = Mathf.Max(
                0f, _startingDensity * (1f + Mathf.Sin(Time.time * speed) * 0.15f));
        }

        void OnDisable()
        {
            RenderSettings.fogDensity = _startingDensity;
        }
    }
}
